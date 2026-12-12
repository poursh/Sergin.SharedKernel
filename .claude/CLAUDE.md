# Sergin.SharedKernel

The building blocks every Sergin module and host uses: domain base types, CQRS contracts, pipeline behaviors, EF Core plumbing, the outbox, tasks, localization, the Blazor shell and generated views, and host bootstrap.

This file is the map. The main project folders have their own CLAUDE.md with the details; each loads when you work in that folder.

## Embed-only

- Mounted as a submodule at `src/SharedKernel/` in a host (today Sergin.MeterMinder). The administration modules mount beside it.
- No `Directory.Build.props` and no `Directory.Packages.props` here. The host's files hold every build rule and every package version.
- `dotnet build Sergin.SharedKernel.slnx` from here fails with NU1010. The `.slnx` is only for opening the projects in an IDE.
- Build and test from the host root:

  ```bash
  dotnet build Sergin.MeterMinder.slnx
  dotnet test tests/Sergin.MeterMinder.IntegrationTests.All/Sergin.MeterMinder.IntegrationTests.All.csproj   # needs Docker
  ```

- There are no tests in this repo. The host's integration test project covers it.
- A new package: reference it with no `Version` here, and add its `<PackageVersion>` to the host's `Directory.Packages.props` (a second PR, alphabetical).

## Rules

- **This is a stable API.** Public types (`ISerginModule`, `AggregateRoot`, `ICommand`, `IQuery`, `IEndpoint`, the view builders) are used by every module. A breaking change needs a submodule bump and a retest in every consumer.
- Every warning is an error (the host's `Directory.Build.props`). Write code that passes analysis the first time.
- `.razor` holds markup only. C# goes in `.razor.cs`.
- Two project names are misspelled on purpose: `Sergin.SharedKernel.Infrastracture.Data` and `Sergin.SharedKernel.Infrastracture.WebApi`. Do not rename them without fixing every `ProjectReference`.
- `sys` is the platform's reserved schema: permissions, notification kinds, task names and shell routes (`/sys/...`). No module may use it.
- How hosts and modules use this library is in the host repo's `.claude/CLAUDE.md` and `docs/architecture/`. Do not repeat that here.

## Projects

| Project | Holds | Details |
|---|---|---|
| `Sergin.SharedKernel.Domain` | `AggregateRoot`, `Entity`, `IRepository`, `IUniqueKeyRepository`, `RowVersion`, `Permission`, `PermissionDefinition`, `AuthorizationScope`, `ErrorText`, notification data types | below |
| `Sergin.SharedKernel.Application` | Command and query contracts, command types, configurations, aggregate features, pipeline behaviors, validation rules, concurrency, authorization, integration-event contracts, localization, tasks, notifications | `Sergin.SharedKernel.Application/CLAUDE.md` |
| `Sergin.SharedKernel.Infrastructure` | Integration event registry and in-process transport, domain-event dispatcher, localizer and translation cache, date time | `Sergin.SharedKernel.Application/CLAUDE.md` (events, localization) |
| `Sergin.SharedKernel.Infrastracture.Data` | `IDbConnectionFactory` only | |
| `Sergin.SharedKernel.Infrastructure.Data.EFCore` | `SerginDbContext`, `EfRepository`, interceptors, aggregate-feature convention, outbox storage, task store, list SQL, `INotificationOutbox` | `Sergin.SharedKernel.Infrastructure.Data.EFCore/CLAUDE.md` |
| `Sergin.SharedKernel.Infrastructure.Tasks.TickerQ` | The task engine adapter and the in-process stand-in | `Sergin.SharedKernel.Infrastructure.Tasks.TickerQ/CLAUDE.md` |
| `Sergin.SharedKernel.Presentation` | `SerginProblemFactory`, application and time zone options, culture formatter | `Sergin.SharedKernel.Presentation/CLAUDE.md` |
| `Sergin.SharedKernel.Presentation.WebApi` | `IEndpoint`, `ToApiResult`, `If-Match`/`ETag` and scope header filters | `Sergin.SharedKernel.Presentation/CLAUDE.md` |
| `Sergin.SharedKernel.Presentation.Grpc` | `IRemoteInvoker`, `RemoteForwardingHandler`, error proto, version and scope interceptors | `Sergin.SharedKernel.Presentation/CLAUDE.md` |
| `Sergin.SharedKernel.Presentation.Blazor` | Dispatcher, form validator, shell, navigation, page parts, views, trees, generated views, task UI, app bar panel | `Sergin.SharedKernel.Presentation.Blazor/CLAUDE.md` |
| `Sergin.SharedKernel.Infrastracture.WebApi` | `InternalUserContextFactory` (DevUser stub for an API host) | |
| `Sergin.SharedKernel.Modules` | `ISerginModule`, `ISerginWebApiModule`, `ISerginWebUiModule`, `ISerginRemoteModule`, nav and panel section records | `Sergin.SharedKernel.Hosts/CLAUDE.md` |
| `Sergin.SharedKernel.Hosts` | `AddServiceDefaults`, `AddSerginCore`, authentication, outbox relay, startup guards | `Sergin.SharedKernel.Hosts/CLAUDE.md` |
| `.Hosts.WebApi`, `.Hosts.WebUi`, `.Hosts.Worker` | The three bootstraps | `Sergin.SharedKernel.Hosts/CLAUDE.md` |
| `Sergin.SharedKernel.IntegrationTests` | `SerginWebApiFactory<TEntryPoint>`, the shared Postgres fixture. No tests of its own. | |

## Domain

`Sergin.SharedKernel.Domain` has no dependencies. It is the leaf of the whole graph.

- `IRepository<TRoot, TId>`: `GetAsync`, `ExistsAsync` (a `SELECT EXISTS`, nothing loaded), `Insert`, `Remove`.
- `IUniqueKeyRepository<TKey>`: declares an alternate key through `IsTakenAsync(key)`. Only the key is a type parameter, so one repository can declare several keys and `MustBeUniqueIn` still infers. Advisory: the same PR adds the unique index.
- `RowVersion`: the Guid v7 concurrency token.
- `Securities/Permission`: the stored-grant value object (`Create` guards the format, `TryCreate` for values from outside). It lives in Domain on purpose so `Role` can hold it. Do not move it back to Application.
- `Securities/PermissionDefinition`: `Create(name, label)`, equality by name, `Schema` from the name. What configurations, `IScopeAuthorization` and nav entries take. `AllPlatform` is in `sys`.
- `Securities/AuthorizationScope`: `RootId` and `RootPath`, the root scope UserAccess seeds.
- `Localizations/ErrorText`: `ErrorText.Of(key, arguments)` puts a text key in `Error.Metadata`.
- `Notifications/`: `NotificationImportance`, `NotificationArgument`, so a module's `.Domain` can hold them.
- `Ardalis.GuardClauses` is imported globally. Only SharedKernel's own primitives call it.
- Every value object implements `IValueObject` (or `IValueObject<TValue>` for one value).

## Where a feature lives

Most platform features span several projects. Start here.

| Feature | Declared in | Enforced in | UI |
|---|---|---|---|
| Command types and policy | Application `Commands/Types`, `Commands/Configuration` | Pipeline behaviors; Hosts guards | |
| Aggregate features (audit, soft delete, scope, version) | Application `Aggregates/` | EFCore convention and interceptors | |
| Permissions and scopes | Domain `Securities/`; Application `Securities/Authorization` | Pipeline, `RecordScopeInterceptor`, EF scope filter | Scope picker, nav |
| Validation | Application `Validations/` | `ValidationPipelineBehavior` | `ISerginFormValidator` |
| Domain events and outbox | Application `Events/` | EFCore interceptor and `Outbox/`; Hosts relay | |
| Localization | Application `Localizations/` | Infrastructure localizer; Hosts `FieldTextGuard` | Shell and MudBlazor texts |
| Tasks | Application `Tasks/` | EFCore `Tasks/`; TickerQ adapter; Hosts services | Blazor `Tasks/`, app bar panel |
| Notifications | Application `Notifications/` | EFCore `INotificationOutbox`, task alerts | Shell slots; the Notifications module |
| Generated views | Blazor `Aggregates/Configuration` | `AggregateViewGuard` at start | Blazor `Aggregates/Views` |

## Designs

All in the host repo, `docs/superpowers/specs/`: outbox (2026-09-13), aggregate configuration and audit (2026-09-23), soft delete (2026-09-28), optimistic concurrency (2026-09-29), command configuration (2026-10-01), scoped RBAC (2026-10-09), scoped aggregates (2026-10-17), UI views (2026-10-28), tree page (2026-11-02), localization (2026-11-05), UI texts in presentation (2026-11-07), entity command types (2026-11-10), generated aggregate views (2026-11-12), task commands (2026-11-20), task runs page (2026-11-23), notification center (2026-11-25), app bar panel (2026-11-29).
