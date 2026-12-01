namespace LouisAgent.Acp.Rider.Mcp.Requests;

/// <summary>What the opening call tells Rider: the MCP version we speak, what we can do, and who we are.</summary>
public sealed record InitializeParams(string ProtocolVersion, NoParams Capabilities, McpClientName ClientInfo)
{
    /// <summary>The opening call this client makes: MCP 2024-11-05, no capabilities of its own.</summary>
    public static readonly InitializeParams OfThisClient =
        new("2024-11-05", NoParams.Instance, new McpClientName("louis-agent", "1.0"));
}
