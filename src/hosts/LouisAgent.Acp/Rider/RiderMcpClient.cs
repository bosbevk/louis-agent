using System.Net.Http.Headers;
using System.Net.Http.Json;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Acp.Messages;
using LouisAgent.Acp.Messages.Holes.Log.Rider.Mcp;
using LouisAgent.Acp.Rider.Mcp;
using LouisAgent.Acp.Rider.Mcp.Replies;
using LouisAgent.Acp.Rider.Mcp.Requests;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Acp.Rider;

/// <summary>
/// Asks Rider's MCP server which tools it offers, over its <c>/stream</c> endpoint. When Rider isn't there it gives
/// back no tools, so the agent carries on without them.
/// </summary>
public sealed class RiderMcpClient : IDisposable
{
    private static readonly ILogger Log = AgentLogging.For<RiderMcpClient>();
    private const string Tag = "MCP";
    private const int RequestTimeoutSeconds = 30;

    /// <summary>The header Rider reads to know which project the calls are for.</summary>
    private const string ProjectPathHeader = "IJ_MCP_SERVER_PROJECT_PATH";

    /// <summary>The header that carries the session Rider opened.</summary>
    private const string SessionHeader = "mcp-session-id";

    private readonly HttpClient _httpClient;
    private readonly string _endpoint;
    private readonly string? _projectPath;
    private string? _sessionId;

    /// <summary>
    /// A client of Rider's MCP server at this address, for the project at this path, if one is given.
    /// </summary>
    public RiderMcpClient(string endpoint = "http://127.0.0.1:64482", string? projectPath = null)
    {
        _endpoint = endpoint.TrimEnd('/');
        _projectPath = projectPath;
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(RequestTimeoutSeconds) };
    }

    /// <summary>Rider's tools; none when Rider can't be reached or the calls fail, with the reason logged.</summary>
    public async Task<IList<DiscoveredTool>> DiscoverToolsAsync(CancellationToken ct = default)
    {
        try
        {
            return await DiscoverViaStreamAsync(ct);
        }
        catch (HttpRequestException ex)
        {
            var unreachable = new McpConnectFailedHoles(_endpoint, ex.Message);
            Log.Log(LogLevel.Warning, RiderLogMessage.McpConnectFailed, unreachable, tag: Tag);
            return [];
        }
        catch (Exception ex)
        {
            var failed = new McpDiscoveryErrorHoles(ex.Message);
            Log.Log(LogLevel.Warning, RiderLogMessage.McpDiscoveryError, failed, tag: Tag);
            return [];
        }
    }

    /// <summary>Opens a session with <c>initialize</c>, then asks for <c>tools/list</c> in it.</summary>
    private async Task<List<DiscoveredTool>> DiscoverViaStreamAsync(CancellationToken ct)
    {
        try
        {
            if (!await InitializeAsync(ct)) return [];

            var listTools = new McpRequest<NoParams>(2, "tools/list", NoParams.Instance);
            using var response = await SendAsync(listTools, ct);
            response.EnsureSuccessStatusCode();

            var reply = await response.Content.ReadFromJsonAsync<ToolsListReply>(RiderMcpJson.Options, ct);
            if (reply?.Result?.Tools is not { } listed) return [];

            List<DiscoveredTool> tools = listed.Select(tool => tool.ToDiscovered()).OfType<DiscoveredTool>().ToList();
            var found = new McpToolsDiscoveredHoles(tools.Count);
            Log.Log(LogLevel.Information, RiderLogMessage.McpToolsDiscovered, found, tag: Tag);
            return tools;
        }
        catch (Exception ex)
        {
            var failed = new McpStreamDiscoveryFailedHoles(ex.Message);
            Log.Log(LogLevel.Warning, RiderLogMessage.McpStreamDiscoveryFailed, failed, tag: Tag);
            return [];
        }
    }

    /// <summary>The opening call; keeps the session Rider names, and logs what it said when it refused.</summary>
    private async Task<bool> InitializeAsync(CancellationToken ct)
    {
        var initialize = new McpRequest<InitializeParams>(1, "initialize", InitializeParams.OfThisClient);
        using var response = await SendAsync(initialize, ct);
        if (!response.IsSuccessStatusCode)
        {
            var refused = new McpInitializeFailedHoles(response.StatusCode,
                await response.Content.ReadAsStringAsync(ct));
            Log.Log(LogLevel.Warning, RiderLogMessage.McpInitializeFailed, refused, tag: Tag);
            return false;
        }

        if (!response.Headers.TryGetValues(SessionHeader, out var sessions)) return true;
        _sessionId = sessions.FirstOrDefault();
        var opened = new McpSessionEstablishedHoles(_sessionId);
        Log.Log(LogLevel.Information, RiderLogMessage.McpSessionEstablished, opened, tag: Tag);
        return true;
    }

    /// <summary>Posts one call to <c>/stream</c>, with the project and the session when there are.</summary>
    private Task<HttpResponseMessage> SendAsync<TParams>(McpRequest<TParams> call, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{_endpoint}/stream")
        {
            Content = JsonContent.Create(call, options: RiderMcpJson.Options)
        };
        if (!string.IsNullOrWhiteSpace(_projectPath)) request.Headers.Add(ProjectPathHeader, _projectPath);
        if (!string.IsNullOrWhiteSpace(_sessionId)) request.Headers.Add(SessionHeader, _sessionId);

        // The stream answers in JSON or as server-sent events, and wants both named.
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        return _httpClient.SendAsync(request, ct);
    }

    /// <summary>Lets go of the HTTP client.</summary>
    public void Dispose() => _httpClient.Dispose();
}
