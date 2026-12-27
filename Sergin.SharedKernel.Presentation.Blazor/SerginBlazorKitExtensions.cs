using MudBlazor;
using MudBlazor.Services;
using Sergin.SharedKernel.Application.Tasks;
using Sergin.SharedKernel.Presentation.Blazor.Dispatching;
using Sergin.SharedKernel.Presentation.Blazor.Errors;
using Sergin.SharedKernel.Presentation.Blazor.Localizations;
using Sergin.SharedKernel.Presentation.Blazor.Tasks;
using Sergin.SharedKernel.Presentation.Blazor.Theming;
using Sergin.SharedKernel.Presentation.Blazor.Trees;
using Sergin.SharedKernel.Presentation.Blazor.Validation;
using Sergin.SharedKernel.Presentation.Blazor.Scopes;
using Sergin.SharedKernel.Presentation.Blazor.TimeZones;

namespace Microsoft.Extensions.DependencyInjection;

public static class SerginBlazorKitExtensions
{
    public static IServiceCollection AddSerginBlazorKit(this IServiceCollection services)
    {
        // Start, not left: the bottom left corner in a left-to-right language, the bottom right one in a right-to-left language.
        services.AddMudServices(config => config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomStart);

        // After AddMudServices so it replaces MudBlazor's own localizer: its texts come from the catalog.
        services.AddTransient<MudLocalizer, SerginMudLocalizer>();
        services.AddSingleton(MudBlazorTexts.Source);

        // The shell's own words: only the Blazor kit shows them, so they are declared here, not in Application.
        // FromTypes reads only the types it is given, so the nested parts (Layout, Navigation, …) are passed too.
        services.AddSingleton(TextSource.FromTypes("common", TextOrigin.Ui, [typeof(ShellTexts), .. typeof(ShellTexts).GetNestedTypes()]));

        // The task parts' words, in the same key space as the Application-side TaskTexts.
        services.AddSingleton(TextSource.FromTypes("common", TextOrigin.Ui, [typeof(TaskUiTexts), .. typeof(TaskUiTexts).GetNestedTypes()]));

        services.AddSingleton<TaskScheduleNextRuns>();

        // Per scope: it reads the request's culture. Names a task by its view label in a refusal the starter raises.
        services.AddScoped<ITaskLabels, ViewTaskLabels>();

        // Per circuit: a started snackbar's "Show" opens this circuit's activity popover.
        services.AddScoped<ActivityPanelState>();

        services.AddScoped<IUiErrorPresenter, MudUiErrorPresenter>();

        // Scoped, not singleton: it depends on IJSRuntime, which in Blazor Server is per-circuit.
        services.AddScoped<IUiThemeStore, LocalStorageThemeStore>();

        // Scoped for the same reason; the session holds the circuit's scope choice beside it.
        services.AddScoped<IUiScopeStore, LocalStorageScopeStore>();
        services.AddScoped<SerginScopeSession>();

        // Scoped for the same reason. Browser-detected wins; falls back to the app-wide Sergin:TimeZone
        // default (bound below) when JS hasn't run yet or the browser's reported id doesn't resolve.
        services.AddScoped<IUiTimeZoneStore, BrowserTimeZoneStore>();

        // Scoped for the same reason: a tree page's panel width, hidden state and last group.
        services.AddScoped<IUiTreeLayoutStore, LocalStorageTreeLayoutStore>();

        // Scoped, not singleton: it carries the caller's IUserContext into the root-provider scope it
        // opens per send. See ScopedSerginDispatcher's remarks — a singleton here strips authorization.
        services.AddScoped<ISerginDispatcher, ScopedSerginDispatcher>();

        // Scoped for the same reason: it seeds the caller's IUserContext into the scope it opens per call.
        services.AddScoped<ISerginFormValidator, ScopedSerginFormValidator>();

        // Singleton: it only reads the culture of the calling thread and the process-wide translation cache.
        services.AddSingleton<SerginDocumentCulture>();

        return services;
    }
}
