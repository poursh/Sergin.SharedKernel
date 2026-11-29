using MudBlazor;

namespace Sergin.SharedKernel.Presentation.Blazor.Tasks;

/// <summary>
/// The circuit's way to open the app bar panel from elsewhere (the "Show" action of a started snackbar), and the panel's
/// activity rows as of its last load, so a page can tell whether one of its records has a run going without a read of its
/// own. Scoped, so per circuit; the panel listens and publishes while it is rendered.
/// </summary>
internal sealed class ActivityPanelState
{
    /// <summary>The user's runs as the panel last read them: empty until its first load, and after a failed one.</summary>
    public IReadOnlyList<ActivityRow> Rows { get; private set; } = [];

    /// <summary>Raised after every load the panel applies, on the circuit's synchronization context.</summary>
    public event Action? RowsChanged;

    public event Func<Task>? OpenRequested;

    /// <summary>Whether a run of <paramref name="commandName"/> on the one record <paramref name="targetId"/> is unfinished.</summary>
    public bool IsRunning(string commandName, Guid targetId) => IsRunning(commandName, targetId, scopeId: null);

    /// <summary>
    /// Whether a run of <paramref name="commandName"/> is unfinished: on the one record <paramref name="targetId"/>, or, with
    /// no record, a collection task's run in the scope <paramref name="scopeId"/>.
    /// </summary>
    public bool IsRunning(string commandName, Guid? targetId, Guid? scopeId) =>
        Rows.Any(row => row.IsRunning
            && string.Equals(row.CommandName, commandName, StringComparison.Ordinal)
            && (targetId is { } target ? row.TargetId == target : row.TargetId is null && scopeId is not null && row.ScopeId == scopeId));

    /// <summary>The panel's hand-over after a load: the rows, then <see cref="RowsChanged"/>.</summary>
    public void SetRows(IReadOnlyList<ActivityRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        Rows = rows;
        RowsChanged?.Invoke();
    }

    public Task OpenAsync() => OpenRequested?.Invoke() ?? Task.CompletedTask;

    /// <summary>The snackbar a background start answers with, its "Show" action opening the app bar panel.</summary>
    public void NotifyStarted(ISnackbar snackbar, IStringLocalizer localizer, string message)
    {
        ArgumentNullException.ThrowIfNull(snackbar);
        ArgumentNullException.ThrowIfNull(localizer);

        snackbar.Add(message, Severity.Info, options =>
        {
            options.Action = localizer.Text(TaskUiTexts.Activity.Show);
            options.OnClick = _ => OpenAsync();
        });
    }
}
