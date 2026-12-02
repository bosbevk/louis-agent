using LouisAgent.Api.Config;
using LouisAgent.Api.Endpoints.Admin;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Api.Hosting;

/// <summary>
/// The agent's API as a part of a web host: its services and its settings, the key check in the key stage, and the
/// API's routes with the admin's in the routes stage.
/// </summary>
/// <remarks>
/// A part a library adds through the builder's <c>Services</c>. The admin key is the API's settings' part,
/// <see cref="AdminOptions"/>, which every part whose routes are the admin's asks for.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class ApiPart
{
    /// <summary>
    /// Serves the agent's API: every call presents the agent's key, unless the open door lets a visitor in, and the
    /// admin's routes take the admin's.
    /// </summary>
    public static LouisAgentBuilder Api(this LouisAgentBuilder agent)
    {
        agent.Services.AddApi();
        agent.Services.AddSingleton(new HostPart(HostStage.TheKey, stage => stage.App.UseLouisAgentKey()));
        agent.Services.AddSingleton(new HostPart(HostStage.Routes, MapRoutes));
        return agent;
    }

    /// <summary>The API's routes and the admin's, on the host's context and the key read once.</summary>
    private static void MapRoutes(HostStageContext stage)
    {
        ApiStartup.RequireKeyChecked(stage.App);
        var host = stage.App.Services.GetRequiredService<AgentHostContext>();
        string? adminKey = stage.App.Services.GetRequiredService<AdminOptions>().Key;
        stage.App.MapApi(host).MapAdmin(adminKey);
    }
}
