namespace Sergin.SharedKernel.Application.Notifications;

/// <summary>The record a notification is about: its module schema, its root type's name and its id.</summary>
public sealed record NotificationSubject(string Schema, string Root, Guid Id);
