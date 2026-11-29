using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Llm.UsageMapping;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Acp.Tests.Hosting;

/// <summary>
/// F140.1, step 6: the ACP server runs the host the builder made. Started from a built host, it answers on stdout
/// exactly as the server answers when it is handed the same engine directly.
/// </summary>
[NonParallelizable]
public class AcpOnTheBuilderTests
{
    /// <summary>The one line Rider sends first.</summary>
    private const string Initialize =
        """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":1}}""";

    /// <summary><c>RunAcpAsync</c> on a built host answers <c>initialize</c> as the server does.</summary>
    [Test]
    public async Task TheServerFromABuiltHost_AnswersInitialize_AsTheServerDoes()
    {
        var context = AgentHost.Build(new LlmOptions(), TestPaths.Agent(), new NoModelFactory());
        var builder = Host.CreateApplicationBuilder([]);
        builder.AddLouisAgent(_ => { });
        // The context the test can build without this PC's settings, in place of the one built from the environment.
        builder.Services.AddSingleton(context);
        using var host = builder.Build();

        string fromTheHost = await StdoutOfAsync(() => host.RunAcpAsync());
        string direct = await StdoutOfAsync(() =>
            new AcpServer(context.Engine, usageInChat: context.Agent.UsageInChat).RunAsync());

        Assert.Multiple(() =>
        {
            Assert.That(fromTheHost, Does.Contain("\"id\":1"));
            Assert.That(fromTheHost, Is.EqualTo(direct));
        });
    }

    /// <summary>
    /// What a server writes to stdout when Rider sends it the one initialize line and closes the pipe.
    /// </summary>
    private static async Task<string> StdoutOfAsync(Func<Task> run)
    {
        var (originalIn, originalOut) = (Console.In, Console.Out);
        var stdout = new StringWriter();
        Console.SetIn(new StringReader(Initialize + Environment.NewLine));
        Console.SetOut(stdout);
        try
        {
            await run();
        }
        finally
        {
            Console.SetIn(originalIn);
            Console.SetOut(originalOut);
        }

        return stdout.ToString();
    }

    /// <summary>A model that is never asked: <c>initialize</c> needs none.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        public IChatClient Create(LlmOptions options) => new FakeChatClient();
        public IUsageMapper CreateUsageMapper(LlmOptions options) => new StandardUsageMapper();
    }
}
