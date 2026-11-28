using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Staging.Windows;

/// <summary>
/// A framed window (F134.1): a bar like a browser's with an address word, then whatever body it is given. It shows a
/// thing as the thing itself, a website in its window, and knows nothing of what the thing is.
/// </summary>
/// <remarks>
/// A wrapper with one slot (Louis: "like cool components we could reuse later in other projects"). The framework
/// offers two bodies to put in it, <see cref="SiteBody"/> and <see cref="WorkBody"/>, and a site may write its own.
/// Whether it stands in the light is told to it, since only the page knows which window is forward.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
public partial class FramedWindow
{
    /// <summary>The word in the bar, where a browser shows an address.</summary>
    [Parameter, EditorRequired]
    public string Address { get; set; } = "";

    /// <summary>Whether the window stands in the light.</summary>
    [Parameter]
    public bool Lit { get; set; }

    /// <summary>What the window shows.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>A head under the bar, such as a website's header; none for none.</summary>
    [Parameter]
    public RenderFragment? Head { get; set; }

    /// <summary>A column beside the head and the body, such as a website's chat; none for none.</summary>
    [Parameter]
    public RenderFragment? Side { get; set; }

    /// <summary>Whether the body scrolls, as a website's page does; otherwise it cuts what doesn't fit.</summary>
    [Parameter]
    public bool Scrolls { get; set; }

    /// <summary>How many times the address has changed: each change glows it and runs a line under the bar.</summary>
    [Parameter]
    public int Loads { get; set; }

    /// <summary>A site's own class for the window, for a look of its own; none for none.</summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>A site's own class for the body; none for none.</summary>
    [Parameter]
    public string? BodyClass { get; set; }

    /// <summary>Any other attribute a site gives the window, such as whose website it holds, or its colours.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? Attributes { get; set; }

    /// <summary>The body, for a script that scrolls it or reads it.</summary>
    public ElementReference Body { get; private set; }

    /// <summary>The window's classes: itself, lit when it stands in the light, and the site's own.</summary>
    private string Classes => string.Join(' ', ClassNames());

    /// <summary>The body's classes: itself, scrolling when it scrolls, and the site's own.</summary>
    private string BodyClasses => string.Join(' ', BodyClassNames());

    /// <summary>The address's classes: glowing once it has loaded.</summary>
    private string AddressClasses => Loads > 0 ? "window-address is-new" : "window-address";

    /// <summary>The address's key, new with each load, so its glow plays again.</summary>
    private string AddressKey => $"address-{Loads}";

    /// <summary>The loading line's key, new with each load, so it runs again.</summary>
    private string LoadingKey => $"loading-{Loads}";

    /// <summary>The window's class names, one at a time.</summary>
    private IEnumerable<string> ClassNames()
    {
        yield return "framed-window";
        if (Lit) yield return "is-lit";
        if (Class is not null) yield return Class;
    }

    /// <summary>The body's class names, one at a time.</summary>
    private IEnumerable<string> BodyClassNames()
    {
        yield return "window-body";
        if (Scrolls) yield return "is-scrolling";
        if (BodyClass is not null) yield return BodyClass;
    }
}
