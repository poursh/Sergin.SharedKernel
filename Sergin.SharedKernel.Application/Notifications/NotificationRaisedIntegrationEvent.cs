using Sergin.SharedKernel.Application.Events.Integration;
using Sergin.SharedKernel.Domain.Notifications;

namespace Sergin.SharedKernel.Application.Notifications;

/// <summary>
/// A notification raised by a module: what happened (<see cref="Kind"/>, the declared name), to whom, with which
/// argument values and about which record. Carries names and values only, never rendered text, so every reader sees
/// it in their own culture. Written to the outbox in the raising save; the Notifications module stores it.
/// </summary>
[IntegrationEventName("sk.notifications.raised.v1")]
public sealed record NotificationRaisedIntegrationEvent(
    Guid Id,
    DateTime OccurredOnUtc,
    string Kind,
    NotificationRecipient Recipient,
    IReadOnlyList<NotificationArgument> Arguments,
    NotificationSubject? Subject,
    string? Href,
    NotificationImportance Importance,
    DateTime? ExpiresAtUtc) : IIntegrationEvent;
