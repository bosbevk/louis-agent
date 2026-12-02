using LouisAgent.Abstractions.Sites;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Contracts.Site;
using LouisAgent.Api.Endpoints.Routing;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace LouisAgent.Api.Site.Places;

/// <summary>
/// A site's search over its own places: <c>GET /v1/site/places?q=</c> answers the places that hold the visitor's
/// words, the best first, no more than the host's limit, from the same index the guide's FindPlace reads.
/// </summary>
/// <remarks>
/// Retrieval with no model: the index is read from the real pages, so a search costs nothing, and only asking the
/// agent spends a model call. The route is open, as the pages it searches are: it answers only what any visitor
/// reads on them.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0107-every-section-has-an-address.md">ADR 0107: every section has an address</seealso>
internal sealed class SitePlaceSearch(ISitePlaces places)
{
    /// <summary>Maps the search on the site's <c>/v1</c> group, open to every visitor.</summary>
    public static void Map(IEndpointRouteBuilder v1, ISitePlaces places)
    {
        var search = new SitePlaceSearch(places);
        v1.MapGet("/site/places", search.FindAsync).WithAccess(RouteAccess.Open);
    }

    /// <summary>
    /// The places that hold the words, no more than the host's limit; none when there are no words, or none long
    /// enough.
    /// </summary>
    private async Task<JsonHttpResult<PlacesReply>> FindAsync(string? q, [FromServices] ApiLimits limits,
        CancellationToken cancellationToken)
    {
        var found = string.IsNullOrWhiteSpace(q)
            ? []
            : await places.FindAsync(q, limits.PlaceResults, cancellationToken);
        var reply = new PlacesReply([.. found.Select(Found)]);
        return TypedResults.Json(reply);
    }

    /// <summary>A place as the search answers it: its address, heading and first words.</summary>
    private static PlaceFound Found(SitePlace place) => new(place.Address, place.Heading, place.Text);
}
