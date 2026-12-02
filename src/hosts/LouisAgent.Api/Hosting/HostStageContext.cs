using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Messages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace LouisAgent.Api.Hosting;

/// <summary>
/// What a part is handed at its stage: the built host, and in the routes stage the API's own <c>/v1</c> group for the
/// routes a part keeps beside the API's, as the evals', the budgets' and a site's own are, so the API's key rule and
/// its errors hold for them too. The API maps its own routes, and the accounts theirs, on the host itself.
/// </summary>
/// <param name="App">The built host.</param>
/// <param name="Routes">
/// The API's group for a host's own routes in the routes stage, made the first time a part asks, since it needs the
/// key check; none before that stage.
/// </param>
public sealed record HostStageContext(WebApplication App, Lazy<RouteGroupBuilder>? Routes)
{
    /// <summary>The API's group, which only a routes part asks for.</summary>
    public RouteGroupBuilder Group =>
        Routes?.Value ?? throw new InvalidOperationException(MessageText.Format(ApiLogMessage.GroupOutsideRoutes));
}
