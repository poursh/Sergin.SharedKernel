using Microsoft.AspNetCore.Components;
using Sergin.SharedKernel.Presentation.Errors;
using Sergin.SharedKernel.Presentation.Blazor.Actions;
using Sergin.SharedKernel.Presentation.Blazor.Navigation;

namespace Sergin.SharedKernel.Presentation.Blazor.Views;

/// <summary>The detail view of one entity inside an aggregate: overview, actions, then the entity's <see cref="Fields"/>.</summary>
public sealed partial class SerginEntityDetailView
{

    /// <summary>The title, a declared text.</summary>
    [Parameter]
    [EditorRequired]
    public TextDefinition TitleText { get; set; } = default!;

    [Parameter]
    public IReadOnlyList<SerginBreadcrumb> Trail { get; set; } = [];

    [Parameter]
    public RenderFragment? HeaderActions { get; set; }

    [Parameter]
    public SerginProblem? Problem { get; set; }

    [Parameter]
    public bool Ready { get; set; } = true;

    [Parameter]
    public RenderFragment? Overview { get; set; }

    [Parameter]
    public RenderFragment? OverviewSummary { get; set; }

    [Parameter]
    public bool OverviewCollapsed { get; set; }

    [Parameter]
    public IReadOnlyList<SerginPageAction> Actions { get; set; } = [];

    [Parameter]
    public int? Count { get; set; }

    [Parameter]
    public bool Collapsed { get; set; }

    /// <summary>Data, not a label: the heading over the fields as the user stored it, usually the record's name, shown as is.</summary>
    [Parameter]
    public string? FieldsTitleData { get; set; }

    /// <summary>The heading over the fields as a declared text; wins over <see cref="FieldsTitleData"/>.</summary>
    [Parameter]
    public TextDefinition? FieldsTitleText { get; set; }

    /// <summary>The record's labelled fields: <c>SerginDetailField</c>s.</summary>
    [Parameter]
    public RenderFragment? Fields { get; set; }

    /// <summary>What follows the fields: the entity's parts, such as the panels other modules add.</summary>
    [Parameter]
    public RenderFragment? Entities { get; set; }
}
