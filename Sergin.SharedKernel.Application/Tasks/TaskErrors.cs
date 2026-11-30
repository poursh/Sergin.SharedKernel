using System.Globalization;
using Sergin.SharedKernel.Application.Localizations;
using Sergin.SharedKernel.Domain.Localizations;

namespace Sergin.SharedKernel.Application.Tasks;

/// <summary>The errors a task schedule, a task run or one of its items can end with.</summary>
public static class TaskErrors
{
    /// <summary>The run item's code once every attempt threw.</summary>
    public const string ExhaustedCode = "Tasks.Exhausted";

    /// <summary>The run item's code when its task reported no progress for its inactivity timeout; final, never retried.</summary>
    public const string TimedOutCode = "Tasks.TimedOut";

    /// <summary>The run item's code when its task ran past its <c>MaxDuration</c>; final, never retried.</summary>
    public const string MaxDurationExceededCode = "Tasks.MaxDurationExceeded";

    /// <summary>A task stopped after <paramref name="inactivity"/> without progress.</summary>
    public static Error TimedOut(TimeSpan inactivity) => Stopped(TimedOutCode, TaskTexts.TimedOut, "Timeout", inactivity);

    /// <summary>A task stopped at its <c>MaxDuration</c>, <paramref name="cap"/>, however it reported.</summary>
    public static Error MaxDurationExceeded(TimeSpan cap) =>
        Stopped(MaxDurationExceededCode, TaskTexts.MaxDurationExceeded, "MaxDuration", cap);

    /// <summary>A stored command name no configuration declares any more.</summary>
    public static Error UnknownCommand { get; } =
        Error.Failure("Tasks.UnknownCommand", "The task is not declared by any module.");

    /// <summary>Stored arguments that no longer fit the command's shape.</summary>
    public static Error ArgumentsInvalid { get; } =
        Error.Failure("Tasks.ArgumentsInvalid", "The task's stored arguments no longer fit its shape.");

    /// <summary>A run was saved but the engine could not take its items; they are failed so the run can finish.</summary>
    public static Error EngineUnavailable { get; } =
        Error.Unexpected("Tasks.EngineUnavailable", "The job engine could not accept the run's items.");

    /// <summary>
    /// The engine refused a schedule's trigger while it was created or changed; nothing was saved. The same code as
    /// <see cref="EngineUnavailable"/>: to a person it is the same failure.
    /// </summary>
    public static Error TriggerEngineUnavailable { get; } =
        Error.Unexpected("Tasks.EngineUnavailable", "The job engine could not accept the schedule; nothing was saved.");

    /// <summary><see cref="Overlap"/>'s code.</summary>
    public const string OverlapCode = "Tasks.Overlap";

    /// <summary>Another run of the same task started first; the overlap rule skips this one.</summary>
    public static Error Overlap { get; } =
        Error.Conflict(OverlapCode, "A previous run of this task is still unfinished.");

    /// <summary><see cref="AlreadyRunning"/>'s code.</summary>
    public const string AlreadyRunningCode = "Tasks.AlreadyRunning";

    /// <summary>
    /// A collection task started (now, run once, run now or a cron fire) while a run of it is Running in the same scope.
    /// <paramref name="taskLabel"/> and <paramref name="scopeName"/> fill the text as they are given.
    /// </summary>
    public static Error AlreadyRunning(string taskLabel, string scopeName)
    {
        Dictionary<string, object?> arguments = new(StringComparer.Ordinal)
        {
            ["Task"] = taskLabel,
            ["Scope"] = scopeName,
        };

        return Error.Conflict(
            AlreadyRunningCode,
            TextPlaceholders.Format(TaskTexts.AlreadyRunning.Default, arguments, CultureInfo.InvariantCulture),
            ErrorText.Of(TaskTexts.AlreadyRunning.Key.Value, arguments));
    }

    /// <summary><see cref="AlreadyRunningOnRecord"/>'s code.</summary>
    public const string AlreadyRunningOnRecordCode = "Tasks.AlreadyRunningOnRecord";

    /// <summary>
    /// A start of a task taking one unfinished run per record where every picked record already has one.
    /// <paramref name="taskLabel"/> fills the text as given; over one record it names <paramref name="target"/>, over
    /// several their <paramref name="count"/>. It says nothing about the run in the way: not its user, not its scope.
    /// </summary>
    public static Error AlreadyRunningOnRecord(string taskLabel, string target, int count)
    {
        TextDefinition text = count == 1 ? TaskTexts.AlreadyRunningOnRecord : TaskTexts.AlreadyRunningOnRecords;
        Dictionary<string, object?> arguments = new(StringComparer.Ordinal) { ["Task"] = taskLabel };

        if (count == 1)
        {
            arguments["Target"] = target;
        }
        else
        {
            arguments["Count"] = count;
        }

        return Error.Conflict(
            AlreadyRunningOnRecordCode,
            TextPlaceholders.Format(text.Default, arguments, CultureInfo.InvariantCulture),
            ErrorText.Of(text.Key.Value, arguments));
    }

    /// <summary>
    /// <paramref name="error"/>, refused for one picked record only, named by <paramref name="targetLabel"/> as the person
    /// saw it: same code and type, its text "{Target}: {Error}" with the original text as the error.
    /// </summary>
    public static Error TargetRefused(Error error, string targetLabel)
    {
        Dictionary<string, object?> arguments = new(StringComparer.Ordinal)
        {
            ["Target"] = targetLabel,
            ["Error"] = error.Description,
        };

        return Error.Custom(
            (int)error.Type,
            error.Code,
            TextPlaceholders.Format(TaskTexts.TargetRefused.Default, arguments, CultureInfo.InvariantCulture),
            ErrorText.Of(TaskTexts.TargetRefused.Key.Value, arguments));
    }

    /// <summary><see cref="NotSchedulable"/>'s code.</summary>
    public const string NotSchedulableCode = "Tasks.NotSchedulable";

    /// <summary><see cref="MustRunAsTask"/>'s code.</summary>
    public const string MustRunAsTaskCode = "Tasks.MustRunAsTask";

    /// <summary>
    /// A task that is not <c>Schedulable()</c> saved on a schedule or run once, or a saved schedule fired after its task
    /// lost the call: the run fails, the schedule stays.
    /// </summary>
    public static Error NotSchedulable { get; } =
        Error.Validation(NotSchedulableCode, TaskTexts.NotSchedulable.Default, ErrorText.Of(TaskTexts.NotSchedulable.Key.Value));

    /// <summary>A start target with no record id for a task that acts on one record; reported under <c>Targets</c>.</summary>
    public static Error TargetWithoutId { get; } =
        Error.Validation("Targets", TaskTexts.TargetWithoutId.Default, ErrorText.Of(TaskTexts.TargetWithoutId.Key.Value));

    /// <summary>More targets than a command that runs once per selected row may take, or more than one for one that does not.</summary>
    public static Error TooManyTargets { get; } =
        Error.Validation("Tasks.TooManyTargets", "This command cannot be scheduled for that many records.");

    /// <summary>A cancel of a run that is no longer running: it completed, or was skipped.</summary>
    public static Error RunFinished { get; } =
        Error.Conflict(
            "Tasks.RunFinished",
            TaskTexts.RunFinished.Default,
            ErrorText.Of(TaskTexts.RunFinished.Key.Value));

    /// <summary><see cref="NotCancelable"/>'s code.</summary>
    public const string NotCancelableCode = "Tasks.NotCancelable";

    /// <summary>A cancel of a run whose task declares <c>NotCancelable()</c>: refused for everyone, nothing is written.</summary>
    public static Error NotCancelable { get; } =
        Error.Conflict(
            NotCancelableCode,
            TaskTexts.NotCancelable.Default,
            ErrorText.Of(TaskTexts.NotCancelable.Key.Value));

    /// <summary>A task (<c>ITaskCommand</c>) sent inline instead of started as a run; refused by its type.</summary>
    public static Error MustRunAsTask { get; } =
        Error.Validation(
            MustRunAsTaskCode,
            TaskTexts.MustRunAsTask.Default,
            ErrorText.Of(TaskTexts.MustRunAsTask.Key.Value));

    // A final failure whose description is the text's English default with the time filled in (stored on the item as it
    // is); the key and the time travel in the metadata for a renderer that translates it.
    private static Error Stopped(string code, TextDefinition text, string placeholder, TimeSpan time)
    {
        Dictionary<string, object?> arguments = new(StringComparer.Ordinal)
        {
            [placeholder] = time.ToString("c", CultureInfo.InvariantCulture),
        };

        return Error.Failure(
            code,
            TextPlaceholders.Format(text.Default, arguments, CultureInfo.InvariantCulture),
            ErrorText.Of(text.Key.Value, arguments));
    }
}
