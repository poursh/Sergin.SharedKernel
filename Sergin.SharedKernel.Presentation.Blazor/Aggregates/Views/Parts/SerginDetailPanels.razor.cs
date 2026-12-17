using Microsoft.AspNetCore.Components;

namespace Sergin.SharedKernel.Presentation.Blazor.Aggregates.Views.Parts;

/// <summary>
/// The detail panels declared under a view's panel key (<see cref="AggregateViewRegistry.PanelsFor"/>), each given the
/// page's <see cref="SerginDetailPanelContext"/> as its <c>Context</c> parameter. Renders nothing for a view with no key
/// or a key no configuration added to.
/// </summary>
public sealed partial class SerginDetailPanels
{
    private IReadOnlyList<Type> components = [];
    private Dictionary<string, object?> parameters = [];

    /// <summary>The view's panel key; null for a view that declares none.</summary>
    [Parameter]
    public string? Key { get; set; }

    [Parameter]
    [EditorRequired]
    public SerginDetailPanelContext Context { get; set; } = default!;

    [Inject]
    private AggregateViewRegistry Views { get; set; } = default!;

    [Inject]
    private IStringLocalizer Localizer { get; set; } = default!;

    protected override void OnParametersSet()
    {
        components = [.. Views.PanelsFor(Key).Select(panel => panel.Component)];
        parameters = new Dictionary<string, object?>(StringComparer.Ordinal) { [nameof(Context)] = Context };
    }
}
