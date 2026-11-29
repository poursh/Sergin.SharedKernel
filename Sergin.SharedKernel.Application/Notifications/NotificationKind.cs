using System.Text.RegularExpressions;
using Sergin.SharedKernel.Application.Localizations;
using Sergin.SharedKernel.Domain;
using Sergin.SharedKernel.Domain.Notifications;

namespace Sergin.SharedKernel.Application.Notifications;

/// <summary>
/// A kind of notification an aggregate declares, the way it declares a permission: a dot-separated kebab-case name
/// <c>&lt;schema&gt;.&lt;resource&gt;.&lt;verb&gt;</c> (at least three segments, the first the module's schema), plus the
/// declared texts a person sees. Equality is by name.
/// </summary>
public sealed partial class NotificationKind : IEquatable<NotificationKind>
{
    private const int MinSegments = 3;
    private const int MaxLength = 300;

    private NotificationKind(string name, TextDefinition title, TextDefinition? body, NotificationImportance importance, bool isAuthored)
    {
        Name = name;
        Schema = name.Split(SerginStringKey.Separator)[0];
        Title = title;
        Body = body;
        Importance = importance;
        IsAuthored = isAuthored;
    }

    public string Name { get; }

    /// <summary>The module schema the kind belongs to: the first segment of its name.</summary>
    public string Schema { get; }

    public TextDefinition Title { get; }

    public TextDefinition? Body { get; }

    public NotificationImportance Importance { get; }

    /// <summary>
    /// True for a kind whose title and body a person typed (an administrator message): its module stores it directly, so
    /// it is never raised through the outbox, where it would carry no text. <see cref="Title"/> and <see cref="Body"/>
    /// only name the kind.
    /// </summary>
    public bool IsAuthored { get; }

    public static NotificationKind Create(
        string name,
        TextDefinition title,
        TextDefinition? body = null,
        NotificationImportance importance = NotificationImportance.Normal) => Build(name, title, body, importance, isAuthored: false);

    /// <summary>
    /// A kind whose title and body a person types (see <see cref="IsAuthored"/>): stored directly by its module, refused
    /// when raised through the outbox.
    /// </summary>
    public static NotificationKind CreateAuthored(
        string name,
        TextDefinition title,
        TextDefinition? body = null,
        NotificationImportance importance = NotificationImportance.Normal) => Build(name, title, body, importance, isAuthored: true);

    public bool Equals(NotificationKind? other) => other is not null && Name == other.Name;

    public override bool Equals(object? obj) => Equals(obj as NotificationKind);

    public override int GetHashCode() => Name.GetHashCode(StringComparison.Ordinal);

    public override string ToString() => Name;

    private static NotificationKind Build(
        string name,
        TextDefinition title,
        TextDefinition? body,
        NotificationImportance importance,
        bool isAuthored)
    {
        ArgumentNullException.ThrowIfNull(title);

        if (string.IsNullOrEmpty(name) || name.Length > MaxLength || !NameFormat().IsMatch(name) || name.Split(SerginStringKey.Separator).Length < MinSegments)
        {
            // Name the value: this runs in a static initializer, where the caller sees only the failing class.
            throw new ArgumentException(
                $"'{name}' is not a valid notification kind name: use at least {MinSegments} dot-separated kebab-case segments, e.g. 'dm.device.created'.",
                nameof(name));
        }

        return new NotificationKind(name, title, body, importance, isAuthored);
    }

    [GeneratedRegex(SerginStringKey.Format)]
    private static partial Regex NameFormat();
}
