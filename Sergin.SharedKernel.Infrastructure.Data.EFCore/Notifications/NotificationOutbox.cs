using Sergin.SharedKernel.Application.Notifications;
using Sergin.SharedKernel.Application.Times;
using Sergin.SharedKernel.Domain.Notifications;
using Sergin.SharedKernel.Infrastructure.Data.EFCore.Outbox;

namespace Sergin.SharedKernel.Infrastructure.Data.EFCore.Notifications;

// The catalogue check is the message factory's, where this path and a translator's meet.
internal sealed class NotificationOutbox(OutboxMessageFactory messageFactory, IDateTimeProvider clock) : INotificationOutbox
{
    public void Raise(
        IOutboxDbContext context,
        NotificationKind kind,
        NotificationRecipient recipient,
        IReadOnlyList<NotificationArgument> arguments,
        NotificationSubject? subject = null,
        string? href = null,
        NotificationImportance? importance = null,
        DateTime? expiresAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(kind);
        ArgumentNullException.ThrowIfNull(recipient);
        ArgumentNullException.ThrowIfNull(arguments);

        var raised = new NotificationRaisedIntegrationEvent(
            Guid.CreateVersion7(),
            clock.UtcNow,
            kind.Name,
            recipient,
            arguments,
            subject,
            href,
            importance ?? kind.Importance,
            expiresAtUtc);

        context.OutboxMessages.Add(messageFactory.Create(raised));
    }
}
