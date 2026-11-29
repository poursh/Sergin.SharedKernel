using Sergin.SharedKernel.Modules;

namespace Sergin.SharedKernel.Presentation.Blazor.Layout;

/// <summary>
/// What the app bar panel gives one of its sections: cascaded, fixed, to the section's watcher, body and actions
/// components. The watcher reports the section's badge state and its part of the button's label through it, or hides the
/// section after a failed read; a body closes the panel through it when the user follows a link. One instance per
/// section, owned by the panel.
/// </summary>
public sealed class SerginAppBarPanelSectionContext
{
    private readonly Func<bool> isOpen;
    private readonly Func<Task> changed;
    private readonly Func<Task> close;

    internal SerginAppBarPanelSectionContext(SerginAppBarPanelSection section, Func<bool> isOpen, Func<Task> changed, Func<Task> close)
    {
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(isOpen);
        ArgumentNullException.ThrowIfNull(changed);
        ArgumentNullException.ThrowIfNull(close);

        Section = section;
        this.isOpen = isOpen;
        this.changed = changed;
        this.close = close;
    }

    /// <summary>The section this context belongs to.</summary>
    public SerginAppBarPanelSection Section { get; }

    /// <summary>Whether the panel's modal is open.</summary>
    public bool IsOpen => isOpen();

    /// <summary>Whether the section reported since it was last hidden (or since the panel started).</summary>
    internal bool HasReported { get; private set; }

    /// <summary>Whether the section's last read failed: its body is not rendered and its report is dropped.</summary>
    internal bool IsHidden { get; private set; }

    /// <summary>Whether the section's last report asks for the dot.</summary>
    internal bool Attention { get; private set; }

    /// <summary>The section's part of the button's label, as it last reported it.</summary>
    internal string? Label { get; private set; }

    /// <summary>The section's badge state and its part of the button's label; shows the section again if it was hidden.</summary>
    public Task ReportAsync(bool attention, string? label)
    {
        IsHidden = false;
        HasReported = true;
        Attention = attention;
        Label = label;

        return changed();
    }

    /// <summary>A failed read: the section's body is not rendered and its report is dropped until it reports again.</summary>
    public Task HideAsync()
    {
        IsHidden = true;
        HasReported = false;
        Attention = false;
        Label = null;

        return changed();
    }

    /// <summary>Closes the panel, as when the user follows a link in the section's body.</summary>
    public Task CloseAsync() => close();
}
