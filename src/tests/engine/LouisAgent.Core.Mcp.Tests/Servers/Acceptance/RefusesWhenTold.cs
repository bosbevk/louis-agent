using LouisAgent.Core.Mcp.Connecting.Acceptance;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Servers.Acceptance;

/// <summary>Lets everything through until a test says the server's list is refused, and then nothing.</summary>
/// <remarks>A Stub (Meszaros's test doubles).</remarks>
internal sealed class RefusesWhenTold : IToolsAcceptance
{
    /// <summary>Whether the server's last list counts as refused.</summary>
    public bool IsRefused { get; set; }

    /// <inheritdoc />
    public void Take(IReadOnlyList<Tool> list, string? version)
    {
        // What the list holds doesn't matter here, only what the test says.
    }

    /// <inheritdoc />
    public void ThrowIfRefused()
    {
        if (IsRefused) throw new ToolsNotAcceptedException("gate");
    }
}
