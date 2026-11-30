using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sergin.SharedKernel.Application.Commands.Types;
using Sergin.SharedKernel.Application.Securities.Authorization;
using Sergin.SharedKernel.Application.Tasks.Activity;
using Sergin.SharedKernel.Application.Tasks.Commands;
using Sergin.SharedKernel.Application.Times;
using Sergin.SharedKernel.Domain.Tasks;
using Sergin.SharedKernel.Domain.Users;

namespace Sergin.SharedKernel.Application.Tasks;

/// <summary>What starts a run: for whom, where, which command with which arguments, and the picked records.</summary>
internal sealed record TaskRunStart(
    TaskScheduleId? ScheduleId,
    TaskRunTrigger Trigger,
    UserId ActingUserId,
    Guid ScopeId,
    string ScopePath,
    string CommandName,
    string Arguments,
    IReadOnlyCollection<TaskScheduleTarget> Targets,
    IReadOnlyDictionary<Guid, string>? TargetLabels = null);

/// <summary>A run that began: its id, and how many of its records were skipped because they were busy.</summary>
internal sealed record StartedRun(Guid RunId, int Skipped);

/// <summary>
/// The one way a run begins, whatever started it (a cron fire, "Run now", a one-off): writes the run, copying the
/// command and its arguments onto it, and one item per target; saves; then hands each item to the engine and stores
/// the engine's job id on it. A run is saved before anything is enqueued, so a job always finds its rows. A collection
/// task's run has one item with no target, and is refused with <see cref="TaskErrors.AlreadyRunning"/> while a run of
/// the task is Running in the same scope: checked first (advisory), then held by the store's unique index.
/// A task declaring <c>OnePerRecord()</c> is checked the same two ways per record: a busy record's item is saved
/// Skipped and never enqueued, and a start finding every record busy is refused with
/// <see cref="TaskErrors.AlreadyRunningOnRecord"/> — writing nothing when a person started it for those records, and a
/// completed run of skipped items when a schedule did (<c>Schedule</c>, <c>ScheduleNow</c>), so its history says why.
/// The engine is resolved when a run starts, not injected: the engine is the adapter's to register, and a host
/// (or a test host) that opts a module in without one must still build its container.
/// </summary>
internal sealed partial class TaskRunStarter(
    IServiceProvider services, TaskCatalog catalog, IDateTimeProvider clock, IRunNotifier notifier, ILogger<TaskRunStarter> logger)
{
    // Each lost save means another start took a record between the check and the insert; the next check sees it.
    private const int MaxSaveAttempts = 3;

    /// <summary>What a run of <paramref name="command"/> targets; a name the catalogue no longer holds is taken as an entity task.</summary>
    internal static TaskRunTargetKind KindOf(TaskDescriptor? command) =>
        command?.TargetKind == CommandTargetKind.Collection ? TaskRunTargetKind.Collection : TaskRunTargetKind.Entity;

    /// <summary>The target of each item: one per picked record, or one null for a collection task, which takes no record.</summary>
    internal static IReadOnlyList<Guid?> ItemTargetsOf(TaskRunTargetKind kind, IReadOnlyCollection<TaskScheduleTarget> targets) =>
        kind == TaskRunTargetKind.Collection ? [null] : [.. targets.Select(target => (Guid?)target.TargetId)];

    public async Task<ErrorOr<StartedRun>> StartAsync(ITaskStore store, TaskRunStart start, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(start);

        TaskDescriptor? command = catalog.ByName(start.CommandName);
        TaskRunTargetKind kind = KindOf(command);
        bool collection = kind == TaskRunTargetKind.Collection;

        // Advisory: two starts may both pass it, and the unique index below then refuses the second insert.
        if (collection && await store.HasRunningCollectionRunAsync(start.CommandName, start.ScopeId, ct))
        {
            return await AlreadyRunningAsync(start, command!, ct);
        }

        var definition = new TaskRunDefinition(
            start.ScheduleId, start.Trigger, start.ActingUserId, start.ScopeId, start.ScopePath, start.CommandName, start.Arguments, kind);
        IReadOnlyList<Guid?> targets = ItemTargetsOf(kind, start.Targets);
        string? exclusiveKey = command is { Settings.OnePerRecord: true } ? command.Name : null;
        Guid[] records = [.. targets.OfType<Guid>()];
        TaskRun run;
        TaskRunItem[] items;
        int attempt = 0;

        while (true)
        {
            attempt++;
            HashSet<Guid> busy = exclusiveKey is null ? [] : [.. await store.ListBusyTargetsAsync(exclusiveKey, records, ct)];
            bool allBusy = records.Length > 0 && records.All(busy.Contains);

            // A person's start over busy records only has nothing to record: refused, nothing written.
            if (allBusy && start.Trigger is TaskRunTrigger.Manual or TaskRunTrigger.Once)
            {
                return RecordsBusy(start, command!, records);
            }

            run = TaskRun.Start(definition, targets.Count, clock.UtcNow);
            items = [.. targets.Select(target => ItemOf(run.Id, target, busy, exclusiveKey, start))];
            int skipped = items.Count(item => item.Status == TaskRunItemStatus.Skipped);

            // Nothing to send (no targets, or every record busy): nothing will ever finish the run, so it is complete at
            // once rather than open forever.
            if (skipped == items.Length)
            {
                run.Complete(0, 0, 0, clock.UtcNow, skipped);
            }

            store.AddRun(run, items);

            if (run.ScheduleId is null && !collection && exclusiveKey is null)
            {
                await store.SaveAsync(ct);
                break;
            }

            // The store's one-unfinished guarantees (per schedule, per collection task and scope, and per exclusive key
            // and record): a concurrent starter that got there first wins.
            StartedRunSave saved = await store.TrySaveStartedRunAsync(ct);

            if (saved == StartedRunSave.Saved)
            {
                break;
            }

            if (saved == StartedRunSave.ScheduleRunning)
            {
                return TaskErrors.Overlap;
            }

            if (saved == StartedRunSave.CollectionRunning)
            {
                return await AlreadyRunningAsync(start, command!, ct);
            }

            if (attempt == MaxSaveAttempts)
            {
                return RecordsBusy(start, command!, records);
            }
        }

        TaskRunItem[] pending = [.. items.Where(item => item.Status == TaskRunItemStatus.Pending)];

        // A schedule's run over busy records only: saved for its history, then answered as the refusal it is.
        if (items.Length > 0 && pending.Length == 0)
        {
            notifier.Publish(new RunChanged(new TaskRunRef(store.Schema, run.Id), start.ActingUserId));
            return RecordsBusy(start, command!, records);
        }

        var enqueued = new HashSet<Guid>();

        try
        {
            ITaskEngine engine = services.GetRequiredService<ITaskEngine>();

            foreach (TaskRunItem item in pending)
            {
                item.LinkJob(await engine.EnqueueRunItemAsync(new TaskRunItemReference(store.Schema, item.Id), ct), clock.UtcNow);
                enqueued.Add(item.Id);
                await store.SaveAsync(ct);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogEngineFailed(exception, run.Id, start.CommandName);

            // The run is already saved as Running: items no job will ever execute are failed, or it would stay open and
            // the overlap rule would skip every later firing of its task.
            foreach (TaskRunItem item in pending.Where(item => !enqueued.Contains(item.Id)))
            {
                item.MarkFailed(TaskErrors.EngineUnavailable.Code, TaskErrors.EngineUnavailable.Description, clock.UtcNow);
            }

            await store.SaveAsync(ct);
            await store.CompleteRunIfFinishedAsync(run.Id, clock.UtcNow, ct);
            notifier.Publish(new RunChanged(new TaskRunRef(store.Schema, run.Id), start.ActingUserId));

            return TaskErrors.EngineUnavailable;
        }

        notifier.Publish(new RunChanged(new TaskRunRef(store.Schema, run.Id), start.ActingUserId));

        return new StartedRun(run.Id, items.Length - pending.Length);
    }

    private TaskRunItem ItemOf(Guid runId, Guid? target, HashSet<Guid> busy, string? exclusiveKey, TaskRunStart start)
    {
        var item = TaskRunItem.Create(runId, target, clock.UtcNow, LabelOf(start, target), exclusiveKey);

        if (target is { } record && busy.Contains(record))
        {
            item.MarkSkipped(TaskErrors.AlreadyRunningOnRecordCode, TaskTexts.SkippedAlreadyRunning.Default, clock.UtcNow);
        }

        return item;
    }

    /// <summary>The refusal, naming the task as <see cref="AlreadyRunningAsync"/> does and a lone record by its stored label, else its id.</summary>
    private Error RecordsBusy(TaskRunStart start, TaskDescriptor command, Guid[] records) =>
        TaskErrors.AlreadyRunningOnRecord(
            TaskLabelOf(start, command), LabelOf(start, records[0]) ?? records[0].ToString(), records.Length);

    private string TaskLabelOf(TaskRunStart start, TaskDescriptor command) =>
        services.GetService<ITaskLabels>()?.LabelOf(command) ?? start.CommandName;

    /// <summary>
    /// The refusal, naming the task by its view label (a presentation's <see cref="ITaskLabels"/>; else its task name) and
    /// the scope by its name among the scopes the caller can work in (else its path: a cron fire has no caller to ask for).
    /// </summary>
    private async Task<Error> AlreadyRunningAsync(TaskRunStart start, TaskDescriptor command, CancellationToken ct)
    {
        return TaskErrors.AlreadyRunning(TaskLabelOf(start, command), await ScopeNameAsync(start, ct));
    }

    private async Task<string> ScopeNameAsync(TaskRunStart start, CancellationToken ct)
    {
        if (services.GetService<IScopeDirectory>() is not { } directory)
        {
            return start.ScopePath;
        }

        try
        {
            IReadOnlyList<ScopeOption> scopes = await directory.GetReachableAsync(ct);

            return scopes.FirstOrDefault(scope => scope.Id == start.ScopeId)?.Name ?? start.ScopePath;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Naming the scope is only for the message: the refusal stands, named by the path.
            LogScopeNameFailed(exception, start.ScopeId);
            return start.ScopePath;
        }
    }

    // A label is user data kept as stored, only trimmed and cut; a blank one is none.
    private static string? LabelOf(TaskRunStart start, Guid? target)
    {
        if (target is not { } id || start.TargetLabels is null || !start.TargetLabels.TryGetValue(id, out string? label) || string.IsNullOrWhiteSpace(label))
        {
            return null;
        }

        return CutLabel(label.Trim());
    }

    // At most the column's length, never ending on half a surrogate pair: the cut backs off one char instead.
    internal static string CutLabel(string label)
    {
        int max = TaskRunItem.MaxTargetLabelLength;

        if (label.Length <= max)
        {
            return label;
        }

        return char.IsHighSurrogate(label[max - 1]) ? label[..(max - 1)] : label[..max];
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The scope {ScopeId} could not be named for a task's already-running refusal; its path names it.")]
    private partial void LogScopeNameFailed(Exception exception, Guid scopeId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The job engine failed while enqueueing the items of scheduled run {RunId} ({CommandName}); its unqueued items were failed.")]
    private partial void LogEngineFailed(Exception exception, Guid runId, string commandName);
}
