using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using NUnit.Framework;

namespace LouisAgent.Testing.Audit;

/// <summary>
/// What every host proves of its audit record, through its own front door: a read leaves its one line, a quiet effect
/// its start and its end, and every line names the caller the host let in and the authority it ran under.
/// </summary>
/// <remarks>
/// Abstract Test Case, on NUnit's abstract fixture: each host's tests derive it once per route and caller, and supply
/// the calls, the lines its own sink kept, and what they should say. A fresh fixture runs each test.
/// </remarks>
/// <seealso href="https://blog.thecodewhisperer.com/permalink/abstract-test-cases-20-years-later">J. B. Rainsberger: abstract test cases</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0144-auditable-tool-execution.md">ADR 0144: auditable tool execution</seealso>
[TestFixture]
[Category(CoverageCategory)]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public abstract class HostAuditContract
{
    /// <summary>The category every host's coverage runs under, which a release runs before it packs.</summary>
    public const string CoverageCategory = "AuditCoverage";

    /// <summary>The read the host is made to call.</summary>
    protected const string Read = nameof(HostAuditTools.LookAtTheDesk);

    /// <summary>The quiet effect the host is made to call.</summary>
    protected const string QuietEffect = nameof(HostAuditTools.TidyTheDesk);

    /// <summary>Every line the host's own sink kept, in the order it was written.</summary>
    protected abstract IReadOnlyList<AuditEvent> Lines { get; }

    /// <summary>The principal every line should name: the caller this route lets in.</summary>
    protected abstract AuditPrincipal ExpectedPrincipal { get; }

    /// <summary>The authority a call nobody was asked about should carry on this route.</summary>
    protected abstract AuditAuthority ExpectedAuthority { get; }

    /// <summary>Has the host's caller make the model call the read, through the host's front door.</summary>
    protected abstract Task CallAReadAsync();

    /// <summary>Has the host's caller make the model call the quiet effect, through the host's front door.</summary>
    protected abstract Task CallAQuietEffectAsync();

    /// <summary>A read leaves one line, its end, saying it ran.</summary>
    [Test]
    public async Task ARead_LeavesOneLine_ItsEnd()
    {
        await CallAReadAsync();

        Assert.That(CallLinesOf(Read).Select(line => (line.Stage, line.Outcome)).ToList(),
            Is.EqualTo(new[] { (AuditStage.Ended, (AuditOutcome?)AuditOutcome.Ran) }));
    }

    /// <summary>A quiet effect leaves two lines, its start before it runs and its end after.</summary>
    [Test]
    public async Task AQuietEffect_LeavesItsStartAndItsEnd()
    {
        await CallAQuietEffectAsync();

        Assert.That(CallLinesOf(QuietEffect).Select(line => line.Stage).ToList(),
            Is.EqualTo(new[] { AuditStage.Started, AuditStage.Ended }));
    }

    /// <summary>Every line names the caller the host let in, and no other.</summary>
    [Test]
    public async Task EveryLine_NamesTheCallerTheHostLetIn()
    {
        await CallAReadAsync();
        await CallAQuietEffectAsync();

        var named = Lines.Select(PrincipalOf).OfType<AuditPrincipal>().ToList();
        Assert.That(named, Is.Not.Empty, "no line names anyone");
        Assert.That(named, Is.All.EqualTo(ExpectedPrincipal));
    }

    /// <summary>Every call nobody was asked about carries the authority the host ran it under.</summary>
    [Test]
    public async Task EveryUnaskedCall_CarriesTheHostsAuthority()
    {
        await CallAReadAsync();
        await CallAQuietEffectAsync();

        var authorities = CallLinesOf(Read).Concat(CallLinesOf(QuietEffect))
            .Select(line => line.Attribution.Authority).ToList();
        Assert.That(authorities, Is.Not.Empty, "no call was written");
        Assert.That(authorities, Is.All.EqualTo(ExpectedAuthority));
    }

    /// <summary>The lines of this tool's calls, in the order they were written.</summary>
    protected IReadOnlyList<AuditEvent.ToolCall> CallLinesOf(string tool) =>
        [.. Lines.OfType<AuditEvent.ToolCall>().Where(line => line.Tool == tool)];

    /// <summary>The decisions about this tool's calls, in the order they were written.</summary>
    protected IReadOnlyList<AuditEvent.Decision> DecisionsAbout(string tool) =>
        [.. Lines.OfType<AuditEvent.Decision>().Where(line => line.Tool == tool)];

    /// <summary>Whom a call's or a decision's line names; a writer's claim names no caller.</summary>
    private static AuditPrincipal? PrincipalOf(AuditEvent line) =>
        line switch
        {
            AuditEvent.ToolCall call => call.Attribution.Principal,
            AuditEvent.Decision decision => decision.Attribution.Principal,
            _ => null,
        };
}
