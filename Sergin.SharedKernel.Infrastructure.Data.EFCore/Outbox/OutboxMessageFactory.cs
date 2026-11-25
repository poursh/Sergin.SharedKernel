using System.Diagnostics;
using Sergin.SharedKernel.Application.Events.Integration;

namespace Sergin.SharedKernel.Infrastructure.Data.EFCore.Outbox;

/// <summary>
/// Builds the <see cref="OutboxMessage"/> for one integration event: its wire name, its JSON, and the correlation and
/// causation of the delivery it is raised in. The one place a row is made, shared by <see cref="OutboxWriter"/> and
/// the notification outbox.
/// </summary>
internal sealed class OutboxMessageFactory(
    IIntegrationEventTypeRegistry registry,
    IIntegrationEventSerializer serializer,
    IntegrationEventContextAccessor eventContext)
{
    public OutboxMessage Create(IIntegrationEvent integrationEvent, string? fallbackCorrelationId = null)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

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
