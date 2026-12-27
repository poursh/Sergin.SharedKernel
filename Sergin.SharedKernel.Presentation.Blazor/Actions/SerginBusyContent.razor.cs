using Microsoft.AspNetCore.Components;

namespace Sergin.SharedKernel.Presentation.Blazor.Actions;

/// <summary>
/// The content of a <c>MudButton</c> that can be busy: a spinner covers the content, and the start icon when there is one,
/// without changing the button's size.
/// </summary>
public sealed partial class SerginBusyContent
{
    [Parameter, EditorRequired]
    public bool Busy { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }
}
