using Microsoft.AspNetCore.Components;

namespace Sergin.SharedKernel.Presentation.Blazor.Aggregates.Configuration;

/// <summary>What a panel configuration declares: the components it adds under each panel key.</summary>
public sealed class DetailPanelBuilder
{
    internal DetailPanelBuilder()
    {
    }

    internal List<DetailPanelDeclaration> Declarations { get; } = [];

    /// <summary>The panels added to the detail view that declares <paramref name="key"/>.</summary>
    public DetailPanelKeyBuilder For(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return new DetailPanelKeyBuilder(this, key);
    }
}

/// <summary>The panels of one key.</summary>
public sealed class DetailPanelKeyBuilder
{
    private readonly DetailPanelBuilder owner;
    private readonly string key;

    internal DetailPanelKeyBuilder(DetailPanelBuilder owner, string key)
    {
        this.owner = owner;
        this.key = key;
    }

    /// <summary>Adds <typeparamref name="TComponent"/>; panels show by <paramref name="order"/>, then by declaration.</summary>
    public DetailPanelKeyBuilder Add<TComponent>(int order = 0)
        where TComponent : IComponent
    {
        owner.Declarations.Add(new DetailPanelDeclaration(key, typeof(TComponent), order));
        return this;
    }
}

internal sealed record DetailPanelDeclaration(string Key, Type Component, int Order);
