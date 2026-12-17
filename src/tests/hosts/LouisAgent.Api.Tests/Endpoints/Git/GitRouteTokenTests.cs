using System.Reflection;
using Microsoft.AspNetCore.Routing;

namespace LouisAgent.Api.Tests.Endpoints.Git;

/// <summary>
/// A git read stops when its client leaves, so its handler takes the request's token. A change takes none: stopped half
/// way it could leave the index locked, or a merge that was never undone.
/// </summary>
public class GitRouteTokenTests
{
    /// <summary>Exactly the git routes that only read take the request's token.</summary>
    [Test]
    public async Task OnlyAGitRead_TakesTheRequestsToken()
    {
        await using var app = ApiTestHost.Build();
        var routes = ApiTestHost.ListRoutes(app)
            .Where(route => ApiTestHost.ReadPattern(route).StartsWith("/v1/git/", StringComparison.Ordinal)).ToList();

        Assert.That(routes.Where(TakesAToken).Select(ApiTestHost.DescribeRoute),
            Is.EquivalentTo(routes.Select(ApiTestHost.DescribeRoute)
                .Where(route => route.StartsWith("GET ", StringComparison.Ordinal))).And.Not.Empty);
    }

    /// <summary>Whether the route's handler takes the request's token.</summary>
    private static bool TakesAToken(RouteEndpoint route) =>
        route.Metadata.GetRequiredMetadata<MethodInfo>().GetParameters()
            .Any(parameter => parameter.ParameterType == typeof(CancellationToken));
}
