using System.Reflection;
using Microsoft.AspNetCore.Components;
using Sergin.SharedKernel.Modules;
using Sergin.SharedKernel.Presentation.Blazor.Navigation;

namespace Sergin.SharedKernel.Presentation.Blazor.Modules;

public sealed class SerginUiModuleCatalog
{
    public SerginUiModuleCatalog(
        IReadOnlyCollection<ISerginWebUiModule> modules, IReadOnlyCollection<SerginShellNavEntry>? shellEntries = null)
    {
        Modules = modules;
        AppBarComponents = [.. modules.SelectMany(module => Checked(module, nameof(ISerginWebUiModule.AppBarComponents), module.AppBarComponents))];
        PageBannerComponents = [.. modules.SelectMany(module => Checked(module, nameof(ISerginWebUiModule.PageBannerComponents), module.PageBannerComponents))];
        AppBarPanelSections =
        [
            .. modules
                .SelectMany(module => CheckedSections(module, module.AppBarPanelSections))
                .OrderBy(section => section.Order)
        ];
        RecordsFinishedRuns = AppBarPanelSections.Any(section => section.RecordsFinishedRuns);
        ShellEntries = shellEntries ?? [];
        RoutableAssemblies = [.. modules.Select(module => module.UiAssembly), typeof(SerginUiModuleCatalog).Assembly];
        NavSections =
        [
            .. modules
                .Select(module => (Group: module.NavGroup, Subsection: new SerginNavSubsection(module.NavCaption, [.. InDrawerOrder(module.NavItems)])))
                .Concat(ShellEntries.Select(entry => (entry.Group, Subsection: new SerginNavSubsection(entry.Caption, [.. InDrawerOrder(entry.Items)]))))
                .Where(pair => pair.Subsection.Items.Count > 0)
                .GroupBy(pair => pair.Group, pair => pair.Subsection)
                .OrderBy(group => group.Key.Order)
                .ThenBy(group => group.Key.Title.Default, StringComparer.Ordinal)
                .Select(group => new SerginNavSection(group.Key, [.. InDrawerOrder(group)]))
        ];
        NavItems = [.. NavSections.SelectMany(section => section.Items)];
    }

    private SerginUiModuleCatalog(SerginUiModuleCatalog source, IReadOnlyList<SerginAppBarPanelSection> sections)
    {
        Modules = source.Modules;
        AppBarComponents = source.AppBarComponents;
        PageBannerComponents = source.PageBannerComponents;
        ShellEntries = source.ShellEntries;
        RoutableAssemblies = source.RoutableAssemblies;
        NavSections = source.NavSections;
        NavItems = source.NavItems;
        AppBarPanelSections = sections;
        RecordsFinishedRuns = sections.Any(section => section.RecordsFinishedRuns);
    }

    public IReadOnlyCollection<ISerginWebUiModule> Modules { get; }

    /// <summary>
    /// Every module's app bar panel sections, stably sorted by <see cref="SerginAppBarPanelSection.Order"/> (ties keep module order).
    /// </summary>
    public IReadOnlyList<SerginAppBarPanelSection> AppBarPanelSections { get; }

    /// <summary>
    /// Whether any section itself shows the user's finished task runs (the inbox does, through the sys.task.* kinds); the panel then drops its Finished block and Clear.
    /// </summary>
    public bool RecordsFinishedRuns { get; }

    /// <summary>
    /// The same catalog with these panel sections instead; a test seam.
    /// </summary>
    internal SerginUiModuleCatalog WithAppBarPanelSections(IReadOnlyList<SerginAppBarPanelSection> sections) => new(this, sections);

    /// <summary>
    /// Every module's app bar components, in module order, for the layout to render after the app bar panel.
    /// </summary>
    public IReadOnlyCollection<Type> AppBarComponents { get; }

    /// <summary>
    /// Every module's page banner components, in module order, for the layout to render above the breadcrumb strip.
    /// </summary>
    public IReadOnlyCollection<Type> PageBannerComponents { get; }

    /// <summary>
    /// Entries the shell contributes to the drawer itself, beside the modules'.
    /// </summary>
    public IReadOnlyCollection<SerginShellNavEntry> ShellEntries { get; }

    /// <summary>
    /// Every assembly the router must scan for <c>@page</c> templates: each module's UI assembly, plus the
    /// shell's own, which carries <c>SerginHomePage</c>.
    /// </summary>
    /// <remarks>
    /// The shell assembly belongs here rather than only in the host bootstrap's
    /// <c>AddAdditionalAssemblies(...)</c> call because it has two consumers, and missing either one
    /// breaks half the routing: the bootstrap maps the server-side endpoint, while a host's
    /// <c>Routes.razor</c> feeds the same list to <c>Router.AdditionalAssemblies</c> for in-app
    /// navigation. Adding it here reaches both without any host having to change.
    ///
    /// It does not widen the route-prefix guard, which walks <see cref="Modules"/> — so the shell's own
    /// "/" is exempt from the <c>/{schema}/</c> rule that module pages must follow, which is the point.
    /// </remarks>
    public IReadOnlyCollection<Assembly> RoutableAssemblies { get; }

    /// <summary>
    /// One section per group (modules returning the same group share a section), groups ordered by <see cref="SerginNavGroup.Order"/> then title.
    /// Inside a group, one subsection per module under its <see cref="ISerginWebUiModule.NavCaption"/>, ordered by the module's lowest
    /// <see cref="SerginNavItem.Order"/> then caption, each subsection's entries by <see cref="SerginNavItem.Order"/> then label (ordinal throughout).
    /// A module with no entries gets no subsection.
    /// </summary>
    public IReadOnlyCollection<SerginNavSection> NavSections { get; }

    /// <summary>
    /// Every module's entries, flattened in drawer order.
    /// </summary>
    public IReadOnlyCollection<SerginNavItem> NavItems { get; }

    /// <summary>
    /// The group of the module whose entry has exactly this href, or <see langword="null"/> when no module entry
    /// has it. The breadcrumb strip uses it to name the module of a trail's section step.
    /// </summary>
    public SerginNavGroup? GroupOf(string href)
        => NavSections.FirstOrDefault(section => section.Items.Any(item => item.Href == href))?.Group;

    private static IEnumerable<Type> Checked(ISerginWebUiModule module, string slot, IReadOnlyCollection<Type> types)
    {
        foreach (Type type in types)
        {
            if (!typeof(IComponent).IsAssignableFrom(type) || type.IsAbstract || type.IsInterface || type.GetConstructor(Type.EmptyTypes) is null)
            {
                throw new InvalidOperationException(
                    $"Module {module.Name} lists {type.FullName} in {slot}, which is not a non-abstract component with a parameterless constructor.");
            }
        }

        return types;
    }

    private static IEnumerable<SerginAppBarPanelSection> CheckedSections(
        ISerginWebUiModule module, IReadOnlyCollection<SerginAppBarPanelSection> sections)
    {
        string slot = nameof(ISerginWebUiModule.AppBarPanelSections);
        foreach (SerginAppBarPanelSection section in sections)
        {
            _ = Checked(module, $"{slot}.{nameof(SerginAppBarPanelSection.Watcher)}", [section.Watcher]).ToList();
            _ = Checked(module, $"{slot}.{nameof(SerginAppBarPanelSection.Body)}", [section.Body]).ToList();
            if (section.Actions is not null)
            {
                _ = Checked(module, $"{slot}.{nameof(SerginAppBarPanelSection.Actions)}", [section.Actions]).ToList();
            }
        }

        return sections;
    }

    private static IEnumerable<SerginNavSubsection> InDrawerOrder(IEnumerable<SerginNavSubsection> subsections)
        => subsections
            .OrderBy(subsection => subsection.Items.First().Order)
            .ThenBy(subsection => subsection.Caption?.Default, StringComparer.Ordinal);

    private static IEnumerable<SerginNavItem> InDrawerOrder(IEnumerable<SerginNavItem> items)
        => items.OrderBy(item => item.Order).ThenBy(item => item.Label.Default, StringComparer.Ordinal);
}
