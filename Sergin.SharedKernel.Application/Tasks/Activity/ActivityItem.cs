using Sergin.SharedKernel.Application.Tasks.Commands;
using Sergin.SharedKernel.Domain.Tasks;

namespace Sergin.SharedKernel.Application.Tasks.Activity;

/// <summary>
/// One run a person started (Background, Run now or Run once), as their activity shows it. <see cref="Unfinished"/>
/// counts the items still Pending, Running or Retrying. The target fields, <see cref="FirstErrorCode"/> and
/// <see cref="FirstErrorDescription"/> (the item's stored error, as the runs dialog shows it) are set only for a one-item
/// run: a run over several records names none of them. <see cref="Cancelled"/> is the run's count of cancelled items
/// (zero until it completes). <see cref="Progress"/> is the one item's progress, 0–100, likewise only for a one-item run,
/// and null until its command reports. <see cref="Cancelable"/> is false for a task declaring <c>NotCancelable()</c>.
/// <see cref="ScopeId"/> is the run's scope for a collection task's run, which has no target to name it by; null otherwise.
/// <see cref="Skipped"/> is the run's count of items never sent because their record was busy (zero until it completes).
/// </summary>
public sealed record ActivityItem(
    TaskRunRef Ref,
    string CommandName,
    TaskRunTrigger Trigger,
    TaskRunStatus Status,
    DateTime StartedAtUtc,
    DateTime? CompletedAtUtc,
    int Total,
    int Succeeded,
    int Failed,
    int Unfinished,
    Guid? TargetId,
    string? TargetLabel,
    string? FirstErrorCode,
    string? FirstErrorDescription,
    int Cancelled,
    int? Progress,
    bool Cancelable = true,
    Guid? ScopeId = null,
    int Skipped = 0);
