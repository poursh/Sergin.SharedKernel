# Sergin.SharedKernel.Infrastructure.Tasks.TickerQ

The task engine. `ITaskEngine` (Application) names no engine type, and its payloads are only a schema and an id, so the engine's store can always be rebuilt from Sergin's rows. Task mechanics: `Sergin.SharedKernel.Application/CLAUDE.md`, "Tasks".

- TickerQ and TickerQ.EntityFrameworkCore **10.5.1**. No TickerQ type outside this project and the tests. `TickerQ.Dashboard` is never referenced.
- `AddSerginTickerQ(serginSection, connectionString)` registers TickerQ (schema `tickerq`) and `TickerQTaskEngine`. A host activates it with `UseSerginTickerQ()`.
- `AddSerginTickerQ` sets TickerQ's `MaxConcurrency` from `Sergin:Tasks:MaxConcurrentItems` (64). TickerQ's own default is the core count, and a job keeps its place while it waits. A cron firing takes a place too, while it creates its run.
- NCrontab is used only here, for `NextOccurrences` (the UI's previews). Cron rules are `CronSchedule`, shared by both engines.

## Licence

TickerQ's Community licence is source-available. **A missing or invalid licence blocks execution.**

- `TickerQLicenseGuard` refuses start unless `Sergin:Tasks:TickerQ:LicensePath` names an existing file.
- Never commit the licence (`*.tqlicense` is gitignored). Supply it by configuration or user secrets.
- Gated tests (`RequiresTickerQLicenseFact`) read `SERGIN_TICKERQ_LICENSE` and skip without it.

## Without a licence: the stand-in

A blank or absent `LicensePath` registers `InProcessTaskEngine` and `InProcessRunItemWorker` instead. No TickerQ service, no guard. (A non-blank path naming no file still refuses start.)

- Run items go through an unbounded channel, each in a new scope, at most `Sergin:Tasks:MaxConcurrentItems` (64) at once, through the same `RunItemDelivery` TickerQ calls.
- Triggers are never held. **Saved cron schedules never fire.** Start, Run now and Run once work.
- `FiresTriggers` is false, so `TaskTriggerRebuildService` skips reconciliation and the UI shows "Scheduled runs are off…".

## TickerQ's tables

**The `tickerq` tables must exist before the host starts.** Its cluster service reads them at start.

- Development: `EnsureSerginTickerQStoreAsync()` (after `UseSerginWebUiAsync`, before `RunAsync`) creates them when the real engine is registered and the schema has no table. It does nothing once any table exists, so a TickerQ upgrade that adds a table is not handled.
- Elsewhere, the environment provides them. Tests create their own (`TickerQTestStore`).

## Switching engines

Switching to the licence takes the path and a restart; no Sergin data change. The first start with TickerQ recreates every trigger.

**Gap**: TickerQ, then the stand-in, then TickerQ again keeps the old cron and zone of a schedule edited while the stand-in ran. The rebuild compares enablement, not cron or zone. Edit the schedule again after the licence returns.
