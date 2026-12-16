using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp.Tests.Transport;

/// <summary>
/// Over real stateless HTTP, on a port of this machine, a client that cancels a call makes the tool that is running it
/// see its cancellation. The server is this host's own, as <see cref="McpHost"/> maps it, and the client is the SDK's.
/// </summary>
[NonParallelizable]
public class StatelessHttpCancelTests
{
    /// <summary>The name of the one tool the test adds to the host: it runs until it is cancelled.</summary>
    private const string ToolName = "wait_until_cancelled";

    /// <summary>How long each signal may take before the test fails, so a broken one never hangs.</summary>
    private static readonly TimeSpan SignalBound = TimeSpan.FromSeconds(10);

    private string? _transport;

    /// <summary>Keeps the transport the machine had, and clears it so it can't decide the test.</summary>
    [SetUp]
    public void KeepTheTransport()
    {
        _transport = Environment.GetEnvironmentVariable("Mcp__Transport");
        Environment.SetEnvironmentVariable("Mcp__Transport", null);
    }

    /// <summary>Puts the transport back.</summary>
    [TearDown]
    public void PutTheTransportBack() => Environment.SetEnvironmentVariable("Mcp__Transport", _transport);

    /// <summary>
    /// A client cancels a call that is running: the tool on the server sees its token cancelled, and the client's own
    /// call ends as cancelled too.
    /// </summary>
    [Test]
    public async Task ACancelledCall_MakesTheRunningTool_SeeItsCancellation()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sawCancellation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var builder = WebHostOnAFreePort();
        builder.Services.AddMcpServer().WithTools([WaitingTool(started, sawCancellation)]);

        await builder.RunMcpAsync(async host =>
        {
            await host.StartAsync();
            var endpoint = new Uri(((WebApplication)host).Urls.First());
            var transport = new HttpClientTransportOptions
            {
                Endpoint = endpoint,
                TransportMode = HttpTransportMode.StreamableHttp,
            };
            using var cancelTheCall = new CancellationTokenSource();

            await using (var client = await McpClient.CreateAsync(new HttpClientTransport(transport)))
            {
                var call = client.CallToolAsync(ToolName, cancellationToken: cancelTheCall.Token).AsTask();
                await ReachedAsync(started.Task, "the tool never started running");

                await cancelTheCall.CancelAsync();

                await ReachedAsync(sawCancellation.Task, "the running tool never saw the call cancelled");
                Assert.That(async () => await call, Throws.InstanceOf<OperationCanceledException>(),
                    "the client's call ends as cancelled");
            }

            await host.StopAsync();
        });
    }

    /// <summary>
    /// The HTTP web host the MCP server runs on, listening on a free port of this machine, open on purpose and with the
    /// core tools only, so no setting of the machine can decide the test.
    /// </summary>
    private static WebApplicationBuilder WebHostOnAFreePort()
    {
        var builder = (WebApplicationBuilder)McpHost.CreateBuilder(["--Mcp:Transport=http"]);
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration["Mcp:ApiKey"] = "";
        builder.Configuration["Mcp:Auth"] = "off";
        builder.Configuration["Agent:AuditHashKey"] = "";
        builder.AddLouisAgent(agent => agent.Mcp().AddCatalog(AgentCatalog.CoreOnly).Audit(InMemoryAuditSink.Shared));
        return builder;
    }

    /// <summary>
    /// A tool that says when it has started, then waits for nothing but its token, and says when the token was
    /// cancelled.
    /// </summary>
    private static McpServerTool WaitingTool(TaskCompletionSource started, TaskCompletionSource sawCancellation)
    {
        async Task<string> WaitUntilCancelled(CancellationToken token)
        {
            started.SetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, token);
            }
            catch (OperationCanceledException)
            {
                sawCancellation.SetResult();
                throw;
            }

            return "never reached";
        }

        return McpServerTool.Create(WaitUntilCancelled, new McpServerToolCreateOptions { Name = ToolName });
    }

    /// <summary>Waits for a signal for a bounded time, and fails with <paramref name="whatHappened"/> if it never comes.</summary>
    private static async Task ReachedAsync(Task signal, string whatHappened)
    {
        try
        {
            await signal.WaitAsync(SignalBound);
        }
        catch (TimeoutException)
        {
            Assert.Fail($"{whatHappened}, in {SignalBound.TotalSeconds} seconds");
        }
    }
}
