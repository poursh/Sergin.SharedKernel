using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Sergin.SharedKernel.Presentation.Blazor.Actions;

/// <summary>
/// Draws one <see cref="SerginPageAction"/> as a button; when it carries menu items, as a split button whose
/// drop-down lists them. The action arrives already filtered by <see cref="SerginActionVisibility"/>.
/// </summary>
public sealed partial class SerginSplitButton
{
    // An icon, so MudBlazor gives it the size, the colour and the margins of the icon it replaces.
    private const string BusyIcon =
        """
        <g class="sergin-action-busy"><path d="M12 3a9 9 0 1 0 9 9" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round"/><animateTransform attributeName="transform" type="rotate" from="0 12 12" to="360 12 12" dur="1.4s" repeatCount="indefinite"/></g>
        """;

    [Parameter, EditorRequired]
    public SerginPageAction Action { get; set; } = default!;

    [Parameter]
    public Variant Variant { get; set; } = Variant.Outlined;

    [Parameter]
    public Color Color { get; set; } = Color.Primary;

    [Inject]
    private IStringLocalizer Localizer { get; set; } = default!;

    private string? StartIcon => Action is { Busy: true, Icon: not null } ? BusyIcon : Action.Icon;
}
