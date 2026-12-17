namespace Sergin.SharedKernel.Presentation.Blazor.Aggregates.Configuration;

/// <summary>
/// Components one module adds to another module's generated detail view, by the panel key the target view declares
/// (<c>PanelKey(...)</c> on a root or a child view). Declared in the contributing module's UI assembly with a
/// parameterless constructor; <see cref="AggregateViewRegistry"/> runs <see cref="Configure"/> once at start and refuses a
/// key no view declares.
/// </summary>
public interface IDetailPanelConfiguration
{
    void Configure(DetailPanelBuilder panels);
}
