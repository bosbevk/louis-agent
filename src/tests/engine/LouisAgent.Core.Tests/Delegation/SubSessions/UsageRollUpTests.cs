using LouisAgent.Core.Delegation.SubSessions;
using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Core.Tests.Delegation.SubSessions;

/// <summary>A sub-session's usage reaches the parent's ledger as one row that says what the parent's turn was for.</summary>
public class UsageRollUpTests
{
    /// <summary>The roll-up row carries the cause of the turn that asked, as a request's own row does.</summary>
    [Test]
    public void TheRow_CarriesTheCauseOfTheTurnThatAsked()
    {
        var sink = new ListUsageSink();
        var rollUp = new UsageRollUp(sink, TimeProvider.System);
        var usage = new SubSessionUsage(100, 0, 0, 20, 2, 0.01m, "USD");

        using (UsageScope.Begin(host: "api", session: "s-9", tags: new UsageTags(null, null, null, Cause: "nightly")))
            rollUp.Record(UsageScope.Current, "model-x", usage, TimeSpan.FromSeconds(1));

        Assert.That(sink.Records.Single().Cause, Is.EqualTo("nightly"));
    }
}
