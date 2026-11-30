using Sergin.SharedKernel.Application.Localizations;

namespace Sergin.SharedKernel.Application.Tasks;

/// <summary>The task texts, under <c>common.tasks.*</c>; collected by <c>TextSource.Common</c>.</summary>
public static class TaskTexts
{
    public static readonly TextCategory Category = TextCategory.Create("Common", "Tasks");

    private static readonly TextCategory errors = Category.Child("Errors");

    public static readonly TextDefinition Singular = Category.Text("Singular", "Schedule");

    /// <summary>The management validators: the template is not a <c>Schedulable()</c> task, or belongs to another module.</summary>
    public static readonly TextDefinition NotSchedulable = errors.Text("NotSchedulable", "This command cannot be scheduled.");

    /// <summary>More than one record picked for a command that does not run once per selected row.</summary>
    public static readonly TextDefinition TooManyTargets = errors.Text("TooManyTargets", "This command cannot be scheduled for that many records.");

    public static readonly TextDefinition NoTargets = errors.Text("NoTargets", "Pick at least one record.");

    /// <summary>The same record picked twice: a schedule holds each record once.</summary>
    public static readonly TextDefinition DuplicateTargets = errors.Text("DuplicateTargets", "Each record can be picked only once.");

    /// <summary>A target picked for a task that acts on one record, with no record id.</summary>
    public static readonly TextDefinition TargetWithoutId = errors.Text("TargetWithoutId", "Each picked record must have an id.");

    /// <summary>A start refused for one picked record and not the others: the record, as the person saw it, then why.</summary>
    public static readonly TextDefinition TargetRefused = errors.Text("TargetRefused", "{Target}: {Error}");

    public static readonly TextDefinition InvalidCron = errors.Text("InvalidCron", "'{PropertyName}' is not a schedule the job engine can run.");

    public static readonly TextDefinition InvalidTimeZone = errors.Text("InvalidTimeZone", "'{PropertyName}' is not a known time zone.");

    /// <summary>An edit whose template is another command than the one the schedule was saved with.</summary>
    public static readonly TextDefinition CommandChanged = errors.Text("CommandChanged", "A saved schedule always sends the same command.");

    /// <summary>A task (<c>ITaskCommand</c>) sent inline instead of started as a run.</summary>
    public static readonly TextDefinition MustRunAsTask = errors.Text("MustRunAsTask", "This action runs as a task. Start it instead of sending it.");

    /// <summary>A run item stopped because its task reported no progress for its inactivity timeout.</summary>
    public static readonly TextDefinition TimedOut = errors.Text("TimedOut", "Timed out after {Timeout} without progress.");

    /// <summary>A run item stopped at its task's <c>MaxDuration</c>, however it reported.</summary>
    public static readonly TextDefinition MaxDurationExceeded = errors.Text("MaxDurationExceeded", "Stopped after the {MaxDuration} limit.");

    /// <summary>A record picked for a task over the whole collection (<c>ITaskCommand&lt;TRoot&gt;</c>), which takes none.</summary>
    public static readonly TextDefinition CollectionTargets = errors.Text("CollectionTargets", "This task works on the whole collection. Pick no record.");

    /// <summary>A start of a collection task while a run of it is still running in the same scope.</summary>
    public static readonly TextDefinition AlreadyRunning = errors.Text("AlreadyRunning", "{Task} is already running in {Scope}.");

    /// <summary>A start over one record that already has an unfinished run of a task taking one per record.</summary>
    public static readonly TextDefinition AlreadyRunningOnRecord =
        errors.Text("AlreadyRunningOnRecord", "{Task} is already running on {Target}.");

    /// <summary>A start over several records, every one of which already has an unfinished run of the task.</summary>
    public static readonly TextDefinition AlreadyRunningOnRecords =
        errors.Text("AlreadyRunningOnRecords", "{Task} is already running on all {Count} selected records.");

    /// <summary>Why a run's item was not sent: stored on the item as it is, in English.</summary>
    public static readonly TextDefinition SkippedAlreadyRunning =
        errors.Text("SkippedAlreadyRunning", "Skipped: already running on this record.");

    /// <summary>A cancel of a run that already finished.</summary>
    public static readonly TextDefinition RunFinished = errors.Text("RunFinished", "This run has already finished.");

    /// <summary>A cancel of a run whose task declares <c>NotCancelable()</c>.</summary>
    public static readonly TextDefinition NotCancelable = errors.Text("NotCancelable", "This task cannot be cancelled.");

    /// <summary>The run list's field and status texts, under <c>common.tasks.run-list.*</c>.</summary>
    public static class RunList
    {
#pragma warning disable S3218 // Every nested texts class names its own category Category.
        public static readonly TextCategory Category = TaskTexts.Category.Child("RunList");
#pragma warning restore S3218

        public static readonly FieldText StartedAt = Category.Field("StartedAt", "Started");

        public static readonly FieldText Task = Category.Field("Task", "Task");

        public static readonly FieldText Run = Category.Field("Run", "Run");

        public static readonly FieldText Trigger = Category.Field("Trigger", "Trigger");

        public static readonly FieldText Status = Category.Field("Status", "Status");

        public static readonly FieldText StartedBy = Category.Field("StartedBy", "Started by");

        public static readonly FieldText Aggregate = Category.Field("Aggregate", "Aggregate");

        public static readonly EnumTexts<RunOutcome> Outcomes = Category.Values(
            (RunOutcome.Running, "Running", null),
            (RunOutcome.Succeeded, "Succeeded", null),
            (RunOutcome.PartlyFailed, "Partly failed", null),
            (RunOutcome.Failed, "Failed", null),
            (RunOutcome.Cancelled, "Cancelled", null),
            (RunOutcome.Skipped, "Skipped", null));
    }

    /// <summary>The titles and bodies of the task notification kinds, under <c>common.tasks.notifications.*</c>.</summary>
    public static class Notifications
    {
#pragma warning disable S3218 // Every nested texts class names its own category Category.
        public static readonly TextCategory Category = TaskTexts.Category.Child("Notifications");
#pragma warning restore S3218

        public static readonly TextDefinition SucceededTitle = Category.Text("SucceededTitle", "Task finished");

        public static readonly TextDefinition SucceededBody = Category.Text("SucceededBody", "{Task} finished. Records: {Target}.");

        public static readonly TextDefinition PartlyFailedTitle = Category.Text("PartlyFailedTitle", "Task partly failed");

        public static readonly TextDefinition PartlyFailedBody = Category.Text("PartlyFailedBody", "{Task} partly failed. Records: {Target}. {Error}");

        public static readonly TextDefinition FailedTitle = Category.Text("FailedTitle", "Task failed");

        public static readonly TextDefinition FailedBody = Category.Text("FailedBody", "{Task} failed. Records: {Target}. {Error}");

        public static readonly TextDefinition CancelledTitle = Category.Text("CancelledTitle", "Task cancelled");

        public static readonly TextDefinition CancelledBody = Category.Text("CancelledBody", "{Task} was cancelled. Records: {Target}.");

        public static readonly TextDefinition SucceededSkippedBody =
            Category.Text("SucceededSkippedBody", "{Task} finished. Records: {Target}. {Skipped} skipped: already running.");

        public static readonly TextDefinition PartlyFailedSkippedBody = Category.Text(
            "PartlyFailedSkippedBody", "{Task} partly failed. Records: {Target}. {Error} {Skipped} skipped: already running.");

        public static readonly TextDefinition FailedSkippedBody = Category.Text(
            "FailedSkippedBody", "{Task} failed. Records: {Target}. {Error} {Skipped} skipped: already running.");

        public static readonly TextDefinition CancelledSkippedBody =
            Category.Text("CancelledSkippedBody", "{Task} was cancelled. Records: {Target}. {Skipped} skipped: already running.");
    }
}
