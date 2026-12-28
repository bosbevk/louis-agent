using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LouisAgent.Accounts.Tests.Hosting;

/// <summary>
/// The accounts as a part of the builder's host: their middleware sits before the key check, so a signed-in person
/// is known first, and with no database the host still comes up, with no account route.
/// </summary>
public class AccountsPartTests
{
    private DirectoryInfo _parent = null!;

    /// <summary>Makes the folder a test keeps its workspace and its keys in.</summary>
    [SetUp]
    public void MakeTheParent() => _parent = Directory.CreateTempSubdirectory("accounts-part-test-");

    /// <summary>Takes it away.</summary>
    [TearDown]
    public void RemoveTheParent() => _parent.Delete(recursive: true);

    /// <summary>The accounts read their own section of the host's configuration, as they are named.</summary>
    [Test]
    public void TheAccounts_ReadTheirOwnSection()
    {
        var agent = new LouisAgentBuilder(new ServiceCollection(), new ConfigurationBuilder()
            .AddInMemoryCollection([KeyValuePair.Create<string, string?>("Accounts:CopyTakenBefore", "an-upgrade")])
            .Build());

        agent.Accounts();

        var options = agent.Services.Select(service => service.ImplementationInstance).OfType<AccountsOptions>();
        Assert.That(options.Single().CopyTakenBefore, Is.EqualTo("an-upgrade"));
    }

    /// <summary>The accounts' two parts: their middleware before the key, and their routes.</summary>
    [Test]
    public void TheAccounts_AreKnownBeforeTheKey_AndMapTheirRoutesWithTheRest()
    {
        var app = HostWith(agent => agent.Accounts());

        var stages = app.Services.GetServices<HostPart>().Select(part => part.Stage);

        Assert.That(stages, Is.EqualTo(new[] { HostStage.WhoYouAre, HostStage.Routes }));
    }

    /// <summary>A host with the accounts and no database comes up, and maps no account route.</summary>
    [Test]
    public async Task WithNoDatabase_TheHostRuns_AndHasNoAccountRoute()
    {
        await using var app = HostWith(agent => agent.Accounts());

        app.UseLouisAgent();
        await app.StartAsync();
        var answer = await app.GetTestClient().GetAsync("/account/manage/info");

        Assert.That((int)answer.StatusCode, Is.EqualTo(404));
    }

    /// <summary>The accounts' section is recorded with its options type.</summary>
    [Test]
    public void TheAccountsSection_IsRecorded()
    {
        var agent = new LouisAgentBuilder();

        agent.Accounts();

        Assert.That(Sections.BoundIn(agent.Services),
            Is.EqualTo(new[] { new BoundSection(AccountsOptions.Section, typeof(AccountsOptions)) }));
    }

    /// <summary>
    /// An accounts setting that can't be right stops the host as it starts, naming its key, as every other part's
    /// does: a database address the SQL client can't read, or a provider given half its keys.
    /// </summary>
    [TestCase("SqlUrl", "not a connection string", "Accounts:SqlUrl")]
    [TestCase("Google:ClientId", "an-id", "Accounts:Google")]
    [TestCase("LinkedIn:ClientSecret", "a-secret", "Accounts:LinkedIn")]
    [TestCase("SignInKeysCheckTimeout", "00:00:00", "from 00:00:01 to 00:01:00")]
    [TestCase("MaxPasskeys", "0", "from 1 to 50")]
    [TestCase("SecondStepMaxAge", "00:00:00", "from 00:05:00 to 1.00:00:00")]
    [TestCase("RecoveryMaxAge", "00:00:00", "from 00:05:00 to 1.00:00:00")]
    public void AnAccountsSettingThatCantBeRight_StopsTheStart_NamingIt(string key, string value, string named)
    {
        var app = HostWith(agent => agent.Accounts(), ($"Accounts:{key}", value));

        Assert.That(async () => await app.StartAsync(),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains(named));
    }

    /// <summary>
    /// The accounts ask about the sign-in keys' folder as the user the agent's own settings name: one this machine
    /// doesn't have gives no answer, so the start is refused, naming them.
    /// </summary>
    [Test]
    public async Task TheKeysFolder_IsAskedAboutAsTheAgentsRunner()
    {
        const string runner = "no-such-user-here";
        string keys = Path.Combine(_parent.FullName, "keys");
        var agent = new AgentOptions { WorkspaceRoot = Path.Combine(_parent.FullName, "key") };
        agent.Scripts.RunAs = runner;
        await using var app = HostWithKeysIn(keys, agent);

        Assert.That(() => app.UseLouisAgent(), Throws.InvalidOperationException.With.Message.Contains(runner)
            .And.Message.Contains(keys));
    }

    /// <summary>
    /// A keys' folder in the agent's workspace, or the workspace itself, stops the start, naming both settings, and
    /// no folder is made.
    /// </summary>
    [TestCase("")]
    [TestCase("keys")]
    [TestCase("deep/er/keys")]
    public async Task AKeysFolderInTheWorkspace_StopsTheStart_NamingBothSettings(string under)
    {
        string workspace = Path.Combine(_parent.FullName, "work");
        string keys = Path.GetFullPath(under, workspace);
        await using var app = HostWithKeysIn(keys, new AgentOptions { WorkspaceRoot = workspace });

        Assert.Multiple(() =>
        {
            Assert.That(() => app.UseLouisAgent(), Throws.InvalidOperationException.With.Message
                .Contains($"{keys}, from Accounts:SignInKeysDirectory, lies inside Agent:WorkspaceRoot {workspace}"));
            Assert.That(Directory.Exists(keys), Is.False);
        });
    }

    /// <summary>With no workspace there is nothing to hold the folder against, so the start stops.</summary>
    [Test]
    public async Task WithNoWorkspace_StopsTheStart_NamingItsSetting()
    {
        var agent = new AgentOptions { WorkspaceRoot = " " };
        await using var app = HostWithKeysIn(Path.Combine(_parent.FullName, "keys"), agent);

        Assert.That(() => app.UseLouisAgent(),
            Throws.InvalidOperationException.With.Message.Contains("Agent:WorkspaceRoot is empty"));
    }

    /// <summary>With accounts off there are no keys, so their folder is held against nothing.</summary>
    [Test]
    public async Task WithNoAccounts_AKeysFolderInTheWorkspace_IsNotAskedAbout()
    {
        string keys = Path.Combine(_parent.FullName, "keys");
        await using var app = HostWithKeysIn(keys, new AgentOptions { WorkspaceRoot = _parent.FullName }, sqlUrl: "");

        Assert.That(() => app.UseLouisAgent(), Throws.Nothing);
    }

    /// <summary>
    /// A host with accounts, one product and this keys' folder, whose agent has these settings. Its database is never
    /// reached: a start that gets as far as it fails with another error.
    /// </summary>
    private static WebApplication HostWithKeysIn(string keys, AgentOptions agent,
        string sqlUrl = "Server=tcp:127.0.0.1,1;Connect Timeout=1;Encrypt=false;ConnectRetryCount=0") => HostWith(
        parts =>
        {
            parts.Accounts();
            parts.Services.AddSingleton(agent);
        },
        ("Accounts:SqlUrl", sqlUrl), ("Accounts:SignInKeysDirectory", keys), ("Products:test:Hosts:0", "localhost"));

    /// <summary>A web host on the builder, on a test server, with these settings in its configuration.</summary>
    private static WebApplication HostWith(Action<LouisAgentBuilder> parts,
        params (string Key, string Value)[] settings)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings.Select(s =>
            KeyValuePair.Create<string, string?>(s.Key, s.Value)));
        builder.AddLouisAgent(parts);
        return builder.Build();
    }
}
