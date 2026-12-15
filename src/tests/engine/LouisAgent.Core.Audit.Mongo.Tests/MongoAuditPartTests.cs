using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Core.Audit.Mongo.Tests;

/// <summary>
/// <c>MongoAudit()</c> composes the one opener the setting <c>mongo</c> picks, on the builder, and a host built as a
/// program builds it stops on settings the checks refuse before the store is opened, never repeating the address.
/// </summary>
public class MongoAuditPartTests
{
    /// <summary>A password with a slash in it, which the driver can't read unescaped; its start is looked for.</summary>
    private const string SlashPassword = "Zm9v/YmFy+cXV4==";

    /// <summary>Puts the logging back, since a host configures it for the process.</summary>
    [TearDown]
    public void PutTheLoggingBack() => AgentLogging.Configure(null);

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

    /// <summary>
    /// An address the driver can't read stops the host as it is built, naming the key, and no message of the refusal
    /// or of anything beneath it holds the password.
    /// </summary>
    [Test]
    public void AHost_WithAnUnreadableUrl_Stops_NamingTheKey_AndNeverThePassword()
    {
        var refused = Assert.Catch(() =>
            BuildTheHost(("AuditMongo:Url", $"mongodb://audit_writer:{SlashPassword}@db.example:10260/audit")))!;

        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain("AuditMongo:Url"));
            Assert.That(MessagesOf(refused), Has.None.Contains("Zm9v"));
        });
    }

    /// <summary>A missing address stops the host as it is built, naming the key.</summary>
    [Test]
    public void AHost_WithNoUrl_Stops_NamingTheKey() =>
        Assert.That(() => BuildTheHost(), Throws.Exception.With.Message.Contains("AuditMongo:Url isn't set"));

    /// <summary>
    /// A host as a program composes it, the part on the builder and the store at <c>mongo</c>, with these settings
    /// besides, built through <see cref="AgentHost"/>.
    /// </summary>
    private static void BuildTheHost(params (string Key, string Value)[] settings)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([
                KeyValuePair.Create<string, string?>("Agent:AuditStore", "mongo"),
                .. settings.Select(setting => KeyValuePair.Create<string, string?>(setting.Key, setting.Value))
            ])
            .Build();
        var agent = new LouisAgentBuilder(new ServiceCollection(), configuration).MongoAudit();
        AgentHost.BuildToolHost(AgentCatalog.CoreOnly, CoreSettingsBinding.From(configuration), agent.BuildServices());
    }

    /// <summary>The refusal's message and the message of every exception beneath it.</summary>
    private static List<string> MessagesOf(Exception refused)
    {
        List<string> messages = [];
        for (Exception? each = refused; each is not null; each = each.InnerException) messages.Add(each.Message);
        return messages;
    }
}
