using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Mcp.Transport;

/// <summary>
/// The transport the host's builder was made for, kept on its services, so the MCP server registers the one that
/// matches the host it runs on.
/// </summary>
/// <param name="Transport">The transport <c>Mcp:Transport</c> named when the builder was made.</param>
internal sealed record ChosenTransport(McpTransport Transport)
{
    /// <summary>
    /// The transport recorded on these services; a builder made without <c>McpHost.CreateBuilder</c> recorded none,
    /// and gets stdio, as an unset setting does.
    /// </summary>
    public static McpTransport On(IServiceCollection services) =>
        services.Select(service => service.ImplementationInstance).OfType<ChosenTransport>().SingleOrDefault()
            ?.Transport ?? McpTransport.Stdio;
}
