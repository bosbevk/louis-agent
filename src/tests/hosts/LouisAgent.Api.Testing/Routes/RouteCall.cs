using System.Net;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace LouisAgent.Api.Testing.Routes;

/// <summary>A call a test makes to a route it only knows from the host's own list of them.</summary>
public static class RouteCall
{
    /// <summary>A path the route matches, every part it takes filled in.</summary>
    public static string PathOf(RouteEndpoint route) =>
        "/" + string.Join('/', route.RoutePattern.PathSegments.Select(segment =>
            string.Concat(segment.Parts.Select(Fill))));

    /// <summary>The method the route is called with: its own first, or a read where it takes any.</summary>
    public static HttpMethod MethodOf(RouteEndpoint route) =>
        new(route.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.FirstOrDefault() ?? "GET");

    /// <summary>
    /// Whether an answer is the API's own for a path without a route, in its very words, and not a route's that ran
    /// and found nothing.
    /// </summary>
    public static async Task<bool> IsNoRouteAsync(HttpResponseMessage answer, string path)
    {
        string body = await answer.Content.ReadAsStringAsync();
        return answer.StatusCode == HttpStatusCode.NotFound && body.Contains($"This API has no route {path}.");
    }

    /// <summary>One part of a path: its own word, or a made-up name, id or number, as the route wants it.</summary>
    private static string Fill(RoutePatternPart part) => part switch
    {
        RoutePatternLiteralPart literal => literal.Content,
        RoutePatternParameterPart parameter when Wants(parameter, "guid") => Guid.Empty.ToString("D"),
        RoutePatternParameterPart parameter when Wants(parameter, "int") => "1",
        _ => "made-up"
    };

    /// <summary>Whether a part of a path must be of this kind.</summary>
    private static bool Wants(RoutePatternParameterPart part, string kind) =>
        part.ParameterPolicies.Any(policy => policy.Content == kind);
}
