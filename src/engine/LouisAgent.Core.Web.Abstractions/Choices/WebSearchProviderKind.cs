using System.ComponentModel;
using LouisAgent.Choices;

namespace LouisAgent.Core.Web.Abstractions.Choices;

/// <summary>
/// The search engines <c>Agent:WebSearchProvider</c> can name (ADR 0024), in the order the "supported" message
/// lists them; <c>ddg</c> is another name for DuckDuckGo.
/// </summary>
[TypeConverter(typeof(SettingChoiceConverter<WebSearchProviderKind>))]
public enum WebSearchProviderKind
{
    /// <summary>Tavily's search, a licensed API.</summary>
    Tavily,

    /// <summary>Google's Custom Search.</summary>
    Google,

    /// <summary>The SearXNG we run ourselves, for development.</summary>
    Searxng,

    /// <summary>DuckDuckGo, which needs no key.</summary>
    [SettingAlias("ddg")] DuckDuckGo,
}
