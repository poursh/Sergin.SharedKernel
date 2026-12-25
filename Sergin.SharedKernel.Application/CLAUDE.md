# Sergin.SharedKernel.Application

Contracts and rules a module's Application layer uses. MediatR-aware, EF-free.
The in-process implementations of events and localization live in `Sergin.SharedKernel.Infrastructure`; they are described here too.

## Commands and queries

- `ICommand`/`ICommandHandler`, `IQuery`/`IQueryHandler`, `IUnitOfWork`, `ListQueryResponse<T>`.
- List queries: `ListQuery`, `ListQuery<T>` and `ListQuery<TRequest, TResponse>` are all **abstract**. A list feature must declare its own record. The generic constructors are `protected` (CA1012, S3442).
- `IListQueryHandler<TQuery, TItem>` binds the feature record.
- `Commands/Queries/ListFields.cs`: `ListFieldSet`, `ListField`, `ListFieldKind` declare what a list may be sorted and filtered by. `ListFilterValues.TryParse` reads a filter value; a range is a two-element array with null for an open end.
- `Validations/ListQueryValidator<TQuery>`: refuses undeclared sorts and filters as `Error.Validation` with code `Sorting` or `Filtering`.

## Command types (`Commands/Types/`)

Every request record implements a type that names its aggregate and its effect. The pipeline derives policy from it.

- **Targets**: `IEntityTarget<TRoot, TId>` (`Id`), `IChildEntityTarget<…>` (`RootId`, `Id`), `IRootTarget` (`RootId`), `ICollectionTarget<TRoot>`, `IUnderParent<TParent, TParentId>` (`ParentId`).
- **Effects**: `CommandEffects.cs` (commands), `QueryEffects.cs` (queries), `TaskEffects.cs` (tasks). `UnusedEffects.cs` holds effects no slice uses yet (criteria, import, clone, restore, purge, reorder, export).
- A command implements exactly one effect interface, or `ISystemCommand`.
- Markers: `ISelectable`, `IReverseOf<TOther>`, `ICreatedResponse` (`Guid Id`).
- `CommandTypes.TargetOf(Type)` returns `CommandTarget(Root, Kind, Child, Parent)`.
- `CommandTypeGuard` (Hosts) checks shapes at start. `CommandTargetMappingGuard` (EFCore) checks roots and children against the EF models.
- `Id`, `RootId` and `ExpectedCount` are not shown. `ParentId` and `NewParentId` are shown (a person picks them).

## Command configuration (`Commands/Configuration/`)

- `ICommandConfiguration<TCommand>`, one `internal sealed` class per request in the module's `.Application.Configurations`.
- Builder: `RequirePermissions(...)`, `WithoutExpectedVersion()`, `Texts(category)`, `NotShown(x => x.Name)`, and for tasks `Task(...)`.
- `CommandSettings`: `RequiredPermissions`, `RequiresExpectedVersion`, `PermissionScope`, `AggregateRoot`, `Task`. `CommandSettings.None` for an unconfigured untyped request.
- An unconfigured typed record still gets its derived settings (root, scope, version rule), with no permissions.
- `ModuleConfigurationSource.FromAssemblies(configurations, contracts, schema)`; tests use `FromTypes`.
- `CommandConfigurationRegistry` refuses, naming the type: two configurations for one request, no parameterless constructor, an abstract or interface request, a `WithoutExpectedVersion()` that waives nothing, a `Configure` that throws.
- Configurations are created with `Activator`, never DI.

## Aggregate features (`Aggregates/`)

- `IAggregateFeatureConfiguration<TRoot>` (roots only), in the module's `.Application.Configurations`.
- Builder: `Audited()` / `Audited(a => a.ExceptChild<T>())`, `SoftDeletable()`, `Scoped()`, `Versioned()`, `Permissions(...)`, `Texts(category)`, `Named(text)`, `Notifications(kind, ...)`.
- Children take the root's features. `ExceptChild` excepts only that type (its children still inherit). Excepting a root throws.
- `AggregateFeatureRegistry`: `For(root)`, `ForChild(root, child)` (never `Versioned` or `Scoped`: only the root carries those columns), `ExceptedChildren(root)`.
- **Built twice on purpose**: once per `DbContext` (a design-time factory has no DI; an empty registry there would scaffold a migration dropping every audit column) and once by `AddSerginCore` for the startup guard.
- `AuditInfo` is the audit read model.

## Pipeline behaviors

In order:

1. `TaskCommandGuardBehavior`: refuses an `ITaskCommand` sent outside a run item, or a different task inside one (`Tasks.MustRunAsTask`).
2. `PermissionCheckPipelineBehavior`: checks the configured permissions (below).
3. `ExpectedVersionPipelineBehavior`: 428 when a required version is missing; turns `ConcurrencyConflictException` into 412.
4. `UniqueKeyConflictPipelineBehavior`: turns `UniqueKeyConflictException` into `UniqueKeyErrors.Taken` (a Conflict). It wraps validation and the handler, so a task run item fails once with it instead of retrying.
5. `ValidationPipelineBehavior`: runs `IValidator<TRequest>` if one exists. Each failure becomes `Error.Validation(PropertyName, ErrorMessage)`.

Refusals go through `ErrorOrResponse.From<TResponse>(Error)`.

## Concurrency (`Concurrency/`)

- `ConcurrencyContext` (scoped): `Expected` in, `Current` out. Each front end opens a scope per call, so a value never crosses requests.
- `VersionedQueryHandler<TQuery, TResponse>`: a GetOne handler overrides `HandleVersioned` and returns `Versioned<T>`. The base publishes `Current`, so no handler can forget.
- `VersionErrors`: `Required` (428), `Stale` (412), `NotPublished` (Unexpected: a versioned send of a request that published no version). `IsStale(Error)`.
- `ConcurrencyConflictException` keeps this layer free of EF types. `SerginDbContext` throws it.
- `UniqueKeyConflictException`: a save hit a unique index (Postgres 23505). `SerginDbContext` throws it with `ConstraintName`. Its message never names the index.
- `UniqueKeyErrors.Taken`: `Error.Conflict("General.UniqueKeyTaken")`, shown as "Saved meanwhile" (`ErrorTexts.UniqueKeyTaken`). `IsTaken(Error)`.
- Code that expects one particular duplicate (the task store's overlap guards) catches `UniqueKeyConflictException` and filters on `ConstraintName`. Everything else lets the behavior answer the Conflict.

## Validation (`Validations/`)

- `MustExistIn(repository, aggregateName)`, `MustExistIn(lookup, aggregateName)` (for a target with no repository), `MustBeUniqueIn(uniqueKeyRepository)`.
- There is no overload without a declared name: a type name would be English inside a translated sentence.
- Target the wrapper, not `.Value`, so `Error.Code` is the property name. Guard with `.When(...)` behind the shape rule.
- Advisory. The foreign key or unique index is the guarantee. A duplicate that slips past ends as `UniqueKeyErrors.Taken`.

## Authorization (`Securities/Authorization/`)

Every check: "may this caller do X **here**", from stored grants. `IUserContext` has no permissions.

- `IScopedPermissionChecker`: `HasPermissionAsync(userId, permission, scopeId)`, `GetReachAsync`. UserAccess implements it. `AddSerginCore` adds `DenyAllScopedPermissionChecker` with `TryAdd` after the modules, so a host without one fails closed.
- `IScopeAuthorization` (`ScopeAuthorization`): asks the checker by user id. A system identity (`ISystemUserContext`) passes with no lookup. **Any exception is logged and becomes a denial.**
- `IAuthorizationScopeContext` (scoped): the caller's current scope, Root until `Set`. It travels like `ConcurrencyContext` (Blazor dispatcher, `X-Sergin-Scope` header, `sergin-scope` gRPC metadata; outbox consumers run at Root).
- **Which scope a configured request is checked on** (`CommandSettings.PermissionScope`): a `Scoped()` root is `Current`; any other root is `Any` (held on some scope); an untyped request is `Current`. A configuration cannot choose.
- After a pass, `RequestPermissionGate` publishes the permissions to `RequiredPermissionsContext` and fills `ScopeFilter`. Both are restored on dispose, so a nested send leaves the outer values.
- `ScopeFilter` **fails closed**: before the pipeline fills it, a system identity sees everything and anyone else nothing.
- `ScopeReach`: one entry per grant (`ScopeId`, `Path`, `IncludeSubtree`), or `Everything`, or `Nothing`. `Intersect` combines permissions.
- `IScopePathResolver`, `IScopeDirectory` (`GetReachableAsync` for the picker, `GetGrantReachAsync` per grant for the banner rule): UserAccess implements both; root-only fallbacks otherwise.
- `ScopesMovedIntegrationEvent` (`sk.scopes.moved.v1`): scope ids only. Every module context's `ScopePathRewriteHandler` rewrites its scoped tables. No inbox needed: it writes the current path.
- `PermissionCatalog`: every registered `PermissionDefinition` plus `AllPlatform`. `Grouped()` for the role pages; a stored grant no definition covers shows under "Unknown". Host start refuses: one name from two roots or with two labels, a wrong schema, `sys` from outside SharedKernel, an unregistered required or nav permission.

## Users (`Securities/Users/`)

- `IExternalIdentityResolver`: turns a provider identity into a Sergin user id.
- `ClaimsPrincipalUserContext`: reads `sergin:user_id` and profile claims. No permissions, no database work.
- `ISystemUserContext`: marker for a system identity. `IDelegatedUserContext`: marker for a task's acting user (never a system identity).
- `UserContextAccessor` (scoped): the Blazor dispatcher and the outbox seed it; `IUserContext` resolution prefers it.
- `IUserDirectory`: names user ids for display. `EmptyUserDirectory` fallback.
- `IDevUserSeeder`: called once at start in DevUser mode.

## Domain events and integration events (`Events/`)

- `IDomainEventHandler<TEvent>`: what a module implements. It wraps `INotificationHandler<DomainEventNotification<TEvent>>` through a default interface method, so `.Domain` needs no MediatR.
- `DefaultEventDispatcher` (Infrastructure) publishes through `IPublisher`: zero or many handlers, sequential, first exception aborts. **It used to call `ISender.Send`, which threw for every event. Do not reintroduce that.**
- Integration events (`Events/Integration/`): `IIntegrationEvent`, `[IntegrationEventName]` (required, unique), `IIntegrationEventTranslator<TDomainEvent>`, `IIntegrationEventHandler<TEvent>`, `InboxIntegrationEventHandler<TEvent, TUnitOfWork>`, `IInbox<TUnitOfWork>`, `IntegrationEventContextAccessor` (correlation and causation), `IOutboxRelayIdentity`.
- `IntegrationEventEnvelope` (`MessageId`, `Type`, `Content`, `OccurredOnUtc`, `CorrelationId`, `CausationId`): the outbox row as a transport sees it.
- `IIntegrationEventDispatcher`: **the transport seam**. The default, `InProcessIntegrationEventDispatcher` (Infrastructure), opens a consumer scope, seeds the relay identity and correlation, deserializes and publishes. It is also registered by its concrete type: a broker consumer calls it as the last mile.
- `IntegrationEventTypeRegistry` (Infrastructure) throws on a missing or duplicate name; the relay resolves it at start, so that is a start failure.
- `AssemblyIntegrationEventSource` skips nested types on purpose. `TypesIntegrationEventSource` for an explicit list.

## Localization (`Localizations/`)

Every text is declared in code with its English default. The database holds translations only.

- **Declare**: `TextCategory.Create("DeviceManagement", "Devices")` (keys kebab case: `device-management.devices`), `.Child(...)`, `.Text(name, default)` gives a `TextDefinition`, `.Field(property, label, hint?, placeholder?)` gives a `FieldText`, `.Values<TEnum>(...)` gives `EnumTexts<TEnum>`.
- Key segments match `[a-z][a-z0-9]*(-[a-z0-9]+)*`. Placeholders are named (`{DeviceId}`).
- SharedKernel's own texts are under `common`: `CommonTexts` (verbs `common.actions.*`), `CommonValidationTexts`, `ErrorTexts` (`common.errors.<code>.title|detail`). Blazor adds `ShellTexts` and `MudBlazorTexts`.
- **Collect**: `TextSource.FromAssembly(assembly, moduleName, origin)` scans public static members of public static classes. Every source states a `TextOrigin` (`Application` or `Ui`). The origin is a tag, never a key segment.
- `TextCatalog.FromSources` refuses at start: a duplicate key, one key with two defaults, a malformed key, a key outside its module.
- **Lookup**: one `IStringLocalizerFactory` (`SerginStringLocalizerFactory`) over `ITranslationCache` and `ITranslationStore` (default `EmptyTranslationStore`; Settings replaces it). `localizer.Text(def)`, `localizer.Text(def, new { Name = value })`.
- Lookup order: the culture's translation (skipped when its placeholders no longer match), the parent culture's (only if published), the default, then the key itself (logged once).
- **Validation messages**: `TextLanguageManager` answers FluentValidation's templates from `common.validation.*`; `FieldDisplayNameResolver` uses the `FieldText` label. No `.WithName`.
- **Errors**: `SerginProblemFactory` renders the `ErrorText` key when present, a validation error's `Description` otherwise, else the code's `ErrorTexts` pair.

## Tasks (`Tasks/`)

A task is a command that never runs inline. It starts, runs in the background as a tracked run, and acts as a delegated user. Vocabulary: **task** = the command, **schedule** = when it runs, **run** = one execution, **run item** = one record of a run.

- **Types** (`TaskEffects.cs`): `ITaskCommand<TRoot, TId>` (one record; with `ISelectable`, several records, one item each) or `ITaskCommand<TRoot>` (the collection in the run's scope, one item, no record). Both answer `ErrorOr<Success>`. Never implement the bare `ITaskCommand`.
- Every property beyond the target id is an argument. Arguments are stored once per run as jsonb.
- **A task never takes an expected version.** It runs later than the page read the record.
- `CommandTypeGuard` refuses: a task with another effect, the bare marker, `ISelectable` on a collection task, a task on a child entity.
- **Traits**: `builder.Task(task => …)`, all optional:

  | Trait | Default | Limits |
  |---|---|---|
  | `InactivityTimeout` | 5 min | (0, 1 h] |
  | `MaxDuration` | none | ≥ inactivity timeout, ≤ 24 h |
  | `NotCancelable()` | cancelable | |
  | `Schedulable()` | start now only | |
  | `OnePerRecord()` | off | record tasks only |
  | `Name("<old>")` | derived | only to keep an old name |

- **Names**: `<schema>.<root kebab>.<command minus Command, kebab>`, never pluralized. `TaskCatalog` refuses a malformed name, a name outside the schema, a duplicate. The host's `tests/.../Tasks/task-names.txt` pins them.
- **Start**: `StartTaskCommand(Template, Targets)`; a page calls `Dispatcher.StartTaskAsync`. Needs only the task's own permissions. `TaskArgumentCheck` runs the permissions and the task's validator per target **before anything is written**. The same check runs for schedule create, update and Run once.
- **Delegation**: each item runs as `DelegatedUserContext` (never a system identity) in the run's scope, through the full pipeline. Grants are checked live for every item. A cron run acts for whoever last saved the schedule; Run now, Run once and a start act for the clicker.
- **Overlap** (partial unique indexes are the guarantee): one Running run per schedule (a losing cron fire is recorded Skipped); one Running run per collection task and scope (`Tasks.AlreadyRunning`); with `OnePerRecord()`, one unfinished item per task and record (busy records skipped; all busy refuses with `Tasks.AlreadyRunningOnRecord`).
- **Retry**: an `ErrorOr` error is final, except `Unexpected`. An exception or Unexpected retries up to `MaxAttempts`, then `Tasks.Exhausted`. Nothing is thrown to the engine.
- **Progress and timeouts**: a handler injects `ITaskProgress` (a no-op outside a run item). `ReportAsync(percent)` writes at most every 2 s; `KeepAliveAsync()` writes nothing. **Every call resets the inactivity timeout.** Silence fails as `Tasks.TimedOut`, the cap as `Tasks.MaxDurationExceeded`; both final. A command that finished just as a timeout fired is still recorded timed out, so **a task that writes must be idempotent**. A host shutdown is not a timeout.
- **Cancel**: `CancelTaskRunCommand(Schema, RunId)`. Allowed for the run's acting user or a `Manage` holder on its scope. `NotCancelable()` refuses everyone. Waiting items cancel at once; a running item is reached by its heartbeat (≤ 1 s by default).
- **Outcome**: `RunOutcomes.Of` is the only place a run's status is derived (`Running`, `Succeeded`, `PartlyFailed`, `Failed`, `Cancelled`, `Skipped`). The SQL mirrors it in `TaskQueries.OutcomeSql`.
- **Activity**: `GetMyActivityQuery(FinishedSinceUtc)` answers the caller's runs (not cron runs, not skipped). `IRunNotifier` (in process) tells subscribers; each handler runs in the subscriber's `ExecutionContext` (otherwise pages re-rendered in the default culture).
- **Platform permission**: `TaskPermissions.Manage`, `permission.sys.tasks.manage`: the schedule UI and cancelling others' runs.
- **Options** `Sergin:Tasks`: `MaxAttempts` 3, `RetryIntervalsSeconds` `[30, 120]` (a configured list replaces the default), `Retention` 30 d, `PurgeInterval` 1 h, `StaleAfter` 15 min, `RecoveryInterval` 1 min, `HeartbeatInterval` 1 s, `MaxTargets` 1000, `MaxConcurrentItems` 64 (run items one host executes at once, of every module together, in either engine; an item that waits keeps its place).
- Storage, migrations and hosted services: `Sergin.SharedKernel.Infrastructure.Data.EFCore/CLAUDE.md`. Engine: the TickerQ project. UI: the Blazor project.

## Notifications (`Notifications/`)

SharedKernel owns the contract and the raising side. The Notifications module stores and shows them.

- **Kinds** are declared like permissions: `NotificationKind.Create(name, title, body, importance)`, name `<schema>.<resource>.<verb>` (≥ 3 segments). Registered with `builder.Notifications(...)`.
- `NotificationKind.CreateAuthored`: title and body typed by a person (the admin message). The outbox refuses to raise one.
- `NotificationCatalog` refuses at start: a duplicate name, a kind outside its schema, a module using `sys`.
- **Event**: `NotificationRaisedIntegrationEvent` (`sk.notifications.raised.v1`). Names and values only, never rendered text.
  - `NotificationRecipient`: `ForUser(userId)` or `ForAudience(scopeId, permission?)`, exactly one.
  - `NotificationArgument.Data(name, value)` (shown as stored) or `NotificationArguments.Text(name, definition)` (translated).
- **Raise**: an aggregate translator, or `INotificationOutbox.Raise(...)` (EFCore) for code with no aggregate. Both are checked when the row is written: unknown kind, authored kind, a `{Placeholder}` no argument fills. The save then throws.
- **Task alerts** (`TaskNotifications`), raised in the run's completing save:

  | Outcome | Cron run | Any other trigger |
  |---|---|---|
  | Succeeded | none | `sys.task.succeeded` |
  | PartlyFailed | `sys.task.partly-failed` | same |
  | Failed | `sys.task.failed` | same |
  | Cancelled | none | `sys.task.cancelled` |

  A run with skipped records raises the matching `*-skipped` kind. A one-record run names its record as the subject; others link to `/sys/tasks/runs?module=<schema>&run=<id>`.
