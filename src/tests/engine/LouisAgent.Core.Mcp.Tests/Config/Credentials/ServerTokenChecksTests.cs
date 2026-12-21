using LouisAgent.Core.Mcp.Config.Credentials;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Tests.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Mcp.Tests.Config.Credentials;

/// <summary>
/// A server marked as carrying a token needs a product's source of tokens and an https address, or the host doesn't
/// start, naming the key; a server that isn't marked never needs either.
/// </summary>
public class ServerTokenChecksTests
{
    /// <summary>The key a person sets to mark the server called <c>gate</c>.</summary>
    private static readonly string Marking = McpServersOptions.KeyOf("gate", nameof(McpServerOptions.CarriesToken));

    /// <summary>A server marked or not, at this address.</summary>
    private static McpServerOptions Server(string? address, bool carriesToken) =>
        new()
        {
            Address = address,
            Tools = ["look"],
            CarriesToken = carriesToken
        };

    /// <summary>The refusals of the token checks for servers by name, with a source or none.</summary>
    private static List<string> Refusals(IServerTokens? tokens, params (string Name, McpServerOptions Server)[] servers)
    {
        var options = new McpServersOptions { Servers = servers.ToDictionary(pair => pair.Name, pair => pair.Server) };
        return new ServerTokenChecks(tokens).Validate(null, options).Failures?.ToList() ?? [];
    }

    /// <summary>A marked server at an https address, with a source registered, starts.</summary>
    [Test]
    public void AMarkedServer_OnHttps_WithASource_Starts() =>
        Assert.That(Refusals(new NoTokens(), ("gate", Server("https://example.com/mcp", true))), Is.Empty);

    /// <summary>A marked server with no source registered is refused, naming its key and what to register.</summary>
    [Test]
    public void AMarkedServer_WithNoSource_IsRefused_NamingItsKey() =>
        Assert.That(Refusals(null, ("gate", Server("https://example.com/mcp", true))),
            Has.One.Contains($"{Marking} is true, but this host registers no IServerTokens"));

    /// <summary>A marked server on plain http is refused, even to this machine and even with a source.</summary>
    [TestCase("http://127.0.0.1:5100/mcp")]
    [TestCase("http://example.com/mcp")]
    public void AMarkedServer_OnPlainHttp_IsRefused_NamingItsKey(string address) =>
        Assert.That(Refusals(new NoTokens(), ("gate", Server(address, true))),
            Has.One.Contains($"{Marking} is true for an address that is plain http"));

    /// <summary>A server that isn't marked never needs a source, whatever its address.</summary>
    [Test]
    public void AServerThatIsNotMarked_NeverNeedsASource() =>
        Assert.That(Refusals(null, ("gate", Server("http://127.0.0.1:5100/mcp", false))), Is.Empty);

    /// <summary>A marked server with no address is left to the address's own check.</summary>
    [Test]
    public void AMarkedServer_WithNoAddress_IsNotToldAsPlainHttp() =>
        Assert.That(Refusals(new NoTokens(), ("gate", Server(null, true))), Is.Empty);

    /// <summary>Every marked server that fails is named at once, and the one that passes isn't.</summary>
    [Test]
    public void EveryMarkedServerThatFails_IsNamedAtOnce()
    {
        List<string> refusals = Refusals(null, ("gate", Server("https://a.example/mcp", true)),
            ("barn", Server("https://b.example/mcp", true)), ("yard", Server("https://c.example/mcp", false)));

        Assert.Multiple(() =>
        {
            Assert.That(refusals, Has.Count.EqualTo(2));
            Assert.That(refusals, Has.One.Contains(Marking));
            Assert.That(refusals,
                Has.One.Contains(McpServersOptions.KeyOf("barn", nameof(McpServerOptions.CarriesToken))));
        });
    }

    /// <summary>
    /// A host that marks a server and registers no source doesn't start, naming the key, and one that registers a
    /// source is told only of the address.
    /// </summary>
    [Test]
    public async Task TheHost_RegistersTheCheck_AndGivesItTheProductsSource()
    {
        await using ServersHost without = Compose(false);
        await using ServersHost with = Compose(true);

        Assert.Multiple(() =>
        {
            Assert.That(async () => await without.Host.StartAsync(), Throws.TypeOf<OptionsValidationException>()
                .With.Message.Contains(Marking).And.Message.Contains("registers no IServerTokens"));
            Assert.That(async () => await with.Host.StartAsync(), Throws.TypeOf<OptionsValidationException>()
                .With.Message.Contains(Marking).And.Message.Contains("plain http")
                .And.Message.Not.Contains("registers no IServerTokens"));
        });
    }

    /// <summary>
    /// A host whose one server is marked, at plain http when it has a source and at https when it hasn't.
    /// </summary>
    private static ServersHost Compose(bool hasSource)
    {
        var servers = new Dictionary<string, McpServerOptions>
        {
            ["gate"] = Server(hasSource ? "http://127.0.0.1:5100/mcp" : "https://example.com/mcp", false)
        };
        return ServersHost.Compose(servers, agent =>
        {
            agent.Configuration[Marking] = "true";
            if (hasSource)
                agent.Services.AddSingleton<IServerTokens, NoTokens>();
        });
    }

    /// <summary>A source that gives no token, since no check here asks it for one.</summary>
    private sealed class NoTokens : IServerTokens
    {
        /// <summary>Gives none.</summary>
        public ValueTask<BearerToken?> TokenForAsync(string server, CancellationToken cancellationToken) =>
            ValueTask.FromResult<BearerToken?>(null);

        /// <summary>Does nothing.</summary>
        public void OnRefused(string server)
        {
        }
    }
}
