using Sergin.SharedKernel.Application.Notifications;
using Sergin.SharedKernel.Application.Times;
using Sergin.SharedKernel.Domain.Notifications;
using Sergin.SharedKernel.Infrastructure.Data.EFCore.Outbox;

namespace Sergin.SharedKernel.Infrastructure.Data.EFCore.Notifications;

internal sealed class NotificationOutbox(NotificationCatalog catalog, OutboxMessageFactory messageFactory, IDateTimeProvider clock) : INotificationOutbox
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

        if (!catalog.TryGet(kind.Name, out _))
        {
            throw new InvalidOperationException(
                $"{kind.Name} is not in the notification catalogue. Register it with builder.Notifications(...) "
                + "in the aggregate's feature configuration.");
        }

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
