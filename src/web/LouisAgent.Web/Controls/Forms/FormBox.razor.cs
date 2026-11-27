using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Forms;

/// <summary>
/// A form a person fills in and sends: its fields in a column and its button under them. Enter in a box sends it, as
/// the button does, and the browser sees a real form, so it offers the passwords it saved.
/// </summary>
/// <remarks>
/// Adapter, as the fields are: a plain HTML form with Blazor's <c>@onsubmit</c>, which Microsoft's forms guide
/// supports beside <c>EditForm</c>. Chosen over wrapping <c>EditForm</c>, which would need a model per form and
/// validation that repeats what the API checks, and over buttons with no form, which would lose Enter and the saved
/// passwords. The look is the theme's.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/en-us/aspnet/core/blazor/forms/?view=aspnetcore-10.0">Blazor forms overview</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: every page is configured framework components</seealso>
public partial class FormBox
{
    /// <summary>Told when the person sends the form.</summary>
    [Parameter] public EventCallback OnSubmit { get; set; }

    /// <summary>The form's fields, its notices and its button.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
