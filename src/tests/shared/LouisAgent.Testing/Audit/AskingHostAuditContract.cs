using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using NUnit.Framework;

namespace LouisAgent.Testing.Audit;

/// <summary>
/// What a route whose caller can answer proves beyond every host's promise: an ask leaves its <c>asked</c> line, the
/// answer its line naming who answered, and an approved call names the request whose answer let it run.
/// </summary>
/// <remarks>
/// Abstract Test Case, deriving <see cref="HostAuditContract"/>: a host's fixture supplies the ask and its answer as
/// one step, since a console or an editor's card answers while the turn runs.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0144-auditable-tool-execution.md">ADR 0144: auditable tool execution</seealso>
public abstract class AskingHostAuditContract : HostAuditContract
{
    /// <summary>The destructive effect the host's policy asks about.</summary>
    protected const string AskedEffect = nameof(HostAuditTools.ClearTheDesk);

    /// <summary>The principal the answer's line should name: the caller, unless this route's answerer differs.</summary>
    protected virtual AuditPrincipal ExpectedAnswerer => ExpectedPrincipal;

    /// <summary>
    /// Has the host's caller make the model call the destructive effect, and answers the ask it brings, approving or
    /// rejecting it, through the host's own way of answering.
    /// </summary>
    protected abstract Task CallAnAskedEffectAsync(bool approve);

    /// <summary>An asked effect leaves one <c>asked</c> line, naming its request and the caller.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AnAskedEffect_LeavesItsAskedLine_NamingTheCaller(bool approve)
    {
        await CallAnAskedEffectAsync(approve);

        var asked = AskedLines();
        Assert.That(asked.Select(line => (line.Request is not null, line.Attribution.Principal)).ToList(),
            Is.EqualTo(new[] { (true, ExpectedPrincipal) }));
    }

    /// <summary>The answer leaves its line, naming its request, who answered, and that the answer decided it.</summary>
    [TestCase(true, DecisionKind.Approved)]
    [TestCase(false, DecisionKind.Rejected)]
    public async Task TheAnswer_LeavesItsLine_NamingTheAnswerer(bool approve, DecisionKind decided)
    {
        await CallAnAskedEffectAsync(approve);

        string request = AskedRequest();
        var answers = DecisionsAbout(AskedEffect).Where(line => line.Decided != DecisionKind.Asked);
        Assert.That(answers.Select(line => (line.Decided, line.Request, line.Attribution.Principal,
                line.Attribution.Authority)).ToList(),
            Is.EqualTo(new[] { (decided, (string?)request, ExpectedAnswerer, AuditAuthority.OfAnswer(request)) }));
    }

    /// <summary>An approved call's start and end name the request whose answer let it run, and the caller.</summary>
    [Test]
    public async Task AnApprovedCall_NamesItsRequest()
    {
        await CallAnAskedEffectAsync(approve: true);

        var letIt = AuditAuthority.OfAnswer(AskedRequest());
        Assert.That(CallLinesOf(AskedEffect).Select(line =>
                (line.Stage, line.Attribution.Principal, line.Attribution.Authority)).ToList(),
            Is.EqualTo(new[]
            {
                (AuditStage.Started, ExpectedPrincipal, letIt), (AuditStage.Ended, ExpectedPrincipal, letIt)
            }));
    }

    /// <summary>The <c>asked</c> lines about the destructive effect.</summary>
    private List<AuditEvent.Decision> AskedLines() =>
        [.. DecisionsAbout(AskedEffect).Where(line => line.Decided == DecisionKind.Asked)];

    /// <summary>The request the one <c>asked</c> line names; the test fails when there is no such line.</summary>
    private string AskedRequest()
    {
        string? request = AskedLines().SingleOrDefault()?.Request;
        Assert.That(request, Is.Not.Null, "no asked line names a request");
        return request!;
    }
}
