using Sergin.SharedKernel.Application.Localizations;

namespace Sergin.SharedKernel.Modules;

/// <summary>
/// One section of the shell's app bar panel. Component types are plain <see cref="Type"/>s so this contract stays UI-free;
/// the catalog checks each is a non-abstract component with a parameterless constructor.
/// </summary>
/// <param name="Heading">The section's heading in the panel.</param>
/// <param name="Icon">The section's icon, a plain string like <see cref="SerginNavItem.Icon"/>.</param>
/// <param name="Order">Sorts sections in the panel, ties keeping module order.</param>
/// <param name="Watcher">A component that is always rendered, also while the modal is closed, and reports the section's state (dot, label).</param>
/// <param name="Body">The component shown in the panel for this section, rendered only while the modal is open.</param>
/// <param name="Actions">An optional component rendered in the modal's action row, before Close.</param>
/// <param name="RecordsFinishedRuns">True when this section itself shows the user's finished task runs (the inbox does, through the sys.task.* kinds); when any section sets it, the panel drops its own Finished block and Clear.</param>
public sealed record SerginAppBarPanelSection(
    TextDefinition Heading,
    string Icon,
    int Order,
    Type Watcher,
    Type Body,
    Type? Actions = null,
    bool RecordsFinishedRuns = false);
