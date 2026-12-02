namespace LouisAgent.Abstractions.Web.Rendering;

/// <summary>
/// Reads a page the way a browser would, for sites that draw their content with JavaScript, which a plain fetch reads
/// as empty. There is one implementation per renderer, picked in the engine's factory.
/// </summary>
public interface IPageRenderer
{
    /// <summary>Shown to the model, e.g. "Tavily".</summary>
    string Name { get; }

    /// <summary>
    /// The page's readable text. A problem the user can act on (no key, a page the renderer couldn't open, a plan's
    /// limit) throws <c>PageRenderException</c>, from the web contracts' project, and its message is shown as is.
    /// </summary>
    Task<RenderedPage> RenderAsync(Uri url, CancellationToken cancellationToken = default);
}
