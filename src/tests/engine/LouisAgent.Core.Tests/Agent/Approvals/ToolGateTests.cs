using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Approvals;

/// <summary>
/// A turn's tools pass the host's policy before the model sees them: a tool it runs is left as it is, one it asks
/// about is marked for approval, and one it refuses answers every call with a refusal and never runs.
/// </summary>
public class ToolGateTests
{
    /// <summary>How often the gated tool really ran.</summary>
    private int _runs;

    /// <summary>A tool that counts its runs.</summary>
    private AIFunction Counting() => AIFunctionFactory.Create(() =>
    {
        _runs++;
        return "done";
    }, "Act");

    /// <summary>A tool the policy runs is the same tool.</summary>
    [Test]
    public void ARunTool_IsLeftAsItIs()
    {
        var tool = Counting();

        var gated = ToolGate.Gate([tool], new Always(ToolApproval.Run), identity: null);

        Assert.That(gated.Single(), Is.SameAs(tool));
    }

    /// <summary>A tool the policy asks about is marked for approval, with its name and its effect kept.</summary>
    [Test]
    public void AnAskedTool_IsMarkedForApproval()
    {
        var tool = Counting();

        var gated = ToolGate.Gate([tool], new Always(ToolApproval.Ask), identity: null).Single();

        Assert.Multiple(() =>
        {
            Assert.That(gated.GetService(typeof(ApprovalRequiredAIFunction)), Is.Not.Null);
            Assert.That(gated.Name, Is.EqualTo("Act"));
            Assert.That(ToolEffect.Of(gated), Is.EqualTo(ToolEffect.Of(tool)));
        });
    }

    /// <summary>A refused tool stays offered, but its call answers with a refusal and the tool never runs.</summary>
    [Test]
    public async Task ARefusedTool_AnswersWithARefusal_AndNeverRuns()
    {
        var gated = (AIFunction)ToolGate.Gate([Counting()], new Always(ToolApproval.Refuse), identity: null).Single();

        object? answer = await gated.InvokeAsync(new AIFunctionArguments());

        Assert.Multiple(() =>
        {
            Assert.That(gated.Name, Is.EqualTo("Act"));
            Assert.That(answer?.ToString(), Does.Contain("'Act' was NOT run: this chat may not use it"));
            Assert.That(_runs, Is.Zero);
        });
    }

    /// <summary>The policy is asked with the tool's effect, its name and the chat's identity.</summary>
    /// <summary>
    /// A decision the gate doesn't know, such as a number a host's own policy cast by mistake, refuses the tool:
    /// authorization fails closed, never into a run.
    /// </summary>
    [Test]
    public async Task AnUnknownDecision_RefusesTheTool()
    {
        const ToolApproval unknown = (ToolApproval)42;
        var gated = (AIFunction)ToolGate.Gate([Counting()], new Always(unknown), identity: null).Single();

        object? answer = await gated.InvokeAsync(new AIFunctionArguments());

        Assert.Multiple(() =>
        {
            Assert.That(answer?.ToString(), Does.Contain("'Act' was NOT run: this chat may not use it"));
            Assert.That(_runs, Is.Zero);
        });
    }

    [Test]
    public void ThePolicy_IsAskedWithTheEffectTheNameAndTheIdentity()
    {
        var policy = new Recording();
        var identity = new TurnIdentity("guesthouse", IsDemonstration: true);

        ToolGate.Gate([Counting()], policy, identity);

        Assert.That(policy.Asked, Is.EqualTo(new[] { (ToolEffect.Undeclared, "Act", identity) }));
    }

    /// <summary>A policy that gives the same answer for every tool.</summary>
    private sealed class Always(ToolApproval approval) : IApprovalPolicy
    {
        /// <summary>The one answer.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) => approval;
    }

    /// <summary>A policy that keeps what it was asked and runs everything.</summary>
    private sealed class Recording : IApprovalPolicy
    {
        /// <summary>Each question, in order.</summary>
        public List<(ToolEffect, string, TurnIdentity?)> Asked { get; } = [];

        /// <summary>Keeps the question and runs the tool.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity)
        {
            Asked.Add((effect, tool, identity));
            return ToolApproval.Run;
        }
    }
}
