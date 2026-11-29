using Sergin.SharedKernel.Application.Localizations;
using Sergin.SharedKernel.Domain.Notifications;

namespace Sergin.SharedKernel.Application.Notifications;

/// <summary>Builds the <see cref="NotificationArgument"/>s that need the text declarations.</summary>
public static class NotificationArguments
{
    /// <summary>An argument whose value is a declared text, rendered in the reader's culture.</summary>
    public static NotificationArgument Text(string name, TextDefinition text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return new NotificationArgument(name, text.Key.Value, true);
    }
}
