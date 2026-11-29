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

    public static IReadOnlyList<NotificationKind> Kinds { get; } = [Succeeded, PartlyFailed, Failed, Cancelled];

    /// <summary>The kind to raise for a run that ended as <paramref name="outcome"/> after being started as <paramref name="trigger"/>; null for none.</summary>
    public static NotificationKind? KindFor(TaskRunTrigger trigger, RunOutcome outcome) => outcome switch
    {
        RunOutcome.PartlyFailed => PartlyFailed,
        RunOutcome.Failed => Failed,
        RunOutcome.Succeeded when trigger != TaskRunTrigger.Schedule => Succeeded,
        RunOutcome.Cancelled when trigger != TaskRunTrigger.Schedule => Cancelled,
        _ => null,
    };
}
