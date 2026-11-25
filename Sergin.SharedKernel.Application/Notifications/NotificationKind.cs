using System.Text.RegularExpressions;
using Sergin.SharedKernel.Application.Localizations;
using Sergin.SharedKernel.Domain;

namespace Sergin.SharedKernel.Application.Notifications;

/// <summary>How prominently a notification of a kind is shown.</summary>
public enum NotificationImportance
{
    Normal = 0,
    Important = 1,
}

/// <summary>
/// A kind of notification an aggregate declares, the way it declares a permission: a dot-separated kebab-case name
/// <c>&lt;schema&gt;.&lt;resource&gt;.&lt;verb&gt;</c> (at least three segments, the first the module's schema), plus the
/// declared texts a person sees. Equality is by name.
/// </summary>
public sealed partial class NotificationKind : IEquatable<NotificationKind>
{
    private const int MinSegments = 3;
    private const int MaxLength = 300;

    private NotificationKind(string name, TextDefinition title, TextDefinition? body, NotificationImportance importance)
    {
        Name = name;
        Schema = name.Split(SerginStringKey.Separator)[0];
        Title = title;
        Body = body;
        Importance = importance;
    }

    public string Name { get; }

    /// <summary>The module schema the kind belongs to: the first segment of its name.</summary>
    public string Schema { get; }

    public TextDefinition Title { get; }

    public TextDefinition? Body { get; }

    public NotificationImportance Importance { get; }

    public static NotificationKind Create(
        string name,
        TextDefinition title,
        TextDefinition? body = null,
        NotificationImportance importance = NotificationImportance.Normal)
    {
        ArgumentNullException.ThrowIfNull(title);

        if (string.IsNullOrEmpty(name) || name.Length > MaxLength || !NameFormat().IsMatch(name) || name.Split(SerginStringKey.Separator).Length < MinSegments)
        {
            // Name the value: this runs in a static initializer, where the caller sees only the failing class.
            throw new ArgumentException(
                $"'{name}' is not a valid notification kind name: use at least {MinSegments} dot-separated kebab-case segments, e.g. 'dm.device.created'.",
                nameof(name));
        }

        return new NotificationKind(name, title, body, importance);
    }

    public bool Equals(NotificationKind? other) => other is not null && Name == other.Name;

    public override bool Equals(object? obj) => Equals(obj as NotificationKind);

    public override int GetHashCode() => Name.GetHashCode(StringComparison.Ordinal);

    public override string ToString() => Name;

    [GeneratedRegex(SerginStringKey.Format)]
    private static partial Regex NameFormat();
}
