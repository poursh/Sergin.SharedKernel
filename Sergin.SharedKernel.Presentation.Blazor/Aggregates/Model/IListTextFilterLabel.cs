namespace Sergin.SharedKernel.Presentation.Blazor.Aggregates.Model;

/// <summary>
/// Optional on a configured filter component of a <c>Text</c> field (<c>List(list =&gt; list.Filter(id, component))</c>):
/// names the value it picked, so the applied filter's chip reads <c>Firmware mismatch: Yes</c> rather than the raw text.
/// </summary>
public interface IListTextFilterLabel
{
    /// <summary>What shows for <paramref name="value"/>, data as sent; null when the component does not know it.</summary>
    string? LabelOf(string value);
}
