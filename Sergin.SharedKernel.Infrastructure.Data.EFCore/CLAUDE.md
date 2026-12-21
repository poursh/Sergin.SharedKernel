# Sergin.SharedKernel.Infrastructure.Data.EFCore

EF Core plumbing: the `DbContext` base, the generic repository, the interceptors, the aggregate-feature convention, outbox storage, task storage and list SQL.

## Basics

- `SerginDbContext`: every module context derives from it.
  - `protected virtual AggregateFeatureRegistry AggregateFeatures` (default `Empty`). A module overrides it with `AggregateFeatureRegistry.FromAssemblies([<Module>ApplicationConfigurationsAssemblyReference.Assembly])`.
  - **A subclass that overrides `ConfigureConventions` must call `base`.** Otherwise its aggregate features are silently dropped.
  - `SaveChangesAsync`/`SaveChanges` turn `DbUpdateConcurrencyException` into `ConcurrencyConflictException`, and a `DbUpdateException` over a Postgres unique violation (23505) into `UniqueKeyConflictException` with the index's `ConstraintName`.
- `EfRepository<TRoot, TId>`: `GetAsync` is `FindAsync([id], ct)` (the key alone, never `[id, ct]`); `ExistsAsync` is `AnyAsync(e => e.Id.Equals(id))` (a `SELECT EXISTS`); `Insert`, `Remove`; `protected AnyAsync(predicate)` for `IsTakenAsync`; `protected SetOf<TEntity>()` (a derived class cannot capture its own constructor parameter: CS9107).
- `AddModuleDbContext<TContext, TIContext, TIUnitOfWork>`: registers the context, schema, per-schema history table and the interceptors. It also registers the outbox and task services when the context opts in, and a `ModuleDbContextRegistration` the startup guard reads.
- `PostgresDbConnectionFactory` implements `IDbConnectionFactory`.

## Interceptor order

EF runs interceptors in registration order. The order matters:

1. `ExpectedVersionInterceptor`: sees only the handler's own changes.
2. `EventDispatcherInterceptor`: dispatches domain events and writes outbox rows.
3. `ScopeStampInterceptor`
4. `RecordScopeInterceptor`
5. `AuditStampInterceptor`: sees what event handlers added.
6. `SoftDeleteInterceptor`: after audit, so `modified_*` stays the last edit.
7. `RowVersionBumpInterceptor`: last, so it sees event-handler and cascade changes.

## Domain events

`EventDispatcherInterceptor` overrides `SavingChangesAsync`, before the transaction. It loops: collect pending events, clear them, write outbox rows, dispatch, repeat until none are pending.

- A handler runs on the same context. Its changes ride the same save. Its exception leaves nothing written.
- **It used to run after commit (`SavedChangesAsync`). Do not move it back**: the caller would see a failure for a row already saved, and a crash would lose events.
- Synchronous `SaveChanges` with pending events throws, naming the aggregates.

## Aggregate-feature convention

`AggregateFeatureConvention` (an `IModelFinalizingConvention`) runs once on the complete model.

- From each configured root it walks navigations (not foreign keys) to dependents, stopping at any aggregate root. Each child reached gets `ForChild(root, child)`.
- An owned type in its owner's table gets no columns.
- Refused at model build: an `ExceptChild` type the walk never reaches; one entity reached from two roots with different features.
- Column names come from constants, not from the snake-case convention (properties added this late may miss it).

| Feature | Columns | Extra |
|---|---|---|
| Audited | `created_at_utc`, `created_by` (required), `modified_at_utc`, `modified_by` (nullable) | annotation `Sergin:Audited` |
| SoftDeletable | `deleted_at_utc`, `deleted_by` (nullable) | named filter `Sergin:SoftDelete`; CHECK `ck_<table>_soft_delete` (both set or neither); unique indexes made partial over live rows |
| Scoped (root only) | `scope_id` uuid, `scope_path` ltree | b-tree and GiST indexes; named filter `Sergin:Scope`; `HasPostgresExtension("ltree")` |
| Versioned (root only) | `row_version` uuid, concurrency token | children get `Sergin:VersionRoot` naming the root |

- Check constraints are only in the design-time model, not the runtime `Model`.
- Not soft-deletable when owned: EF refuses a filter on an owned type; the owner's filter hides it.

## What each interceptor does

- **Audit**: `Added` sets `created_*`; `Modified` sets `modified_*` and protects `created_*`. Row-level only: a root is not stamped when only a child changed. Raw SQL writes bypass it.
- **Soft delete**: a `Deleted` entry of a soft-deletable type goes back to `Unchanged` and is stamped. The delete cascades through the aggregate: unloaded children are loaded and stamped. Owned rows stay. Other types keep real deletes.
- **Scope stamp**: a new root gets the current scope and its path (an unknown scope is `ForbiddenException`). Both columns stay out of every UPDATE.
- **Record scope**: checks the published permissions again on each written record's scope (stored: its `scope_id`; new: the stamped one; child: its root's). Nothing published means nothing checked. Sync `SaveChanges` with a scoped record throws.
- **Expected version**: when `Expected` is set, exactly one versioned root may be touched (more throws `InvalidOperationException`). It puts `Expected` into the original value, so the UPDATE's WHERE clause does the check.
- **Row version bump**: every touched versioned root gets a new version. A root unchanged while a child changed gets its `row_version` marked modified: one version covers the whole aggregate. After save it publishes `Current`: the checked root's new version; else, if a version was sent but nothing checked, the sent one; else, on a create, the single root touched.
- `row_version` is a real EF concurrency token: every update is checked against the version loaded in that scope, even without `Expected`.

## Reading raw SQL

Raw SQL bypasses every EF filter.

- Soft delete: add `SoftDeleteColumns.NotDeletedSql` for the table you read.
- Scope: add `ScopeColumns.ReachSql` and call `ScopeColumns.AddParameters(parameters, scopeFilter)`.
- Uniqueness and in-use checks ignore the scope filter: `IgnoreQueryFilters([ScopeColumns.QueryFilterName])`.
- Audit columns: `AuditColumns.SelectSql`. Unscoped aggregates select `ScopeColumns.UnscopedSelectSql`.
- Lists: `Queries/ListQueryColumns` (field id to SQL, search columns, tie-breaker) and `ListQuerySql.Apply` (the ` AND …` for count and page, the `ORDER BY`). Every value is a parameter. LIKE wildcards in a term are escaped.

## Startup guard

`AggregateFeatureGuard.EnsureApplied` runs at start in every environment. It refuses, naming the types:

- a configured type no module context maps;
- a type whose context lacks an annotation the registry expects (wrong module, or no `AggregateFeatures` override);
- a type the EF model scopes but the registry does not know as `Scoped()`.

## Outbox storage (`Outbox/`)

- `OutboxMessage`, `InboxMessage`: full rows from the start (retry and tracing columns), because a later column is a migration in every module.
- `IOutboxDbContext` is the opt-in marker. A module calls `modelBuilder.ApplyOutbox()` after its configurations. There is no default mapping: EF would warn about pending model changes in every context.
- `OutboxWriter`: one row per translator result, in the same save. Correlation from `IntegrationEventContextAccessor`, else `Activity.Current`, else a new id.
- `EfInbox`: records `(message_id, handler)` on the consumer's context, committed with its save.
- `OutboxRelaySource<TContext>`: claims a batch with `FOR UPDATE SKIP LOCKED`, hands each row to `IIntegrationEventDispatcher`, stamps processed or failed with backoff `min(2^attempts, 300)` s. At least once, no order.
- `OutboxOptions` (`Sergin:Outbox`): `PollInterval` 5 s, `BatchSize` 20, `MaxAttempts` 10, `Retention` 7 d, `PurgeInterval` 1 h.
- `ScopePathRewriteHandler<TContext>`: registered per context; rewrites scoped tables (and `task_runs`) on `sk.scopes.moved.v1`.

## Notifications

`INotificationOutbox.Raise(context, kind, recipient, …)` adds an outbox row to the given context and **does not save**. The caller's save carries it.

## Task storage (`Tasks/`)

Opt in per module:

1. The context implements `ITasksDbContext` and calls `modelBuilder.ApplyTasks()`.
2. `AggregateFeatures` includes `TaskConfigurationTypes.AggregateConfigurations` (the schedule's audit, soft delete, version and scope).
3. A migration adds the four tables in the same PR. DeviceManagement's `ReplaceScheduledTasksWithTasks` is the worked example.

Tables:

- `task_schedules`: jsonb `arguments`, plus feature columns.
- `task_schedule_targets`: owned, key `(schedule_id, target_id)`.
- `task_runs`: jsonb `arguments`, ltree `scope_path`, `command_name` (the task name), `target_kind`, `cancel_requested_at_utc`, `cancelled`, `skipped`. Partial unique indexes `ix_task_runs_schedule_id_running` and `ix_task_runs_collection_running`.
- `task_run_items`: nullable `target_id`, `target_label`, `progress`, `exclusive_key`. Partial indexes `ix_task_run_items_unfinished_last_activity` and unique `ix_task_run_items_exclusive_unfinished`.

Mechanics:

- `TaskRunStarter` saves the run and items **before** enqueueing (a job always finds its rows). An engine that refuses fails the unqueued items with `Tasks.EngineUnavailable`.
- `TaskRunItemExecutor` claims an item with a conditional UPDATE (a duplicate delivery does nothing), runs it in a new scope as the delegated user, arms the timeouts, beats a heartbeat (which never resets the inactivity timer), and saves the outcome.
- Enums are stored as PascalCase names.
