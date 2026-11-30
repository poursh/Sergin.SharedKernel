namespace Sergin.SharedKernel.Domain.Notifications;

/// <summary>
/// One named value a notification's texts fill in. <see cref="Value"/> is user data shown as stored, or, when
/// <see cref="IsText"/> is true, the key of a declared text the reader's culture translates. A text argument is built
/// with <c>NotificationArguments.Text</c> in SharedKernel.Application, which can see the text declarations.
/// </summary>
public sealed record NotificationArgument(string Name, string Value, bool IsText) : IValueObject
{
    public static NotificationArgument Data(string name, string value) => new(name, value, false);
}
