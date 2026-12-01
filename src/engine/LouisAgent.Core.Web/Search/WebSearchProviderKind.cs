namespace LouisAgent.Core.Web.Search;

/// <summary>
/// The search engines <c>Agent:WebSearchProvider</c> can name (ADR 0024), in the order the "supported" message
/// lists them; <c>ddg</c> is an alias of <see cref="DuckDuckGo"/>.
/// </summary>
public enum WebSearchProviderKind
{
    Tavily,
    Google,
    Searxng,
    DuckDuckGo,
}
