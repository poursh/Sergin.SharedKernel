namespace Sergin.SharedKernel.Presentation.Blazor.Aggregates.Model;

/// <summary>One panel a module added to another module's detail view.</summary>
/// <param name="Key">The panel key of the view it joins.</param>
/// <param name="Component">The component that draws it.</param>
/// <param name="Order">Where it shows among the key's panels; lower first.</param>
/// <param name="Configuration">The panel configuration that declared it.</param>
public sealed record DetailPanelView(string Key, Type Component, int Order, Type Configuration);
