using Sergin.SharedKernel.Domain.Securities;

namespace Sergin.SharedKernel.Application.Notifications;

/// <summary>
/// Who a notification is for: one user, or an audience, meaning everyone who holds
/// <see cref="RequiredPermission"/> on <see cref="AudienceScopeId"/> (or only that scope when no permission is named).
/// Flat on purpose, so it serializes plainly; exactly one of <see cref="UserId"/> and <see cref="AudienceScopeId"/> is set.
/// </summary>
public sealed record NotificationRecipient
{
    public NotificationRecipient(Guid? userId, Guid? audienceScopeId, string? requiredPermission)
    {
        if (userId.HasValue == audienceScopeId.HasValue)
        {
            throw new ArgumentException("A notification recipient is exactly one of a user or an audience scope.", nameof(userId));
        }

        if (userId.HasValue && requiredPermission is not null)
        {
            throw new ArgumentException("A permission only narrows an audience; a user recipient carries none.", nameof(requiredPermission));
        }

        UserId = userId;
        AudienceScopeId = audienceScopeId;
        RequiredPermission = requiredPermission;
    }

    public Guid? UserId { get; }

    public Guid? AudienceScopeId { get; }

    public string? RequiredPermission { get; }

    public static NotificationRecipient ForUser(Guid userId) => new(userId, null, null);

    public static NotificationRecipient ForAudience(Guid scopeId, PermissionDefinition? permission = null) =>
        new(null, scopeId, permission?.Permission.Value);
}
