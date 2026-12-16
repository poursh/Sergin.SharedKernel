using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MudBlazor.ThemeManager;
using Sergin.SharedKernel.Application.Securities.Users;
using Sergin.SharedKernel.Presentation.Blazor.Localizations;
using Sergin.SharedKernel.Presentation.Blazor.Modules;
using Sergin.SharedKernel.Presentation.Blazor.Theming;
using Sergin.SharedKernel.Presentation.Blazor.Authentication;
using Sergin.SharedKernel.Presentation.Blazor.Scopes;

namespace Sergin.SharedKernel.Presentation.Blazor.Layout;

public sealed partial class SerginMainLayout
{
    private bool drawerOpen = true;
    private bool themeManagerOpen;
    private bool isDarkMode;
    private int scopeVersion;
    private bool scopeReady;

    /// <summary>
    /// Backs both the <c>MudThemeProvider</c> and the theme manager drawer, so the shell renders the
    /// same theme the tool edits. Seeded from the host's <see cref="SerginThemeOptions"/> when the layout
    /// initializes; a stored theme of the same version replaces it after the first render.
    /// </summary>
    private ThemeManagerTheme themeManagerTheme = new();

    [Inject]
    private SerginUiModuleCatalog Catalog { get; set; } = default!;

    [Inject]
    private IOptions<SerginApplicationOptions> ApplicationOptions { get; set; } = default!;

    [Inject]
    private IHostEnvironment HostEnvironment { get; set; } = default!;

    [Inject]
    private SerginDocumentCulture DocumentCulture { get; set; } = default!;

    [Inject]
    private IStringLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IUiThemeStore ThemeStore { get; set; } = default!;

    [Inject]
    private IOptions<SerginThemeOptions> ThemeOptions { get; set; } = default!;

    [Inject]
    private IUserContext UserContext { get; set; } = default!;

    [Inject]
    private SerginUiAuthentication Authentication { get; set; } = default!;

    [Inject]
    private SerginScopeSession ScopeSession { get; set; } = default!;

    /// <summary>
    /// The signed-in user's full name, falling back to the user name when the provider supplied no
    /// given/family name — a Keycloak user created without a profile has only the one.
    /// </summary>
    private string DisplayName
    {
        get
        {
            string full = $"{UserContext.FirstName} {UserContext.LastName}".Trim();
            return full.Length > 0 ? full : UserContext.UserName;
        }
    }

    /// <summary>
    /// Resolves to <see cref="SerginApplicationOptions.ApplicationName"/>'s default when a host never bound
    /// the section, so the shell renders a sensible title rather than an empty app bar.
    /// </summary>
    private string ApplicationName => ApplicationOptions.Value.ApplicationName;

    /// <summary>
    /// The theme manager is a design-time tool, not an end-user preference panel: it edits the theme
    /// for the current circuit only and persists nothing. Development-only keeps it out of any host
    /// that eventually serves real users.
    /// </summary>
    private bool ShowThemeManager => HostEnvironment.IsDevelopment();

    private string DarkModeLabel => Localizer.Text(isDarkMode ? ShellTexts.Layout.SwitchToLightMode : ShellTexts.Layout.SwitchToDarkMode);

    /// <summary>
    /// Settles the scope the circuit works in before the page renders: the home scope when the current one is not
    /// one the user can work in. Prerendering awaits it too, so the first paint is already on that scope.
    /// </summary>
    protected override async Task OnInitializedAsync()
    {
        themeManagerTheme = CreateDefaultTheme();

        await ScopeSession.InitializeAsync();

        scopeReady = true;
    }

    /// <summary>
    /// Applies the stored scope and appearance, if any.
    /// </summary>
    /// <remarks>
    /// This runs on the first rendered frame rather than in <c>OnInitializedAsync</c> because the store
    /// reads <c>localStorage</c> over JS interop, which does not exist yet while the component is
    /// prerendering. The visible consequence is that a reload paints the default theme for one frame
    /// before the stored one replaces it.
    /// </remarks>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        // The stored scope needs interop too, so it is restored here, after the page first rendered on the home scope.
        if (await ScopeSession.RestoreAsync())
        {
            OnScopeChanged();
            StateHasChanged();
        }

        StoredUiTheme? stored = await ThemeStore.LoadAsync();

        if (stored is null)
        {
            return;
        }

        // A theme saved under another version is an old default: the host's current one wins, the mode stays.
        if (stored.Version == ThemeOptions.Value.Version)
        {
            themeManagerTheme = stored.Theme;
        }

        isDarkMode = stored.IsDarkMode;

        StateHasChanged();
    }

    private void ToggleDrawer() => drawerOpen = !drawerOpen;

    /// <summary>
    /// Flips the palette the <c>MudThemeProvider</c> renders. Unlike the theme manager this is a normal
    /// user-facing control, so it is deliberately not gated on <see cref="ShowThemeManager"/> — but it is
    /// what makes the manager's dark palette reachable, since the manager itself exposes no mode switch.
    /// </summary>
    private async Task SetDarkModeAsync(bool dark)
    {
        isDarkMode = dark;

        await PersistAsync();
    }

    private void OnScopeChanged() => scopeVersion++;

    private void OpenThemeManager() => themeManagerOpen = true;

    private async Task OnThemeChanged(ThemeManagerTheme theme)
    {
        themeManagerTheme = theme;

        await PersistAsync();
    }

    private ValueTask PersistAsync() => ThemeStore.SaveAsync(new StoredUiTheme(themeManagerTheme, isDarkMode, ThemeOptions.Value.Version));

    private ThemeManagerTheme CreateDefaultTheme()
    {
        SerginThemeOptions options = ThemeOptions.Value;

        return new ThemeManagerTheme
        {
            Theme = options.CreateTheme(),
            AppBarElevation = options.AppBarElevation,
            DrawerElevation = options.DrawerElevation,
            FontFamily = options.FontFamily,
            DefaultBorderRadius = options.DefaultBorderRadius,
        };
    }
}
