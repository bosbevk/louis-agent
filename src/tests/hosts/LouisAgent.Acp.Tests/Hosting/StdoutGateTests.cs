using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Acp.Tests.Hosting;

/// <summary>
/// F140.1, step 1, the stdout gate: a console host built on .NET's own host builder through <c>AddLouisAgent</c>
/// writes nothing to stdout, since stdout is the ACP and MCP servers' protocol and a log line there breaks the client
/// (ADR 0009). .NET's console logger, which the builder adds by default, is what it keeps out.
/// </summary>
[NonParallelizable]
public class StdoutGateTests
{
    /// <summary>
    /// A host made by <c>Host.CreateApplicationBuilder</c>, started, logged through at every level and stopped,
    /// leaves stdout empty.
    /// </summary>
    [Test]
    public async Task AConsoleHostOnTheBuilder_WritesNothingToStdout()
    {
        var stdout = new StringWriter();
        var original = Console.Out;
        Console.SetOut(stdout);
        try
        {
            // The host as a console program builds it, with the builder's call and nothing in it.
            var builder = Host.CreateApplicationBuilder([]);
            builder.AddLouisAgent(_ => { });

            // Started and stopped, so the host's own lifetime lines are written too, then a line at each level.
            using (var host = builder.Build())
            {
                await host.StartAsync();
                var log = host.Services.GetRequiredService<ILogger<StdoutGateTests>>();
                log.LogCritical("critical");
                log.LogError("error");
                log.LogWarning("warning");
                log.LogInformation("information");
                await host.StopAsync();
            }
        }
        finally
        {
            Console.SetOut(original);
        }

        Assert.That(stdout.ToString(), Is.Empty);
    }
}
