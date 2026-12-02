using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Acp.Messages.Holes.Log.Rider.Discovery;
using LouisAgent.Acp.Messages.Holes.Log.Rider.Mcp;

namespace LouisAgent.Acp.Messages;

/// <summary>Log lines for Rider's tool discovery and its MCP client, written to stderr and the run file.</summary>
public enum RiderLogMessage
{
    [Description("Starting MCP tool discovery from {Endpoint}")]
    [Holes(typeof(DiscoveryStartingHoles))]
    DiscoveryStarting,

    [Description("Startup task exception: {Error}")]
    [Holes(typeof(StartupFailedHoles))]
    StartupFailed,

    [Description("MCP discovery disabled or not configured")]
    DiscoveryDisabled,

    [Description("No tools discovered from Rider MCP server")]
    NoToolsDiscovered,

    [Description("Failed to register tool '{Name}': {Reason}")]
    [Holes(typeof(RegisterFailedHoles))]
    RegisterFailed,

    [Description("Discovered and registered {Registered}/{Count} tools from Rider")]
    [Holes(typeof(RegisteredHoles))]
    Registered,

    [Description("Tool discovery failed: {Reason}")]
    [Holes(typeof(DiscoveryFailedHoles))]
    DiscoveryFailed,

    [Description("Failed to connect to Rider at {Endpoint}: {Reason}")]
    [Holes(typeof(McpConnectFailedHoles))]
    McpConnectFailed,

    [Description("Tool discovery error: {Reason}")]
    [Holes(typeof(McpDiscoveryErrorHoles))]
    McpDiscoveryError,

    [Description("Initialize failed: {Status}. Response: {Body}")]
    [Holes(typeof(McpInitializeFailedHoles))]
    McpInitializeFailed,

    [Description("Session established: {Session}")]
    [Holes(typeof(McpSessionEstablishedHoles))]
    McpSessionEstablished,

    [Description("Discovered {Count} tools from Rider")]
    [Holes(typeof(McpToolsDiscoveredHoles))]
    McpToolsDiscovered,

    [Description("Stream discovery failed: {Reason}")]
    [Holes(typeof(McpStreamDiscoveryFailedHoles))]
    McpStreamDiscoveryFailed,
}
