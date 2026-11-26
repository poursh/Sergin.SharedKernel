using Sergin.SharedKernel.Application.Notifications;
using Sergin.SharedKernel.Domain.Notifications;
using Sergin.SharedKernel.Infrastructure.Data.EFCore.Outbox;

namespace Sergin.SharedKernel.Infrastructure.Data.EFCore.Notifications;

/// <summary>
/// Raises a notification from code that has no aggregate to translate from (a task, a handler). It adds the outbox row
/// to the context and does not save, so the row rides the caller's own save and is gone if that save is not made.
/// </summary>
public interface INotificationOutbox
{
    /// <exception cref="InvalidOperationException"><paramref name="kind"/> is not in the notification catalogue.</exception>
    void Raise(
        IOutboxDbContext context,
        NotificationKind kind,
        NotificationRecipient recipient,
        IReadOnlyList<NotificationArgument> arguments,
        NotificationSubject? subject = null,
        string? href = null,
        NotificationImportance? importance = null,
        DateTime? expiresAtUtc = null);
}
