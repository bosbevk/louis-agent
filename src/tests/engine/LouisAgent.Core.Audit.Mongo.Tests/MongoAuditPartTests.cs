using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Core.Audit.Mongo.Tests;

/// <summary><c>MongoAudit()</c> composes the one opener the setting <c>mongo</c> picks, on the builder.</summary>
public class MongoAuditPartTests
{
    /// <summary>The builder's services hold one opener, for the <c>mongo</c> kind.</summary>
    [Test]
    public void MongoAudit_ComposesOneOpener_ForTheMongoKind()
    {
        HostServices services = new LouisAgentBuilder().MongoAudit().BuildServices();

        Assert.That(services.AuditStores!.Select(opener => opener.Kind), Is.EqualTo(new[] { AuditStoreKind.Mongo }));
    }

    /// <summary>The builder it was called on is the one it gives back, so calls chain.</summary>
    [Test]
    public void MongoAudit_GivesTheSameBuilderBack()
    {
        var agent = new LouisAgentBuilder();

        Assert.That(agent.MongoAudit(), Is.SameAs(agent));
    }
}
