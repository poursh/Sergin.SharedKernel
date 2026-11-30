using Sergin.SharedKernel.Application.Notifications;
using Sergin.SharedKernel.Domain.Tasks;

namespace Sergin.SharedKernel.Application.Tasks;

/// <summary>
/// The notification kinds a finished task run raises for the person it ran for, and the rule that says when. A run a
/// person asked for (started now, run now, run once) always tells them how it ended; a cron firing only tells them when it
/// did not fully work, since a nightly success nobody asked about is noise.
/// </summary>
public static class TaskNotifications
{
    /// <summary>The query parameter the Task runs page opens a single run by.</summary>
    public const string RunQueryParameter = "run";

    /// <summary>The Task runs page, which a run's alert links to when the run has no one record to name.</summary>
    public const string RunsRoute = "/sys/tasks/runs";

    /// <summary>
    /// The argument a failed run's alert stores its first failed item's error code in, beside <c>Error</c> (its description):
    /// a renderer shows the code's declared text in the reader's language when there is one, and the description otherwise.
    /// No text uses it as a placeholder.
    /// </summary>
    public const string ErrorCodeArgument = "ErrorCode";

    public static NotificationKind Succeeded { get; } = NotificationKind.Create(
        "sys.task.succeeded", TaskTexts.Notifications.SucceededTitle, TaskTexts.Notifications.SucceededBody);

    public static NotificationKind PartlyFailed { get; } = NotificationKind.Create(
        "sys.task.partly-failed", TaskTexts.Notifications.PartlyFailedTitle, TaskTexts.Notifications.PartlyFailedBody);

    public static NotificationKind Failed { get; } = NotificationKind.Create(
        "sys.task.failed", TaskTexts.Notifications.FailedTitle, TaskTexts.Notifications.FailedBody);

    public static NotificationKind Cancelled { get; } = NotificationKind.Create(
        "sys.task.cancelled", TaskTexts.Notifications.CancelledTitle, TaskTexts.Notifications.CancelledBody);

    // The same four, each saying how many records were skipped because they were busy: a body has no optional sentence.
    public static NotificationKind SucceededSkipped { get; } = NotificationKind.Create(
        "sys.task.succeeded-skipped", TaskTexts.Notifications.SucceededTitle, TaskTexts.Notifications.SucceededSkippedBody);

    public static NotificationKind PartlyFailedSkipped { get; } = NotificationKind.Create(
        "sys.task.partly-failed-skipped", TaskTexts.Notifications.PartlyFailedTitle, TaskTexts.Notifications.PartlyFailedSkippedBody);

    public static NotificationKind FailedSkipped { get; } = NotificationKind.Create(
        "sys.task.failed-skipped", TaskTexts.Notifications.FailedTitle, TaskTexts.Notifications.FailedSkippedBody);

    public static NotificationKind CancelledSkipped { get; } = NotificationKind.Create(
        "sys.task.cancelled-skipped", TaskTexts.Notifications.CancelledTitle, TaskTexts.Notifications.CancelledSkippedBody);

    public static IReadOnlyList<NotificationKind> Kinds { get; } =
        [Succeeded, PartlyFailed, Failed, Cancelled, SucceededSkipped, PartlyFailedSkipped, FailedSkipped, CancelledSkipped];

    /// <summary>
    /// The kind to raise for a run that ended as <paramref name="outcome"/> after being started as <paramref name="trigger"/>,
    /// the one counting them when <paramref name="skipped"/> records were skipped; null for none.
    /// </summary>
    public static NotificationKind? KindFor(TaskRunTrigger trigger, RunOutcome outcome, int skipped = 0) => outcome switch
    {
        RunOutcome.PartlyFailed => skipped > 0 ? PartlyFailedSkipped : PartlyFailed,
        RunOutcome.Failed => skipped > 0 ? FailedSkipped : Failed,
        RunOutcome.Succeeded when trigger != TaskRunTrigger.Schedule => skipped > 0 ? SucceededSkipped : Succeeded,
        RunOutcome.Cancelled when trigger != TaskRunTrigger.Schedule => skipped > 0 ? CancelledSkipped : Cancelled,
        _ => null,
    };
}
