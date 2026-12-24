using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Approvals.Questions;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Tests.Agent.Audit;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Tests.Agent.Approvals;

/// <summary>
/// A turn's tools pass the host's policy before the model sees them: a tool it runs is left as it is, one it asks
/// about is marked for approval, and one it refuses answers every call with a refusal and never runs.
/// </summary>
public class ToolGateTests
{
    /// <summary>How often the gated tool really ran.</summary>
    private int _runs;

    /// <summary>The record an audited tool writes to.</summary>
    private RecordingAuditSink _sink = null!;

    /// <summary>No runs yet, and an empty record.</summary>
    [SetUp]
    public void SetUp()
    {
        _runs = 0;
        _sink = new RecordingAuditSink();
    }

    /// <summary>A tool that counts its runs.</summary>
    private AIFunction Counting() => AIFunctionFactory.Create(() =>
    {
        _runs++;
        return "done";
    }, "Act");

    /// <summary>The counting tool with an audit around it, as an engine's registry puts one.</summary>
    private AuditedTool Audited() =>
        new(Counting(), _sink, AuditHashKey.Process, new HostLimits(), new FakeTimeProvider());

    /// <summary>A tool the policy runs is the same tool.</summary>
    [Test]
    public void ARunTool_IsLeftAsItIs()
    {
        var tool = Counting();

        var gated = ToolGate.Gate([tool], new Always(ToolApproval.Run), identity: null);

        Assert.That(gated.Single(), Is.SameAs(tool));
    }

    /// <summary>
    /// A tool the policy asks about is marked for approval, with its name and its effect kept, and says whether it is
    /// asked about every time.
    /// </summary>
    [TestCase(ToolApproval.Ask, false)]
    [TestCase(ToolApproval.AskEachTime, true)]
    public void AnAskedTool_IsMarkedForApproval(ToolApproval decided, bool eachTime)
    {
        var tool = Counting();

        var gated = ToolGate.Gate([tool], new Always(decided), identity: null).Single();

        Assert.Multiple(() =>
        {
            Assert.That(gated.GetService(typeof(ApprovalRequiredAIFunction)), Is.Not.Null, "the call wouldn't wait");
            Assert.That(gated.GetService(typeof(EachTimeTool)) is not null, Is.EqualTo(eachTime));
            Assert.That(gated.Name, Is.EqualTo("Act"));
            Assert.That(ToolEffect.Of(gated), Is.EqualTo(ToolEffect.Of(tool)));
        });
    }

    /// <summary>
    /// A refused tool stays offered, but its call is on the record as refused, answers with a refusal, and the tool
    /// never runs.
    /// </summary>
    [Test]
    public async Task ARefusedTool_AnswersWithARefusal_AndNeverRuns()
    {
        var gated = (AIFunction)ToolGate.Gate([Audited()], new Always(ToolApproval.Refuse), identity: null).Single();

        object? answer = await gated.InvokeAsync(new AIFunctionArguments());

        Assert.Multiple(() =>
        {
            Assert.That(gated.Name, Is.EqualTo("Act"));
            Assert.That(answer?.ToString(), Does.Contain("'Act' was NOT run: this chat may not use it"));
            Assert.That(_runs, Is.Zero);
            Assert.That(_sink.Decisions.Select(line => line.Decided), Is.EqualTo(new[] { DecisionKind.Refused }));
        });
    }

    /// <summary>
    /// A refused tool with no audit around it has no record to write its refusal to, so it answers that the audit is
    /// unavailable, and still never runs.
    /// </summary>
    [Test]
    public async Task ARefusedToolWithNoAudit_AnswersThatTheAuditIsUnavailable_AndNeverRuns()
    {
        var gated = (AIFunction)ToolGate.Gate([Counting()], new Always(ToolApproval.Refuse), identity: null).Single();

        object? answer = await gated.InvokeAsync(new AIFunctionArguments());

        Assert.Multiple(() =>
        {
            Assert.That(answer?.ToString(), Does.Contain("Audit unavailable. Act was not run"));
            Assert.That(_runs, Is.Zero);
        });
    }

    /// <summary>
    /// A decision the gate doesn't know, such as a number a host's own policy cast by mistake, refuses the tool:
    /// authorization fails closed, never into a run.
    /// </summary>
    [Test]
    public async Task AnUnknownDecision_RefusesTheTool()
    {
        const ToolApproval unknown = (ToolApproval)42;
        var gated = (AIFunction)ToolGate.Gate([Audited()], new Always(unknown), identity: null).Single();

        object? answer = await gated.InvokeAsync(new AIFunctionArguments());

        Assert.Multiple(() =>
        {
            Assert.That(answer?.ToString(), Does.Contain("'Act' was NOT run: this chat may not use it"));
            Assert.That(_runs, Is.Zero);
            Assert.That(_sink.Decisions.Select(line => line.Decided), Is.EqualTo(new[] { DecisionKind.Refused }));
        });
    }

    /// <summary>The policy is asked with the tool's effect, its name and the chat's identity.</summary>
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
