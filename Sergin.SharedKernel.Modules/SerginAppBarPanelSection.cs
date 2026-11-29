using Sergin.SharedKernel.Application.Localizations;

namespace Sergin.SharedKernel.Modules;

/// <summary>
/// One section of the shell's app bar panel. Component types are plain <see cref="Type"/>s so this contract stays UI-free;
/// the catalog checks each is a non-abstract component with a parameterless constructor.
/// </summary>
/// <param name="Heading">The section's heading in the panel.</param>
/// <param name="Icon">The section's icon, a plain string like <see cref="SerginNavItem.Icon"/>.</param>
/// <param name="Order">Sorts sections in the panel, ties keeping module order.</param>
/// <param name="Watcher">A component that is always mounted and reports the section's state (badge, unread count).</param>
/// <param name="Body">The component shown in the panel for this section.</param>
/// <param name="Actions">An optional component for the section's heading actions.</param>
/// <param name="RecordsFinishedRuns">Whether the section needs the shell to record finished task runs.</param>
public sealed record SerginAppBarPanelSection(
    TextDefinition Heading,
    string Icon,
    int Order,
    Type Watcher,
    Type Body,
    Type? Actions = null,
    bool RecordsFinishedRuns = false);
