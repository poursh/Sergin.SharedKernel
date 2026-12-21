namespace Sergin.SharedKernel.Presentation.Blazor.Aggregates.Model;

/// <summary>
/// A filter a generated list opens with (<c>InitialFilters</c> on the list view), for a page that links to a filtered list.
/// </summary>
/// <param name="FieldId">The list field's id. A field the list does not offer for filtering is ignored.</param>
/// <param name="Value">The value: a <c>Guid</c> for an Identifier field (anything else is ignored), the text for a Text field.</param>
/// <param name="Label">What the chip shows for the value until the field's value changes, so it need not be looked up.</param>
public sealed record InitialListFilter(string FieldId, string Value, string Label);
