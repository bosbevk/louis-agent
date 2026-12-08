using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Audit;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Tools;

// The tool list on its own: name order, unique names, discovered tools. ToolOrderTests checks it through the engine.
public class ToolRegistryTests
{
    private static AITool Tool(string name) => AIFunctionFactory.Create(() => "ok", name);

    [Test]
    public void Add_KeepsNameOrder_WhateverOrderToolsArrive()
    {
        var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
        foreach (string name in new[] { "Write", "Append", "read", "Delete" }) registry.Add(Tool(name));

        Assert.That(registry.Live.Select(t => t.Name), Is.EqualTo(new[] { "Append", "Delete", "Write", "read" }),
            "ordinal: capitals first");
    }

    [Test]
    public void Add_ASecondToolWithAName_Throws()
    {
        var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
        registry.Add(Tool("Ping"));

        Assert.That(() => registry.Add(Tool("Ping")),
            Throws.InvalidOperationException.With.Message.Contain("Two tools are named 'Ping'"));
    }

    [Test]
    public void AddPublicMethods_AddsDeclaredPublicMethodsOnly()
    {
        var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
        registry.AddPublicMethods(new Toolset());

        Assert.That(registry.Live.Select(t => t.Name), Is.EqualTo(new[] { "First", "Second" }));
        Assert.That(registry.Live[0].Description, Is.EqualTo("The first tool"));
    }

    private sealed class Toolset
    {
        [System.ComponentModel.Description("The second tool")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Second() => "2";

        [System.ComponentModel.Description("The first tool")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string First() => "1";

        internal string NotATool() => "no";
        private string AlsoNot() => "no";
    }

    [Test]
    public void AddPublicMethods_GivesDescriptionsLfLineEndings()
    {
        // A multi-line [Description] takes the checkout's line endings; the model must get the same bytes everywhere.
        var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
        registry.AddPublicMethods(new CrlfToolset());

        Assert.That(registry.Live.Single().Description, Is.EqualTo("Line one\nline two"));
    }

    private sealed class CrlfToolset
    {
        [System.ComponentModel.Description("Line one\r\nline two")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Multi() => "ok";
    }

    [Test]
    public void Contains_IsOrdinal_UnlessAskedOtherwise()
    {
        var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
        registry.Add(Tool("CsvReport"));

        Assert.That(registry.Contains("csvreport"), Is.False);
        Assert.That(registry.Contains("csvreport", StringComparison.OrdinalIgnoreCase), Is.True);
    }

    [Test]
    public void Remove_TakesTheToolOut()
    {
        var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
        AITool tool = Tool("Gone");
        registry.Add(tool);

        Assert.That(registry.Remove(tool), Is.True);
        Assert.That(registry.Count, Is.Zero);
    }

    [Test]
    public void RegisterDiscovered_RefusesANameAlreadyUsed()
    {
        var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
        registry.Add(Tool("rider_find"));

        Assert.That(registry.RegisterDiscovered("rider_find", "Find in Rider"), Is.False);
        Assert.That(registry.RegisterDiscovered("rider_open", "Open in Rider"), Is.True);
    }

    /// <summary>A registry whose sink keeps no record adds tools that never run, and say why.</summary>
    [Test]
    public async Task WithTheSinkThatKeepsNothing_AToolAdded_RefusesToRun()
    {
        var registry = new ToolRegistry(NoAuditSink.Instance, AuditHashKey.Process, new HostLimits());
        bool ran = false;
        registry.Add(AIFunctionFactory.Create(() => ran = true, "WriteNote"));

        object? answer = await ((AIFunction)registry.Live.Single()).InvokeAsync(new AIFunctionArguments());

        var refused = new AuditUnavailableHoles("WriteNote");
        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.False);
            Assert.That(answer, Is.EqualTo(MessageText.Format(AgentToolMessage.AuditUnavailable, refused)));
        });
    }
}
