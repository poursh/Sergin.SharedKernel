using Sergin.SharedKernel.Domain.Tasks;

namespace Sergin.SharedKernel.Application.Tasks;

/// <summary>
/// One opted-in module's task tables. Scoped, one per schema, over that module's own context; reach it
/// through <see cref="ITaskStoreResolver"/>. Changes are tracked until <see cref="SaveAsync"/>.
/// </summary>
public interface ITaskStore
{
    string Schema { get; }

    /// <summary>
    /// The live task, or null. With <paramref name="ignoreScope"/> false the scope filter applies, as for any scoped
    /// aggregate; the engine's callback passes true, since it runs before any caller's reach is known.
    /// </summary>
    Task<TaskSchedule?> GetTaskAsync(TaskScheduleId id, bool ignoreScope, CancellationToken ct);

    /// <summary>
    /// The scope id and path stamped on a tracked task. They are columns of the scoped-aggregate feature, not
    /// properties of the domain type, so the store reads them.
    /// </summary>
    (Guid ScopeId, string ScopePath) ScopeOf(TaskSchedule task);

    void AddTask(TaskSchedule task);

    void RemoveTask(TaskSchedule task);

    void AddRun(TaskRun run, IReadOnlyCollection<TaskRunItem> items);

    /// <summary>Whether a run of the task still has items to finish: the overlap rule's question.</summary>
    Task<bool> HasUnfinishedRunAsync(TaskScheduleId id, CancellationToken ct);

    /// <summary>
    /// Whether a run of the collection task <paramref name="commandName"/> is Running in <paramref name="scopeId"/>: the
    /// collection overlap rule's advisory question (the store's unique index is its guarantee).
    /// </summary>
    Task<bool> HasRunningCollectionRunAsync(string commandName, Guid scopeId, CancellationToken ct);

    /// <summary>
    /// Which of <paramref name="targetIds"/> have an unfinished (Pending, Running or Retrying) item with
    /// <paramref name="exclusiveKey"/>, in any scope: the one-run-per-record rule's advisory question (the store's unique
    /// index is its guarantee).
    /// </summary>
    Task<IReadOnlyCollection<Guid>> ListBusyTargetsAsync(string exclusiveKey, IReadOnlyCollection<Guid> targetIds, CancellationToken ct);

    /// <summary>The run item and its run, tracked; null when either is gone (purged).</summary>
    Task<(TaskRun Run, TaskRunItem Item)?> GetRunItemAsync(Guid runItemId, CancellationToken ct);

    /// <summary>The run, tracked; null when it is gone (purged) or never existed.</summary>
    Task<TaskRun?> GetRunAsync(Guid runId, CancellationToken ct);

    /// <summary>
    /// Completes the run with its counts (succeeded, failed, cancelled, skipped) once no item is still pending, running or
    /// retrying; saves.
    /// </summary>
    Task CompleteRunIfFinishedAsync(Guid runId, DateTime at, CancellationToken ct);

    /// <summary>
    /// Cancels a Running run, under the same lock on the run's row as <see cref="CompleteRunIfFinishedAsync"/>, so a cancel
    /// and a completion never interleave: stamps the run's cancel request with <paramref name="at"/> (once, the first time)
    /// and moves every Pending or Retrying item to Cancelled, completed at <paramref name="at"/>. A Running item is left to
    /// its delivery. Commits; a run that is gone or no longer Running is left alone.
    /// </summary>
    Task CancelRunAsync(Guid runId, DateTime at, CancellationToken ct);

    /// <summary>
    /// Every live task's trigger, in every scope, active or paused: what the engine must hold, enabled exactly when the
    /// task is active. A deleted task is not listed.
    /// </summary>
    Task<IReadOnlyCollection<TaskScheduleTriggerState>> ListTriggersAsync(CancellationToken ct);

    /// <summary>
    /// Starts an attempt of the item, if this delivery may: one conditional update moves a Pending or Retrying item, or a
    /// Running one quiet since before <paramref name="staleBefore"/> (its delivery died), to Running, counts the attempt
    /// and stamps the activity. True when this call claimed it; false when the item is finished, purged, another
    /// delivery holds it, or its run was asked to cancel. The row lock makes two concurrent claims of one item end with exactly one true.
    /// </summary>
    Task<bool> TryClaimRunItemAsync(Guid runItemId, DateTime now, DateTime staleBefore, CancellationToken ct);

    /// <summary>
    /// The heartbeat of a delivery still sending its command: one conditional update stamps the item's activity with
    /// <paramref name="now"/> while it is Running, so the recovery does not take a long command for a lost one, and in the
    /// same transaction reads whether the item's run was asked to cancel, so the delivery can stop its command.
    /// <see cref="RunItemHeartbeat.Touched"/> is false when the item is finished, purged, or no longer Running.
    /// </summary>
    Task<RunItemHeartbeat> TouchRunItemAsync(Guid runItemId, DateTime now, CancellationToken ct);

    /// <summary>
    /// A command's progress while it runs: one conditional update stores <paramref name="percent"/> (clamped to 0–100)
    /// and stamps the item's activity with <paramref name="now"/> while it is Running. Commits; a finished, purged or no
    /// longer Running item is left alone. A claim clears the progress, so each attempt starts from none.
    /// </summary>
    Task SetRunItemProgressAsync(Guid runItemId, int percent, DateTime now, CancellationToken ct);

    /// <summary>
    /// The unfinished run items quiet since before <paramref name="quietSince"/>: their jobs are taken for lost. An item
    /// of a run asked to cancel is left out: it is never sent again, and <see cref="CancelAbandonedRunItemsAsync"/> settles it.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> ListStaleRunItemsAsync(DateTime quietSince, CancellationToken ct);

    /// <summary>
    /// Moves every unfinished (Pending, Running or Retrying) item of a run asked to cancel, quiet since before
    /// <paramref name="quietSince"/> (its delivery died, or it was left Retrying by a send that failed as the cancel
    /// landed), to Cancelled, completed at <paramref name="at"/>; answers the distinct runs it touched, for the caller to
    /// complete. Commits.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> CancelAbandonedRunItemsAsync(DateTime quietSince, DateTime at, CancellationToken ct);

    /// <summary>
    /// The runs still Running, started before <paramref name="quietSinceUtc"/>, with no item left pending, running or
    /// retrying: every item finished but the completion was lost (a fault or shutdown between the item's save and
    /// <see cref="CompleteRunIfFinishedAsync"/>). Left alone, such a run would make the overlap rule skip every later
    /// firing of its task.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> ListRunsToCompleteAsync(DateTime quietSinceUtc, CancellationToken ct);

    /// <summary>
    /// Links a stale item to the job the recovery just made for it and stamps the activity, unless something happened to
    /// it meanwhile (a delivery claimed or finished it); answers whether the row changed. A stale Running item becomes
    /// Retrying: its attempt was lost, and the stamp would otherwise make the new delivery take it for one still running.
    /// </summary>
    Task<bool> RelinkStaleRunItemAsync(Guid runItemId, Guid engineJobId, DateTime now, DateTime quietSince, CancellationToken ct);

    /// <summary>Deletes finished runs (and their items) completed before <paramref name="olderThanUtc"/>; answers how many runs.</summary>
    Task<int> PurgeAsync(DateTime olderThanUtc, CancellationToken ct);

    /// <summary>
    /// Saves a run just added, and answers which overlap guarantee refused it, if one did: another run of the same
    /// schedule is Running, another run of the same collection task is Running in the same scope, or one of its items'
    /// records already has an unfinished item with the same exclusive key. When refused, the pending changes are discarded,
    /// so the caller can record a Skipped run instead, or build the run again.
    /// </summary>
    Task<StartedRunSave> TrySaveStartedRunAsync(CancellationToken ct);

    Task SaveAsync(CancellationToken ct);
}

/// <summary>What one heartbeat found: whether it stamped the item, and whether the item's run was asked to cancel.</summary>
public sealed record RunItemHeartbeat(bool Touched, bool CancelRequested);

/// <summary>A live task's trigger as Sergin's row holds it, and whether the engine should fire it.</summary>
public sealed record TaskScheduleTriggerState(TaskScheduleId Id, Guid? EngineTriggerId, TaskScheduleTrigger Trigger, bool Enabled);

/// <summary>What saving a started run came to.</summary>
public enum StartedRunSave
{
    Saved,

    /// <summary>Another run of the same schedule is Running.</summary>
    ScheduleRunning,

    /// <summary>Another run of the same collection task is Running in the same scope.</summary>
    CollectionRunning,

    /// <summary>A record of the run already has an unfinished item with the same exclusive key.</summary>
    RecordBusy,
}
