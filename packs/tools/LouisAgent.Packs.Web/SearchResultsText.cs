using System.Text;
using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Web.Search;
using LouisAgent.Core.Web.Abstractions.Messages;
using LouisAgent.Core.Web.Abstractions.Messages.Holes.Search;

namespace LouisAgent.Packs.Web;

/// <summary>
/// The results of a web search as the model reads them: framed as search results, a heading with the query inside,
/// then each hit numbered.
/// </summary>
/// <param name="Text">The whole text, as the search tool hands it back.</param>
internal sealed record SearchResultsText(string Text)
{
    /// <summary>The heading for the query and its engine, then each result's title, address and snippet.</summary>
    public static SearchResultsText Of(IReadOnlyList<WebSearchResult> results, SearchResultsHoles heading)
    {
        var text = new StringBuilder(MessageText.Format(WebToolMessage.SearchResults, heading));
        for (int i = 0; i < results.Count; i++)
        {
            var result = results[i];
            text.Append($"\n{i + 1}. {result.Title}\n   {result.Url}");
            if (!string.IsNullOrWhiteSpace(result.Snippet)) text.Append($"\n   {result.Snippet}");
            text.Append('\n');
        }

        // The last result's line end, or the heading's when there is none, closes nothing and goes.
        var source = new OutsideSource(OutsideSourceKind.SearchResults, nameof(WebTools.WebSearch));
        return new SearchResultsText(new OutsideText(source, text.ToString().TrimEnd()).Framed());
    }
}
