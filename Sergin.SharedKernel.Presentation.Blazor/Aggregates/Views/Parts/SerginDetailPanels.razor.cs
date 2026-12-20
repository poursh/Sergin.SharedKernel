using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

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
    private readonly Dictionary<Type, ErrorBoundary?> boundaries = [];
    private int? generation;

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

        // A boundary keeps showing its error line until told to recover, so a header Reload (a new generation) would leave a
        // panel that failed once failed. Recovering gives it a fresh try; one that still throws shows the line again.
        if (generation is { } previous && previous != Context.Generation)
        {
            foreach (ErrorBoundary? boundary in boundaries.Values)
            {
                boundary?.Recover();
            }
        }

        generation = Context.Generation;
    }
}
