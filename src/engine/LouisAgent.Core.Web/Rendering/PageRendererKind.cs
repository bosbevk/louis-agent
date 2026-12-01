namespace LouisAgent.Core.Web.Rendering;

/// <summary>
/// The page renderers <c>Agent:PageRenderer</c> can name (ADR 0024), in the order the "supported" message lists
/// them. Parsed once in <see cref="PageRendererFactory"/>.
/// </summary>
public enum PageRendererKind
{
    Chrome,
    Tavily,
}
