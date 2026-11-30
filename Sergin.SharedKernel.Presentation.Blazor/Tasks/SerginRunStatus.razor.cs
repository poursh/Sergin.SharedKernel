using Microsoft.AspNetCore.Components;
using Sergin.SharedKernel.Application.Tasks;
using Sergin.SharedKernel.Presentation.Blazor.Tasks.Runs;
using Sergin.SharedKernel.Presentation.Localizations;

namespace Sergin.SharedKernel.Presentation.Blazor.Tasks;

/// <summary>A run's status cell: the Task runs page, a schedules section's recent runs and a schedule's runs dialog.</summary>
public sealed partial class SerginRunStatus
{
    [Inject]
    private IStringLocalizer Localizer { get; set; } = default!;

    [Inject]
    private ICultureFormatter Formatter { get; set; } = default!;

    /// <summary>The shown status, by the one rule.</summary>
    [Parameter]
    public RunOutcome Outcome { get; set; }

    /// <summary>The run's record count.</summary>
    [Parameter]
    public int Total { get; set; }

    [Parameter]
    public int Succeeded { get; set; }

    [Parameter]
    public int Failed { get; set; }

    [Parameter]
    public int Cancelled { get; set; }

    /// <summary>Records skipped because they were busy with the task.</summary>
    [Parameter]
    public int Skipped { get; set; }

    /// <summary>Records still waiting or running.</summary>
    [Parameter]
    public int Unfinished { get; set; }

    /// <summary>A one-item run's last reported percent; null when it has not reported.</summary>
    [Parameter]
    public int? Progress { get; set; }

    private string OutcomeText => Localizer.Text(TaskTexts.RunList.Outcomes.For(Outcome));

    private string SummaryText => TaskRunRows.Summary(Localizer, Formatter, Succeeded, Total, Failed, Cancelled, Skipped);
}
