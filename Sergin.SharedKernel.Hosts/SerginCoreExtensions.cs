using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Sergin.SharedKernel.Application.Aggregates;
using Sergin.SharedKernel.Application.Commands;
using Sergin.SharedKernel.Application.Commands.Configuration;
using Sergin.SharedKernel.Application.Concurrency;
using Sergin.SharedKernel.Application.Events;
using Sergin.SharedKernel.Application.Events.Integration;
using Sergin.SharedKernel.Application.Localizations;
using Sergin.SharedKernel.Application.Localizations.Validation;
using Sergin.SharedKernel.Application.Notifications;
using Sergin.SharedKernel.Application.Securities.Authorization;
using Sergin.SharedKernel.Application.Securities.Users;
using Sergin.SharedKernel.Application.Tasks;
using Sergin.SharedKernel.Application.Tasks.Activity;
using Sergin.SharedKernel.Application.Times;
using Sergin.SharedKernel.Hosts;
using Sergin.SharedKernel.Hosts.Commands;
using Sergin.SharedKernel.Hosts.Localizations;
using Sergin.SharedKernel.Hosts.Outbox;
using Sergin.SharedKernel.Hosts.Tasks;
using Sergin.SharedKernel.Infrastracture.Data;
using Sergin.SharedKernel.Infrastructure.Data.EFCore;
using Sergin.SharedKernel.Infrastructure.Data.EFCore.Interceptors;
using Sergin.SharedKernel.Infrastructure.Data.EFCore.Notifications;
using Sergin.SharedKernel.Infrastructure.Data.EFCore.Outbox;
using Sergin.SharedKernel.Infrastructure.Data.EFCore.Tasks;
using Sergin.SharedKernel.Infrastructure.Events;
using Sergin.SharedKernel.Infrastructure.Events.Integration;
using Sergin.SharedKernel.Infrastructure.Localizations;
using Sergin.SharedKernel.Infrastructure.Times;
using Sergin.SharedKernel.Modules;
using Sergin.SharedKernel.Presentation;
using Sergin.SharedKernel.Presentation.Localizations;

namespace Microsoft.Extensions.Hosting;

public static class SerginCoreExtensions
{
    public const string SectionName = "Sergin";

    private const string ReservedSchema = "sys";

    /// <summary>
    /// Registers everything a Sergin host needs regardless of its presentation technology.
    /// The caller must register an <see cref="IUserContextFactory"/> — it is the one service whose
    /// implementation is host-shaped (HttpContext for the Web API, configuration for the Web UI).
    /// </summary>
    public static IConfigurationSection AddSerginCore<TBuilder>(
        this TBuilder builder,
        IReadOnlyCollection<ISerginModule> localModules,
        IReadOnlyCollection<ISerginRemoteModule>? remoteModules = null)
        where TBuilder : IHostApplicationBuilder
    {
        remoteModules ??= [];
        IConfigurationSection serginSection = builder.Configuration.GetRequiredSection(SectionName);

        string[] sysModules =
        [
            .. localModules.Where(m => string.Equals(m.Schema, ReservedSchema, StringComparison.OrdinalIgnoreCase)).Select(m => m.GetType().FullName ?? m.Name)
                .Concat(remoteModules.Where(m => string.Equals(m.Schema, ReservedSchema, StringComparison.OrdinalIgnoreCase)).Select(m => m.GetType().FullName ?? m.Name))
        ];

        if (sysModules.Length > 0)
        {
            throw new InvalidOperationException(
                $"Module schema \"{ReservedSchema}\" is reserved for the platform (its permissions and the shell's "
                + $"pages under /{ReservedSchema}/), and no module may take it: {string.Join(", ", sysModules)}.");
        }

        string[] duplicateSchemas =
        [
            .. localModules.Select(m => m.Schema)
                .Concat(remoteModules.Select(m => m.Schema))
                .GroupBy(schema => schema, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
        ];

        if (duplicateSchemas.Length > 0)
        {
            throw new InvalidOperationException(
                $"Duplicate module schema(s) registered: {string.Join(", ", duplicateSchemas)}. Each schema must "
                + "appear exactly once across localModules and remoteModules combined — a module cannot be both "
                + "Local and Remote in the same host, and two classes for the same schema runs AddServices twice.");
        }

        string[] duplicateNames =
        [
            .. localModules.Select(m => m.Name)
                .Concat(remoteModules.Select(m => m.Name))
                .GroupBy(name => name, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
        ];

        if (duplicateNames.Length > 0)
        {
            throw new InvalidOperationException(
                $"Duplicate module name(s) registered: {string.Join(", ", duplicateNames)}. Each module name must "
                + "appear exactly once across localModules and remoteModules combined; it is the first segment of its text keys.");
        }

        EnsureConfigurationsArePlaced(localModules, remoteModules);

        builder.Services.AddMediatR(options =>
        {
            foreach (ISerginModule module in localModules)
            {
                options.RegisterServicesFromAssembly(module.ApplicationAssembly);
            }

            // A gateway host may run zero modules locally (only Remote ones), leaving localModules empty.
            // AddMediatR throws ArgumentException("No assemblies found to scan") if it receives none, so a
            // remote module's ContractsAssembly (request/response records only, never handlers) is scanned
            // too — inert for handler discovery, but enough to keep AddMediatR from throwing at startup.
            foreach (ISerginRemoteModule remoteModule in remoteModules)
            {
                options.RegisterServicesFromAssembly(remoteModule.ContractsAssembly);
            }

            // A host composing no modules at all (a bare worker) would still leave AddMediatR with nothing
            // to scan; this assembly holds the pipeline behaviors, so scanning it is harmless.
            if (localModules.Count == 0 && remoteModules.Count == 0)
            {
                options.RegisterServicesFromAssembly(typeof(SerginCoreExtensions).Assembly);
            }

            options.AddOpenBehavior(typeof(TaskCommandGuardBehavior<,>));
            options.AddOpenBehavior(typeof(PermissionCheckPipelineBehavior<,>));
            options.AddOpenBehavior(typeof(ExpectedVersionPipelineBehavior<,>));
            options.AddOpenBehavior(typeof(UniqueKeyConflictPipelineBehavior<,>));
            options.AddOpenBehavior(typeof(ValidationPipelineBehavior<,>));
        });

        builder.Services.AddScoped<IEventDispatcher, DefaultEventDispatcher>();
        builder.Services.AddScoped<EventDispatcherInterceptor>();
        builder.Services.AddScoped<ScopeStampInterceptor>();
        builder.Services.AddScoped<RecordScopeInterceptor>();
        builder.Services.AddScoped<AuditStampInterceptor>();
        builder.Services.AddScoped<SoftDeleteInterceptor>();
        builder.Services.AddScoped<ExpectedVersionInterceptor>();
        builder.Services.AddScoped<RowVersionBumpInterceptor>();

        builder.Services.AddOptions<OutboxOptions>()
            .Bind(serginSection.GetSection(OutboxOptions.SectionName))
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<OutboxOptions>, OutboxOptionsValidator>();

        // Bound in every host, like the outbox's: cheap, and a bad key fails start even before a module opts in.
        builder.Services.AddOptions<TaskOptions>()
            .Bind(serginSection.GetSection(TaskOptions.SectionName))
            .WithDefaults()
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<TaskOptions>, TaskOptionsValidator>();

        // The run notifier and the activity read, in every host: with no module opted in nobody publishes and the
        // activity is empty, so the app bar's indicator still gets an answer.
        builder.Services.TryAddSingleton<IRunNotifier, RunNotifier>();
        builder.Services.AddSerginRunActivity();

        // All three no-ops until a module opts in. The rebuild also refuses start for an opted-in host with no engine.
        builder.Services.AddHostedService<TaskTriggerRebuildService>();
        builder.Services.AddHostedService<TaskPurgeService>();
        builder.Services.AddHostedService<TaskRunItemRecoveryService>();
        builder.Services.TryAddSingleton<IDateTimeProvider, DefaultDateTimeProvider>();

        // Bound against the whole Sergin section, not a subsection: TimeZone is a scalar sitting
        // directly under it, mirroring SerginApplicationOptions. This is only the fallback zone — a
        // Blazor viewer's browser-detected zone (IUiTimeZoneStore) wins whenever it's known.
        builder.Services.AddOptions<SerginTimeZoneOptions>()
            .Bind(serginSection)
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<SerginTimeZoneOptions>, SerginTimeZoneOptionsValidator>();
        builder.Services.TryAddSingleton<ILocalTimeConverter, SystemLocalTimeConverter>();
        builder.Services.TryAddScoped<ICultureFormatter, CultureFormatter>();

        foreach (ISerginModule module in localModules)
        {
            builder.Services.AddSingleton<IIntegrationEventSource>(new AssemblyIntegrationEventSource(module.ContractsAssembly));
        }

        // SharedKernel's own: the scope tree's owner publishes it, every module with scoped aggregates consumes it.
        builder.Services.AddSingleton<IIntegrationEventSource>(new TypesIntegrationEventSource(typeof(ScopesMovedIntegrationEvent), typeof(NotificationRaisedIntegrationEvent)));

        foreach (ISerginRemoteModule remoteModule in remoteModules)
        {
            builder.Services.AddSingleton<IIntegrationEventSource>(new AssemblyIntegrationEventSource(remoteModule.ContractsAssembly));
        }

        // Every request's declared policy (ICommandConfiguration<T>), read by the permission and expected-version
        // behaviors. ConfigurationsAssembly, for remote modules too: a gateway must refuse a forbidden remote call
        // before the gRPC hop, and a remote module ships its configurations alongside its contracts. Built from
        // sources rather than here, so a test host can add its own request types; the Use…Async bootstraps
        // resolve it so a bad declaration fails host start, not the first send. ContractsAssembly too: a typed
        // record takes its aggregate root and version rule from its type, configured or not.
        foreach (ISerginModule module in localModules)
        {
            builder.Services.AddSingleton(ModuleConfigurationSource.FromAssemblies(
                module.ConfigurationsAssembly, module.ContractsAssembly, module.Schema, module.Name));
        }

        foreach (ISerginRemoteModule remoteModule in remoteModules)
        {
            builder.Services.AddSingleton(ModuleConfigurationSource.FromAssemblies(
                remoteModule.ConfigurationsAssembly, remoteModule.ContractsAssembly, remoteModule.Schema, remoteModule.Name));
        }

        builder.Services.AddSingleton(provider =>
            CommandConfigurationRegistry.FromSources(provider.GetServices<ModuleConfigurationSource>()));

        // Every task the sources hold, read from the same sources and the registry above;
        // resolved at start so a badly named task fails host start. Empty when no module declares one.
        builder.Services.AddSingleton(provider => TaskCatalog.FromSources(
            provider.GetServices<ModuleConfigurationSource>(), provider.GetRequiredService<CommandConfigurationRegistry>()));

        // What the aggregates registered with .Permissions(...), from the same sources; resolved at start beside
        // the registry above so a duplicate or misplaced permission fails host start.
        builder.Services.AddSingleton(provider =>
            PermissionCatalog.FromSources(provider.GetServices<ModuleConfigurationSource>()));

        // What the aggregates registered with .Notifications(...), from the same sources, plus the platform's own kinds
        // (the task alerts); resolved at start so a bad or duplicate kind fails host start.
        builder.Services.AddSingleton(provider =>
            NotificationCatalog.FromSources(provider.GetServices<ModuleConfigurationSource>())
                .WithPlatformKinds(TaskNotifications.Kinds));

        // Every declared text: SharedKernel's own plus each module's ConfigurationsAssembly, scanned. Resolved at start
        // beside the permission catalogue so a duplicate key or a key outside its module fails host start.
        builder.Services.AddSingleton(TextSource.Common);

        foreach (ISerginModule module in localModules)
        {
            builder.Services.AddSingleton(TextSource.FromAssembly(module.ConfigurationsAssembly, module.Name, TextOrigin.Application));
        }

        foreach (ISerginRemoteModule remoteModule in remoteModules)
        {
            builder.Services.AddSingleton(TextSource.FromAssembly(remoteModule.ConfigurationsAssembly, remoteModule.Name, TextOrigin.Application));
        }

        // Plus the permission labels, derived from the permission catalogue (one text per definition, its label the
        // English default), so the role pages show them translated.
        builder.Services.AddSingleton(provider => TextCatalog.FromSources(
            provider.GetServices<TextSource>().Concat(TextSource.FromPermissions(provider.GetRequiredService<PermissionCatalog>()))));

        // The field-text guard reads every Contracts assembly, local and remote: each configured request's shown
        // properties need a FieldText. The Use…Async bootstraps run it at start, after the catalog and the registry.
        builder.Services.AddSingleton(new FieldTextGuard(
            localModules.Select(module => module.ContractsAssembly).Concat(remoteModules.Select(module => module.ContractsAssembly))));

        // The command-type guards, run at start beside it. The shape guard reads the same assemblies; the mapping guard
        // only the local ones, since a remote module's aggregates are mapped by a DbContext in another process.
        builder.Services.AddSingleton(new CommandTypeGuard(
            localModules.Select(module => module.ContractsAssembly).Concat(remoteModules.Select(module => module.ContractsAssembly))));
        builder.Services.AddSingleton(new LocalContractsAssemblies([.. localModules.Select(module => module.ContractsAssembly).Distinct()]));

        builder.Services.AddSingleton<IIntegrationEventTypeRegistry, IntegrationEventTypeRegistry>();
        builder.Services.AddSingleton<IIntegrationEventSerializer, JsonIntegrationEventSerializer>();

        // The transport seam. Singleton, because the dispatcher is now a transport: the in-process one holds
        // a scope factory and opens the consumer scope itself, and a broker-backed one is a connection, which
        // has to be a singleton anyway. TryAdd, so a host that registers its own IIntegrationEventDispatcher
        // in Program.cs before AddSerginBlazorApp/AddSerginWebApi wins — a composition-time choice like
        // Local/Remote, deliberately without a Sergin:Outbox:Transport key to read at startup. The concrete
        // registration is unconditional: a broker consumer service still needs the in-process dispatcher as
        // its last mile, whatever it registered behind the interface.
        builder.Services.AddSingleton<InProcessIntegrationEventDispatcher>();
        builder.Services.TryAddSingleton<IIntegrationEventDispatcher>(
            provider => provider.GetRequiredService<InProcessIntegrationEventDispatcher>());

        builder.Services.AddScoped<IntegrationEventContextAccessor>();
        builder.Services.AddScoped<OutboxMessageFactory>();
        builder.Services.AddScoped<IOutboxWriter, OutboxWriter>();
        builder.Services.AddScoped<INotificationOutbox, NotificationOutbox>();
        builder.Services.AddSingleton<IOutboxRelayIdentity, OutboxRelayIdentity>();
        builder.Services.AddHostedService<OutboxRelayService>();

        foreach (ISerginModule module in localModules)
        {
            AddClosedGenericImplementations(
                builder.Services, module.ApplicationAssembly, typeof(IIntegrationEventTranslator<>), ServiceLifetime.Transient);

            // FluentValidation validators, one per command/query, found the same way and handed to
            // ValidationPipelineBehavior. Scoped is FluentValidation's own default and lets a validator take
            // a scoped dependency (a query repository for a uniqueness rule) without a lifetime mismatch.
            // ApplicationAssembly only, on purpose: a remoteModules entry ships no .Application project, so
            // a gateway host never validates a remote request itself — the remote server host runs the
            // real pipeline, validators included, exactly as it would for a local call.
            AddClosedGenericImplementations(
                builder.Services, module.ApplicationAssembly, typeof(IValidator<>), ServiceLifetime.Scoped);
        }

        // Every local module's aggregate feature configurations, for the startup guard that checks them against the
        // EF models (AggregateFeatureGuard). Building it here also runs the registry's own checks — two
        // configurations for one type, a configuration without a parameterless constructor — at composition,
        // in every environment. Each module DbContext builds its own copy for the EF model; see
        // SerginDbContext.AggregateFeatures for why that one cannot come from DI. A factory, because a module context
        // that opts into tasks (registered by its module's AddServices, after this) maps SharedKernel's own
        // TaskSchedule, whose configuration is in no module's assembly; the module part is still built here.
        var moduleAggregateFeatures =
            AggregateFeatureRegistry.FromAssemblies(localModules.Select(module => module.ConfigurationsAssembly));
        builder.Services.AddSingleton(provider => provider.GetServices<TasksRegistration>().Any()
            ? moduleAggregateFeatures.Including(TaskConfigurationTypes.AggregateConfigurations)
            : moduleAggregateFeatures);

        string connectionString = serginSection.GetConnectionString("Database")
            ?? throw new InvalidOperationException("Connection string 'Sergin:ConnectionStrings:Database' is not configured.");

        builder.Services.AddScoped<IDbConnectionFactory>(p => new PostgresDbConnectionFactory(connectionString));

        builder.Services.AddScoped<UserContextAccessor>();
        builder.Services.AddScoped<RunItemContext>();
        builder.Services.AddScoped<IRunItemContext>(provider => provider.GetRequiredService<RunItemContext>());

        // Here rather than with the task services, so a handler may inject it in a host where nothing opts in:
        // outside a run item it does nothing, and only inside one does it reach a store.
        builder.Services.AddScoped<TaskProgress>();
        builder.Services.AddScoped<ITaskProgress>(provider => provider.GetRequiredService<TaskProgress>());

        // Seeded by each front end before a send and read back after it; see ConcurrencyContext.
        builder.Services.AddScoped<ConcurrencyContext>();

        // The scope the caller works in, Root until set; carried into each send the same way. See IAuthorizationScopeContext.
        builder.Services.AddScoped<IAuthorizationScopeContext, AuthorizationScopeContext>();

        // What the request being handled required and may read; filled by PermissionCheckPipelineBehavior, read by the
        // save's record check, the scope query filter and raw-SQL reads.
        builder.Services.AddScoped<RequiredPermissionsContext>();
        builder.Services.AddScoped<ScopeFilter>();
        builder.Services.AddScoped<RequestPermissionGate>();

        // A seeded context wins over building a fresh one. Scopes opened from the root provider — every
        // Blazor dispatcher send — can reach neither an HttpContext nor the circuit's authentication
        // state, so the caller hands its own context down rather than having the factory guess.
        builder.Services.AddScoped(p =>
            p.GetRequiredService<UserContextAccessor>().Current
            ?? p.GetRequiredService<IUserContextFactory>().CreateUserContext());


        // Texts: one localizer over the catalog and the translation cache. The module owning translations (the Settings module)
        // supplies the store; a host without one shows the English defaults.
        builder.Services.TryAddSingleton<ITranslationStore, EmptyTranslationStore>();
        builder.Services.AddSingleton<ITranslationCache, TranslationCache>();

        // The culture every request renders in unless its caller chose another offered language. Bound here rather
        // than per presentation: both the Blazor and the Web API bootstraps select cultures against it.
        builder.Services.AddOptions<SerginLocalizationOptions>()
            .Bind(serginSection.GetSection(SerginLocalizationOptions.SectionName))
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<SerginLocalizationOptions>, SerginLocalizationOptionsValidator>();

        // Nobody previews a draft language unless the module owning translations says otherwise.
        builder.Services.TryAddScoped<IDraftLanguagePreviewPolicy, DenyDraftPreview>();
        builder.Services.AddSingleton<IStringLocalizerFactory, SerginStringLocalizerFactory>();
        builder.Services.AddTransient(typeof(IStringLocalizer<>), typeof(StringLocalizer<>));
        builder.Services.AddSingleton<IStringLocalizer>(sp => sp.GetRequiredService<IStringLocalizerFactory>().Create(typeof(TextCatalog)));

        // FluentValidation's messages and field names through the catalog. Its options are process-wide, so they point
        // at stateless forwarders (once, whichever host starts first) and each validation makes this host's texts
        // current for its own flow; see ValidationTexts.
        ValidationTexts.Install();
        builder.Services.AddSingleton<TextLanguageManager>();
        builder.Services.AddSingleton<FieldDisplayNameResolver>();
        builder.Services.AddSingleton<ValidationTexts>();

        foreach (ISerginModule module in localModules)
        {
            module.AddServices(builder.Services, serginSection);
        }

        foreach (ISerginRemoteModule remoteModule in remoteModules)
        {
            remoteModule.AddRemoteServices(builder.Services, serginSection);
        }

        // Scoped permission checks. After the module loops and TryAdd, so the module owning the scope tree
        // (UserAccess) supplies the checker whatever order it registers in, and a host without one fails closed.
        builder.Services.TryAddScoped<IScopedPermissionChecker, DenyAllScopedPermissionChecker>();
        builder.Services.TryAddScoped<IScopePathResolver, UnknownScopePathResolver>();
        builder.Services.TryAddScoped<IScopeDirectory, RootOnlyScopeDirectory>();
        builder.Services.AddScoped<IScopeAuthorization, ScopeAuthorization>();

        // User names for display (audit stamps). The user-store module (UserAccess) supplies the directory; a host
        // without one shows ids.
        builder.Services.TryAddScoped<IUserDirectory, EmptyUserDirectory>();

        return serginSection;
    }

    /// <summary>
    /// Command and aggregate feature configurations are read from a module's ConfigurationsAssembly only. One
    /// written in its Application or Contracts assembly would be ignored: its request would run with no
    /// permission or version check, or its aggregate would lose its features. An assembly that is also the
    /// module's ConfigurationsAssembly is not scanned, so such a module composes; it is not a supported shape.
    /// </summary>
    private static void EnsureConfigurationsArePlaced(
        IReadOnlyCollection<ISerginModule> localModules, IReadOnlyCollection<ISerginRemoteModule> remoteModules)
    {
        Assembly[] scanned =
        [
            .. localModules.SelectMany(module => new[] { module.ApplicationAssembly, module.ContractsAssembly }
                .Where(assembly => assembly != module.ConfigurationsAssembly)),
            .. remoteModules
                .Where(module => module.ContractsAssembly != module.ConfigurationsAssembly)
                .Select(module => module.ContractsAssembly),
        ];

        string[] misplaced =
        [
            .. scanned.Distinct()
                .SelectMany(assembly => assembly.GetTypes().Where(CommandConfigurationRegistry.IsConfigurationType)
                    .Concat(AggregateFeatureRegistry.ConfigurationTypesIn(assembly)))
                .Select(type => type.FullName!)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        if (misplaced.Length > 0)
        {
            throw new InvalidOperationException(
                $"Configuration(s) found outside a module's ConfigurationsAssembly: {string.Join(", ", misplaced)}. "
                + "Only ConfigurationsAssembly is read, so these would be ignored: a request left unprotected, or an "
                + "aggregate without its features. Move each to the module's .Application.Configurations project.");
        }
    }

    /// <summary>
    /// Registers every non-abstract class in <paramref name="assembly"/> against each closed form of
    /// <paramref name="openInterface"/> it implements, so a module's <c>IIntegrationEventTranslator&lt;TDomainEvent&gt;</c>
    /// and <c>IValidator&lt;TRequest&gt;</c> implementations are discovered the same way its MediatR handlers
    /// are — by scanning <see cref="ISerginModule.ApplicationAssembly"/> — rather than requiring a module
    /// to hand-list them.
    /// </summary>
    private static void AddClosedGenericImplementations(
        IServiceCollection services, Assembly assembly, Type openInterface, ServiceLifetime lifetime)
    {
        IEnumerable<Type> candidateTypes = assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false });

        foreach (Type type in candidateTypes)
        {
            IEnumerable<Type> closedInterfaces = type.GetInterfaces()
                .Where(candidate => IsClosedFormOf(candidate, openInterface));

            foreach (Type closedInterface in closedInterfaces)
            {
                services.Add(new ServiceDescriptor(closedInterface, type, lifetime));
            }
        }
    }

    private static bool IsClosedFormOf(Type type, Type openInterface) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == openInterface;
}
