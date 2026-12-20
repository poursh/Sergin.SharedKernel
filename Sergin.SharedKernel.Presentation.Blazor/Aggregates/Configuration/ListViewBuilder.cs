using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;

namespace Sergin.SharedKernel.Presentation.Blazor.Aggregates.Configuration;

/// <summary>Overrides for the list item's fields, plus filter pickers the list cannot generate.</summary>
public sealed class ListViewBuilder<TItem> : FieldSetBuilder<TItem>, IListFilterDeclarations
{
    internal ListViewBuilder()
    {
    }

    /// <summary>The filter pickers the configuration supplied, by list field id.</summary>
    internal Dictionary<string, Type> FilterComponents { get; } = new(StringComparer.Ordinal);

    IReadOnlyDictionary<string, Type> IListFilterDeclarations.FilterComponents => FilterComponents;

    /// <summary>The quick-search placeholder the configuration gave, or null for the shell's.</summary>
    internal TextDefinition? DeclaredSearchPlaceholder { get; private set; }

    TextDefinition? IListFilterDeclarations.SearchPlaceholder => DeclaredSearchPlaceholder;

    /// <summary>What the list says with no rows, or null for the shell's.</summary>
    internal TextDefinition? DeclaredEmpty { get; private set; }

    TextDefinition? IListFilterDeclarations.EmptyText => DeclaredEmpty;

    /// <summary>The list item's display field, as <see cref="FieldSetBuilder{T}.Title"/>, returning this builder so list calls chain.</summary>
    public new ListViewBuilder<TItem> Title(Expression<Func<TItem, object?>> property)
    {
        base.Title(property);
        return this;
    }

    /// <summary>What the list says when it has no rows.</summary>
    public ListViewBuilder<TItem> Empty(TextDefinition text)
    {
        ArgumentNullException.ThrowIfNull(text);
        DeclaredEmpty = text;
        return this;
    }

    /// <summary>The quick search's placeholder, naming what it searches, replacing the shell's <c>Quick search…</c>.</summary>
    public ListViewBuilder<TItem> SearchPlaceholder(TextDefinition placeholder)
    {
        ArgumentNullException.ThrowIfNull(placeholder);
        DeclaredSearchPlaceholder = placeholder;
        return this;
    }

    /// <summary>
    /// Replaces the generated picker of the <c>Identifier</c> filter <paramref name="listFieldId"/> with
    /// <paramref name="component"/>, which takes <c>[Parameter] Guid? Value</c> and <c>EventCallback&lt;Guid?&gt; ValueChanged</c>.
    /// Also offers a <c>Text</c> field that declares the <c>equals</c> filter mode: the component then takes
    /// <c>[Parameter] string? Value</c> and <c>EventCallback&lt;string?&gt; ValueChanged</c>, and the applied value is sent as
    /// text with <c>equals</c>. A <c>Text</c> field has no generated picker, so it is filtered only when a component is declared.
    /// </summary>
    public ListViewBuilder<TItem> Filter(string listFieldId, Type component)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(listFieldId);
        ArgumentNullException.ThrowIfNull(component);

        if (!typeof(IComponent).IsAssignableFrom(component))
        {
            throw new InvalidOperationException(
                $"Filter(\"{listFieldId}\", {component.FullName}) on {typeof(TItem).FullName}: {component.Name} is not a component.");
        }

        FilterComponents[listFieldId] = component;
        return this;
    }
}

/// <summary>What a list builder of any item type collected, read by the registry.</summary>
internal interface IListFilterDeclarations
{
    IReadOnlyDictionary<string, Type> FilterComponents { get; }

    TextDefinition? SearchPlaceholder { get; }

    TextDefinition? EmptyText { get; }
}
