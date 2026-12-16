using MudBlazor;

namespace Sergin.SharedKernel.Presentation.Blazor.Theming;

/// <summary>
/// The look a host gives the shell: its MudBlazor theme and the app bar and drawer elevations.
/// </summary>
/// <remarks>
/// A host configures it with <c>services.Configure&lt;SerginThemeOptions&gt;(...)</c>. A host that does not keeps
/// MudBlazor's own theme and the shell's previous elevations.
/// </remarks>
public sealed class SerginThemeOptions
{
    /// <summary>
    /// Creates the theme for one circuit.
    /// </summary>
    /// <remarks>
    /// A factory rather than one instance: the Development-only theme manager edits the theme in place, and a shared
    /// instance would carry one circuit's edits into every other.
    /// </remarks>
    public Func<MudTheme> CreateTheme { get; set; } = static () => new MudTheme();

    /// <summary>
    /// Names this version of the theme. A theme a browser stored under another version is discarded on load, so a
    /// changed default reaches users who once saved the old one; their light or dark choice is kept.
    /// </summary>
    public string Version { get; set; } = "default";

    /// <summary>
    /// The app bar elevation.
    /// </summary>
    public int AppBarElevation { get; set; } = 1;

    /// <summary>
    /// The navigation drawer elevation.
    /// </summary>
    public int DrawerElevation { get; set; } = 1;

    /// <summary>
    /// The font family the theme manager shows as selected. It does not change the theme's own typography.
    /// </summary>
    public string FontFamily { get; set; } = "Roboto";

    /// <summary>
    /// The border radius, in pixels, the theme manager shows as selected. It does not change the theme's own layout.
    /// </summary>
    public int DefaultBorderRadius { get; set; } = 4;
}
