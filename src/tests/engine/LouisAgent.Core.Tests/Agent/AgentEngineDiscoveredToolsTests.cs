using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent;

/// <summary>
/// A tool found outside the engine, such as one of Rider's, is taken in only when the model takes tools.
/// </summary>
public class AgentEngineDiscoveredToolsTests
{
    /// <summary>A tool found outside is taken in.</summary>
    [Test]
    public void RegisterDiscoveredTool_WithValidTool_ReturnsTrue()
    {
        var engine = Engine(supportsTools: true);

        var result = engine.RegisterDiscoveredTool("rider_build", "Build the project");

        Assert.That(result, Is.True);
    }

    /// <summary>Two tools found outside are both taken in.</summary>
    [Test]
    public void RegisterDiscoveredTool_LogsDiscoveredTools()
    {
        var engine = Engine(supportsTools: true);

        var result1 = engine.RegisterDiscoveredTool("rider_build", "Build the project");
        var result2 = engine.RegisterDiscoveredTool("rider_test", "Run tests");

        Assert.That(result1, Is.True);
        Assert.That(result2, Is.True);
    }

    /// <summary>A model that takes no tools takes none found outside either.</summary>
    [Test]
    public void RegisterDiscoveredTool_WhenToolsDisabled_ReturnsFalse()
    {
        var engine = Engine(supportsTools: false);

        var result = engine.RegisterDiscoveredTool("rider_build", "Build");

        Assert.That(result, Is.False);
    }

    /// <summary>Three tools found outside are all taken in.</summary>
    [Test]
    public void RegisterDiscoveredTool_MultipleToolsCanBeRegistered()
    {
        var engine = Engine(supportsTools: true);

        var result1 = engine.RegisterDiscoveredTool("rider_build", "Build");
        var result2 = engine.RegisterDiscoveredTool("rider_test", "Test");
        var result3 = engine.RegisterDiscoveredTool("rider_debug", "Debug");

        Assert.That(result1, Is.True);
        Assert.That(result2, Is.True);
        Assert.That(result3, Is.True);
    }

    /// <summary>The engine says whether its model takes tools, as it was built.</summary>
    [Test]
    public void SupportsTools_ReflectsConstructorValue()
    {
        var engineWith = Engine(supportsTools: true);
        var engineWithout = Engine(supportsTools: false);

        Assert.That(engineWith.SupportsTools, Is.True);
        Assert.That(engineWithout.SupportsTools, Is.False);
    }

    /// <summary>An engine over this folder, its model taking tools or not.</summary>
    private static AgentEngine Engine(bool supportsTools)
    {
        var options = new AgentOptions { WorkspaceRoot = Environment.CurrentDirectory };
        return AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), new StubChatClient(), options, new EngineLimits())
            .WithSupportsTools(supportsTools).WithAudit(InMemoryAuditSink.Shared).Build();
    }

    /// <summary>A model that is never asked anything here.</summary>
    private class StubChatClient : IChatClient
    {
        /// <summary>Not read here.</summary>
        public ChatClientMetadata Metadata => throw new NotImplementedException();

        /// <summary>An empty answer.</summary>
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(default(ChatResponse)!);

        /// <summary>Not streamed here.</summary>
        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        /// <summary>No services.</summary>
        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        /// <summary>Holds nothing to let go of.</summary>
        public void Dispose()
        {
        }
    }
}
