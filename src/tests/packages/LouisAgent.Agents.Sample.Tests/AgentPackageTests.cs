using LouisAgent.Agents.Sample;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Choices;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
using LouisAgent.Packs.Calculator;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Agents.Sample.Tests;

/// <summary>
/// An agent is one package a host adds with one line: its Add method brings its identity and asks for its packs,
/// and two agents that share a pack hold it once.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public class AgentPackageTests
{
    /// <summary>
    /// A host that adds only the sample agent can ask it a question: the model is offered the agent's own tool and the
    /// calculator's, and the answer comes from the agent's own pack.
    /// </summary>
    [Test]
    public async Task AnAgentAddedWithOneLine_AnswersWithItsOwnPack()
    {
        var greet = new FunctionCallContent("call_1", nameof(SampleTools.Greet), new Dictionary<string, object?>());
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [greet])),
            messages => new ChatResponse(new ChatMessage(ChatRole.Assistant, ToolResultIn(messages))));
        using var host = HostWith(model, agent => agent.AddSampleAgent());

        var context = host.Services.GetRequiredService<AgentHostContext>();
        var sample = context.Engines.Catalog.Identity("sample")!;
        var engine = context.Engines.GetOrCreate(context.Engines.Catalog.ToolsetsOf(sample));
        string answer = await engine.ProcessPromptAsync(engine.StartConversation(), "hello");

        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.EqualTo(SampleTools.Greeting));
            Assert.That(model.ToolNamesSent[0], Does.Contain(nameof(SampleTools.Greet)).And.Contain("Calculate"));
        });
    }

    /// <summary>Two agents that both ask for the calculator hold it once, beside each one's identity.</summary>
    [Test]
    public void TwoAgentsThatShareAPack_HoldItOnce()
    {
        var catalog = new LouisAgentBuilder().AddSampleAgent().AddSecondSampleAgent().BuildCatalog();

        Assert.Multiple(() =>
        {
            Assert.That(catalog.Identities.Select(identity => identity.Name),
                Is.EqualTo(new[] { "sample", "second-sample" }));
            Assert.That(catalog.Packs.OfType<CalculatorPack>().Count(), Is.EqualTo(1));
            Assert.That(catalog.Packs.Select(pack => pack.Name),
                Is.EquivalentTo(new[] { SamplePack.Toolset, CalculatorToolset.Calculator.Wire() }));
        });
    }

    /// <summary>The text of the last tool result the model was sent back.</summary>
    private static string ToolResultIn(IList<ChatMessage> messages) =>
        messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>().Last().Result?.ToString()
        ?? "";

    /// <summary>A host on the builder whose model is the one given, its context built offline.</summary>
    private static IHost HostWith(IChatClient model, Action<LouisAgentBuilder> agents)
    {
        var builder = Host.CreateApplicationBuilder([]);
        // The agents the test adds, and the shared in-memory record, so its tools run.
        builder.AddLouisAgent(agent => agents(agent.Audit(InMemoryAuditSink.Shared)), (catalog, services, _) =>
            AgentHost.Build(new CoreSettings(TestPaths.Agent(), new LlmSettings(), new EngineLimits()),
                new GivenModel(model), catalog,
                services));
        return builder.Build();
    }

    /// <summary>A model factory that hands out the one model a test gives it.</summary>
    private sealed class GivenModel(IChatClient model) : ILlmClientFactory
    {
        /// <summary>The test's model, whatever the settings ask for.</summary>
        public IChatClient Create(LlmOptions options) => model;
    }
}
