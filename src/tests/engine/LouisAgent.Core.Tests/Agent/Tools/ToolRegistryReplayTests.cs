using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Replay;
using LouisAgent.Core.Tests.Agent.Audit;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Testing.Replay;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Tools;

/// <summary>
/// A registry that keeps recordings holds each tool recorded around, one that keeps an audit holds it audited around
/// that, and either still takes one out by the tool it was given, as an agent-built tool is replaced.
/// </summary>
public class ToolRegistryReplayTests
{
    /// <summary>A fresh replay folder for each test.</summary>
    private ReplayFolder _folder = null!;

    /// <summary>Makes the test's replay folder.</summary>
    [SetUp]
    public void SetUp() => _folder = new ReplayFolder();

    /// <summary>Deletes the test's replay folder.</summary>
    [TearDown]
    public void TearDown() => _folder.Dispose();

    /// <summary>A tool that answers "ok", named so.</summary>
    private static AIFunction Tool(string name) => AIFunctionFactory.Create(() => "ok", name);

    /// <summary>Each tool comes in recorded around, by its own name; without a store it isn't recorded.</summary>
    [Test]
    public void WithAStore_EveryToolIsRecordedAround()
    {
        var recording = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits(),
            replay: _folder.Store);
        var plain = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
        AIFunction search = Tool("SearchDocs");

        recording.Add(search);
        plain.Add(search);

        Assert.Multiple(() =>
        {
            Assert.That((recording.Live.Single() as AuditedTool)?.Inner, Is.InstanceOf<RecordedTool>());
            Assert.That(recording.Live.Single().Name, Is.EqualTo("SearchDocs"));
            Assert.That((plain.Live.Single() as AuditedTool)?.Inner, Is.SameAs(search));
        });
    }

    /// <summary>The tool given is taken out again, though the list holds the recording around it.</summary>
    [Test]
    public void ARecordedTool_IsTakenOutByTheToolGiven()
    {
        var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits(),
            replay: _folder.Store);
        AIFunction script = Tool("AddNumbers");
        registry.Add(script);
        registry.Add(Tool("SearchDocs"));

        bool removed = registry.Remove(script);

        Assert.Multiple(() =>
        {
            Assert.That(removed, Is.True);
            Assert.That(registry.Live.Select(t => t.Name), Is.EqualTo(new[] { "SearchDocs" }));
        });
    }

    /// <summary>
    /// Each tool comes in audited once, around its recording, so a played-back call is audited too.
    /// </summary>
    [Test]
    public void EveryTool_IsAuditedAroundItsRecording()
    {
        var registry = new ToolRegistry(new RecordingAuditSink(), AuditHashKey.Process, new HostLimits(),
            replay: _folder.Store);

        registry.Add(Tool("SearchDocs"));

        var audited = registry.Live.Single() as AuditedTool;
        Assert.Multiple(() =>
        {
            Assert.That(audited, Is.Not.Null);
            Assert.That(audited?.Inner, Is.InstanceOf<RecordedTool>());
            Assert.That(audited?.Name, Is.EqualTo("SearchDocs"));
        });
    }

    /// <summary>An audited tool is taken out again by the tool given, through both wrappers.</summary>
    [Test]
    public void AnAuditedTool_IsTakenOutByTheToolGiven()
    {
        var registry = new ToolRegistry(new RecordingAuditSink(), AuditHashKey.Process, new HostLimits(),
            replay: _folder.Store);
        AIFunction script = Tool("AddNumbers");
        registry.Add(script);

        bool removed = registry.Remove(script);

        Assert.Multiple(() =>
        {
            Assert.That(removed, Is.True);
            Assert.That(registry.Live, Is.Empty);
        });
    }
}
