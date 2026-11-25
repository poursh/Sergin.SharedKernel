using Sergin.SharedKernel.Application.Localizations;

namespace Sergin.SharedKernel.Application.Notifications;

/// <summary>
/// One named value a notification's texts fill in. <see cref="Value"/> is user data shown as stored, or, when
/// <see cref="IsText"/> is true, the key of a declared text the reader's culture translates.
/// </summary>
public sealed record NotificationArgument(string Name, string Value, bool IsText)
{
    public static NotificationArgument Data(string name, string value) => new(name, value, false);

    public static NotificationArgument Text(string name, TextDefinition text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return new NotificationArgument(name, text.Key.Value, true);
    }
}
