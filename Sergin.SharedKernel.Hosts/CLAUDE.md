# Sergin.SharedKernel.Hosts and the bootstraps

Covers `Sergin.SharedKernel.Hosts`, `.Hosts.WebApi`, `.Hosts.WebUi`, `.Hosts.Worker` and `Sergin.SharedKernel.Modules`.

## Module contracts (`Sergin.SharedKernel.Modules`)

- `ISerginModule`: `Schema`, `ApplicationAssembly`, `ContractsAssembly`, `ConfigurationsAssembly`, `AddServices`, `MigrateAsync`.
- `ISerginWebApiModule`: adds `MapEndpoints`.
- `ISerginWebUiModule`: adds `UiAssembly` (never `ApplicationAssembly`), `NavGroup`, `NavItems`, `NavCaption`, and default-empty `AppBarComponents`, `PageBannerComponents`, `AppBarPanelSections`.
- `ISerginRemoteModule`: `Schema`, `ContractsAssembly`, `ConfigurationsAssembly`, `AddRemoteServices`. Deliberately not an `ISerginModule`: a gateway has no handlers or database. Put it in a project isolated from the module's Application and Infrastructure (for example its `.Presentation.Grpc.Client`).
- `SerginNavItem(Label, Href, Icon, Order, RequiredPermission)`. `Icon` is a plain string so this project needs no UI library.

## `AddSerginCore`

`AddSerginCore<TBuilder>(localModules, remoteModules = null)` registers everything that does not depend on the presentation:

- MediatR over each local module's `ApplicationAssembly`, with the pipeline behaviors.
- Validators (`IValidator<>`, scoped) and translators (`IIntegrationEventTranslator<>`, transient), found by one hand-rolled scan of `ApplicationAssembly`. No `FluentValidation.DependencyInjectionExtensions`. Remote modules are not scanned: the remote server runs the real pipeline.
- The command and aggregate registries, from every local and remote `ConfigurationsAssembly` (remote too, so a gateway refuses before the gRPC hop).
- Permission, notification and task catalogs; the text catalog and localizer.
- Scoped `IUserContext`: `UserContextAccessor.Current` if seeded, else the host's `IUserContextFactory`.
- `ConcurrencyContext`, `IAuthorizationScopeContext`, `ScopeFilter`.
- Outbox: options, event sources per `ContractsAssembly`, registry, serializer, the transport, the relay identity, `OutboxRelayService`.
- Tasks: options, `ITaskProgress`, activity, hosted services (idle when no module opts in).
- Fallbacks with `TryAdd` **after** the module loop, so a module's own wins: `DenyAllScopedPermissionChecker`, `UnknownScopePathResolver`, `RootOnlyScopeDirectory`, `EmptyUserDirectory`.

Rules:

- **It does not register `IUserContextFactory`.** Each host registers its own first.
- **Two bootstraps in one process is not supported.** Each calls `AddSerginCore`.
- It refuses: two modules with one schema; a module with schema `sys`; any command or aggregate configuration found in a module's Application or Contracts assembly (only `ConfigurationsAssembly` is read, so it would be silently ignored).
- No dispatch registration. Local or remote is which collection a module is in. `ISerginDispatcher` comes from `AddSerginBlazorKit()`.

### Transport seam

`AddSingleton<InProcessIntegrationEventDispatcher>()` always, then `TryAddSingleton<IIntegrationEventDispatcher>` pointing at it. A host that registers its own dispatcher **before** the bootstrap wins. No config key.

### Outbox relay

`OutboxRelayService` (public, so tests can remove it): per relay source, one relay loop and one purge loop.

- A failing pass is logged and retried after `PollInterval`. It never kills the loop.
- `StartAsync` resolves the integration event registry first, so a bad event name fails start.
- The relay identity: id `01920000-0000-7000-8000-00000000000f`, `outbox-relay`, an `ISystemUserContext`. Consumers can send commands that need permissions.

### Task hosted services

Public, so tests can remove them and run a pass by hand. Idle when no module opts in.

- `TaskTriggerRebuildService`: at start, puts the engine's triggers in step with Sergin's schedules. **Refuses start when a module opted in but no `ITaskEngine` is registered.** Skips reconciliation when the engine does not fire triggers.
- `TaskRunItemRecoveryService`: every `RecoveryInterval`, re-enqueues items quiet longer than `StaleAfter`, cancels abandoned items of cancel-requested runs, and completes runs whose last item finished but whose completion was lost. One scope per schema; a failure is logged.
- `TaskPurgeService`: deletes runs completed more than `Retention` ago.

## Startup guards

Run by `UseSerginWebUiAsync` and `UseSerginWebApiAsync`, in every environment:

- `CommandTypeGuard`: command shapes (Contracts assemblies).
- `CommandTargetMappingGuard` (EFCore): typed roots are mapped; children are reachable.
- `AggregateFeatureGuard.EnsureApplied` (EFCore).
- `FieldTextGuard` (`Localizations/`): every shown property of a configured request has a `FieldText` in its category; every `ListFieldSet` field too; a configured request with shown properties needs a category. Paging and criteria records are exempt. Test seam: `FieldTextGuard.Check(types, registry, catalog)`.
- The registries and catalogs are force-resolved, so their own refusals fire.
- `AggregateViewGuard` (Blazor) and the route-prefix guard (WebUi).

## Authentication (`Authentication/`)

- `Sergin:Auth:Mode`: `DevUser` (no login, Development only) or `Keycloak` (OpenID Connect). Validated at start; Keycloak names each missing key.
- `AddSerginAuthOptions` binds and returns the value: bootstraps branch on it at registration.
- `AddSerginKeycloakCookieOidc` (browser) and `AddSerginKeycloakJwtBearer` (API) register `ClaimsPrincipalUserContextFactory`.
- During the OIDC callback, `IExternalIdentityResolver` turns the identity into a Sergin user id, stamped as the one `sergin:user_id` claim.
- `EnsureExternalIdentityResolverRegistered` fails start when a Keycloak host has no resolver.
- `MapSerginLoginAndLogout`: `/authentication/login` (GET) and `/authentication/logout` (**POST**, antiforgery: a GET sign-out is triggerable by any site).
- `CookieOidcRefresher` is the ASP.NET Core sample's refresher **with one change**: it carries `sergin:user_id` across a refresh. The sample replaces the principal and would strip every grant mid-session. Do not simplify it back.

## Hosts.WebUi

`AddSerginBlazorApp(modules, configureHome)`:

1. Binds `Sergin:Auth`. `DevUser` outside Development throws.
2. Adds Razor components (interactive server) and `AddSerginBlazorKit()`.
3. Keycloak: cookie/OIDC, cascading auth state, `SerginUiAuthentication`. DevUser: binds and validates `Sergin:DevUser` (only in this mode), registers `ConfiguredUserContextFactory`.
4. Binds `SerginApplicationOptions` from the whole `Sergin` section.
5. Calls `AddSerginCore`.
6. Registers `SerginUiModuleCatalog` (with shell entries from `ShellEntriesFor`, the Task runs entry when tasks exist) and `SerginHome`.

`UseSerginWebUiAsync<TRoot>(modules)`:

1. Route-prefix guard: every routable component in a module's `UiAssembly` must start with `/{schema}/`; shell routes must be `/` or `/sys/`. Reason: `@page` templates are constants; nothing can prefix them.
2. Startup guards (above). Development: migrate every module. DevUser: call `IDevUserSeeder`.
3. `UseAuthentication`, `UseAuthorization`, `UseAntiforgery`, `MapStaticAssets`, culture endpoints, Razor components with `RequireAuthorization()` on the components endpoint. **Not a global fallback policy**: that would also block static assets, and sign-in could not load its scripts.

## Hosts.WebApi

`AddSerginWebApi`: OpenAPI; Keycloak uses JWT bearer, DevUser uses `InternalUserContextFactory`; then `AddSerginCore`.
`UseSerginWebApiAsync`: migrate (Development), map each module's endpoints under `MapGroup(schema)` with the version and scope filters, OpenAPI, Scalar (Development).
Compiled, not hosted by any project today. Keep it working.

## Hosts.Worker

`AddSerginWorker(modules, name)`: registers an `IUserContextFactory` with one fixed `ISystemUserContext` (id `SystemActor.Id`), then `AddSerginCore`. No UI, no HTTP pipeline, no migration.
