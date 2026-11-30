using LouisAgent.Api.Messages;
using LouisAgent.Composition.Messages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace LouisAgent.Api.Hosting;

/// <summary>
/// What a part is handed at its stage: the built host, and in the routes stage the API's own <c>/v1</c> group for a
/// host's routes, the one group every part maps on, so the API's key rule and its errors hold for them too.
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
