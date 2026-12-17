namespace Sergin.SharedKernel.Presentation.Blazor.Aggregates;

/// <summary>
/// What a detail panel is given: the record its page shows, the root above it when the record is a child entity, and the
/// view's generation, which moves when the page reloads or a write keeps it open, so a panel that keeps its own rows
/// reads them again.
/// </summary>
/// <param name="RecordId">The id of the record the page shows.</param>
/// <param name="ParentId">The id of the root the record belongs to; null on a root's own page.</param>
/// <param name="Generation">The view's generation.</param>
public sealed record SerginDetailPanelContext(Guid RecordId, Guid? ParentId, int Generation);
