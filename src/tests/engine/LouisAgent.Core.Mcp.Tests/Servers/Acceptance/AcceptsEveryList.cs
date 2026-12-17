using LouisAgent.Core.Mcp.Connecting.Acceptance;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Servers.Acceptance;

/// <summary>Lets every call through, whatever the server lists, for a test about something else.</summary>
/// <remarks>A Stub (Meszaros's test doubles), which keeps the version it was last told for the one test about that.</remarks>
internal sealed class AcceptsEveryList : IToolsAcceptance
{
    /// <summary>The version the server gave itself with its last list.</summary>
    public string? Version { get; private set; }

    /// <inheritdoc />
    public void Take(IReadOnlyList<Tool> list, string? version) => Version = version;

    /// <inheritdoc />
    public void ThrowIfRefused()
    {
        // Nothing is ever refused.
    }
}
