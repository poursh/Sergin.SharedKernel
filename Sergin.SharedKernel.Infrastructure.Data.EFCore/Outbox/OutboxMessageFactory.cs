using System.Diagnostics;
using Sergin.SharedKernel.Application.Events.Integration;
using Sergin.SharedKernel.Application.Notifications;

namespace Sergin.SharedKernel.Infrastructure.Data.EFCore.Outbox;

/// <summary>
/// Builds the <see cref="OutboxMessage"/> for one integration event: its wire name, its JSON, and the correlation and
/// causation of the delivery it is raised in. The one place a row is made, shared by <see cref="OutboxWriter"/> and
/// the notification outbox, so a raised notification is checked against the catalogue here whichever path raised it
/// (<see cref="NotificationCatalog.EnsureRaisable"/>): a mistake throws in the raising save, which then saves nothing.
/// </summary>
internal sealed class OutboxMessageFactory(
    IIntegrationEventTypeRegistry registry,
    IIntegrationEventSerializer serializer,
    IntegrationEventContextAccessor eventContext,
    NotificationCatalog notificationCatalog)
{
    public OutboxMessage Create(IIntegrationEvent integrationEvent, string? fallbackCorrelationId = null)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        if (integrationEvent is NotificationRaisedIntegrationEvent raised)
        {
            notificationCatalog.EnsureRaisable(raised);
        }

        string correlationId = eventContext.CorrelationId
            ?? Activity.Current?.TraceId.ToString()
            ?? fallbackCorrelationId
            ?? Guid.CreateVersion7().ToString();

        return OutboxMessage.Create(
            registry.NameOf(integrationEvent.GetType()),
            serializer.Serialize(integrationEvent),
            integrationEvent.OccurredOnUtc,
            correlationId,
            eventContext.CausationMessageId);
    }
}
