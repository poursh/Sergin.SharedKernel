using System.Diagnostics.CodeAnalysis;
using Sergin.SharedKernel.Application.Aggregates;
using Sergin.SharedKernel.Application.Commands.Configuration;
using Sergin.SharedKernel.Application.Localizations;

namespace Sergin.SharedKernel.Application.Notifications;

/// <summary>
/// Every notification kind the platform knows, as each aggregate registered it with
/// <c>AggregateFeatureBuilder.Notifications(...)</c>, plus SharedKernel's own (<see cref="WithPlatformKinds"/>). Built
/// once from the same sources as the permission catalogue, so a mistake fails host start: the same name from two
/// aggregates, a kind outside its module's schema, or a module registering the reserved <c>sys</c> schema.
/// </summary>
public sealed class NotificationCatalog
{
    private const string ReservedSchema = "sys";

    private readonly Dictionary<string, NotificationKind> byName;

    private NotificationCatalog(IEnumerable<NotificationKind> kinds)
    {
        byName = kinds.ToDictionary(kind => kind.Name, StringComparer.Ordinal);
    }

    public static NotificationCatalog Empty { get; } = new([]);

    public IReadOnlyCollection<NotificationKind> Kinds => byName.Values;

    public static NotificationCatalog FromSources(IEnumerable<ModuleConfigurationSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);

        List<(NotificationKind Kind, Type Root)> collected = [];

        foreach (ModuleConfigurationSource source in sources)
        {
            var registry = AggregateFeatureRegistry.FromConfigurationTypes(source.AggregateConfigurationTypes);

            foreach (Type root in registry.ConfiguredTypes)
            {
                foreach (NotificationKind kind in registry.NotificationsOf(root))
                {
                    CheckSchema(source.Schema, root, kind);
                    collected.Add((kind, root));
                }
            }
        }

        foreach (IGrouping<string, (NotificationKind Kind, Type Root)> group in collected.GroupBy(entry => entry.Kind.Name, StringComparer.Ordinal))
        {
            Type[] roots = [.. group.Select(entry => entry.Root).Distinct()];

            if (roots.Length > 1)
            {
                throw new InvalidOperationException(
                    $"{group.Key} is registered by more than one aggregate: {string.Join(", ", roots.Select(root => root.FullName))}. "
                    + "A notification kind belongs to exactly one aggregate.");
            }
        }

        return new NotificationCatalog(collected.Select(entry => entry.Kind).DistinctBy(kind => kind.Name, StringComparer.Ordinal));
    }

    /// <summary>A catalog with <paramref name="kinds"/> added: SharedKernel's own, which live in the <c>sys</c> schema.</summary>
    public NotificationCatalog WithPlatformKinds(IEnumerable<NotificationKind> kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);

        NotificationKind[] platform = [.. kinds];

        foreach (NotificationKind kind in platform)
        {
            if (kind.Schema != ReservedSchema)
            {
                throw new InvalidOperationException($"{kind.Name} is a platform notification kind but is not in the '{ReservedSchema}' schema.");
            }

            if (byName.ContainsKey(kind.Name))
            {
                throw new InvalidOperationException($"{kind.Name} is already in the notification catalogue.");
            }
        }

        return new NotificationCatalog([.. byName.Values, .. platform]);
    }

    public bool TryGet(string name, [NotNullWhen(true)] out NotificationKind? kind)
    {
        ArgumentNullException.ThrowIfNull(name);

        return byName.TryGetValue(name, out kind);
    }

    /// <summary>
    /// Refuses a raise that could not render, at raise time, wherever it was raised from (<c>INotificationOutbox</c> or a
    /// translator; both meet where the outbox row is made): a kind the catalogue does not hold, an authored kind (an
    /// administrator message is stored directly; raised it would carry no text), and a placeholder in the kind's default
    /// title or body that no argument fills. Kinds declare no argument list, so the default texts are the declaration.
    /// </summary>
    public void EnsureRaisable(NotificationRaisedIntegrationEvent raised)
    {
        ArgumentNullException.ThrowIfNull(raised);

        if (!TryGet(raised.Kind, out NotificationKind? kind))
        {
            throw new InvalidOperationException(
                $"{raised.Kind} is not in the notification catalogue. Register it with builder.Notifications(...) "
                + "in the aggregate's feature configuration.");
        }

        if (kind.IsAuthored)
        {
            throw new InvalidOperationException(
                $"{kind.Name} is an authored notification kind: its title and body are typed by a person and stored by its "
                + "module directly, so it cannot be raised.");
        }

        HashSet<string> given = [.. (raised.Arguments ?? []).Select(argument => argument.Name)];
        string[] missing =
        [
            .. new[] { kind.Title, kind.Body }
                .OfType<TextDefinition>()
                .SelectMany(text => text.Placeholders)
                .Distinct(StringComparer.Ordinal)
                .Where(placeholder => !given.Contains(placeholder))
                .Order(StringComparer.Ordinal),
        ];

        if (missing.Length > 0)
        {
            throw new InvalidOperationException(
                $"{kind.Name} is raised without the argument(s) {string.Join(", ", missing)} its texts use. "
                + "Pass a NotificationArgument for every {Placeholder} in the kind's title and body.");
        }
    }

    private static void CheckSchema(string? schema, Type root, NotificationKind kind)
    {
        if (kind.Schema == ReservedSchema)
        {
            throw new InvalidOperationException(
                $"{root.FullName} registers {kind.Name}, but the '{ReservedSchema}' schema is reserved "
                + "for the platform's own notification kinds; a module registers kinds in its own schema.");
        }

        if (schema is not null && kind.Schema != schema)
        {
            throw new InvalidOperationException(
                $"{root.FullName} registers {kind.Name}, which is outside its module's schema: expected {schema}.*.");
        }
    }
}
