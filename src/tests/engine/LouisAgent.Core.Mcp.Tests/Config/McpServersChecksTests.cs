using LouisAgent.Core.Mcp.Config;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Mcp.Tests.Config;

/// <summary>
/// The servers' settings are refused as a host starts, every mistake at once, each naming its full key as a person
/// sets it and never holding a server's address; a server with no hash is no mistake here.
/// </summary>
public class McpServersChecksTests
{
    /// <summary>The key of one setting of the server called <c>gate</c>.</summary>
    private static string Gate(string setting) => McpServersOptions.KeyOf("gate", setting);

    /// <summary>A server that passes every check, which each case spoils in one way.</summary>
    private static McpServerOptions Good(Action<McpServerOptions>? spoil = null)
    {
        var server = new McpServerOptions
        {
            Address = "http://127.0.0.1:5100/mcp",
            Tools = ["look", "turn"]
        };
        spoil?.Invoke(server);
        return server;
    }

    /// <summary>The settings of one server called <c>gate</c>.</summary>
    private static McpServersOptions Settings(McpServerOptions server) =>
        new() { Servers = new Dictionary<string, McpServerOptions> { ["gate"] = server } };

    /// <summary>The refusals the checks give for the settings and limits, none when they pass.</summary>
    private static List<string> Refusals(McpServersOptions options, McpServerLimits? limits = null)
    {
        var checks = new McpServersChecks(Options.Create(limits ?? new McpServerLimits()));
        return checks.Validate(null, options).Failures?.ToList() ?? [];
    }

    /// <summary>A server named right, at an address this machine answers, with its tools named, starts.</summary>
    [Test]
    public void AServerNamedRight_WithItsAddressAndTools_Starts() =>
        Assert.That(Refusals(Settings(Good())), Is.Empty);

    /// <summary>No server named is nothing to refuse.</summary>
    [Test]
    public void NoServerNamed_Starts() => Assert.That(Refusals(new McpServersOptions()), Is.Empty);

    /// <summary>A server without a hash makes that server unavailable, not the host.</summary>
    [Test]
    public void AServerWithNoHash_IsNoMistake() =>
        Assert.That(Refusals(Settings(Good(server => server.Hash = null))), Is.Empty);

    /// <summary>A name that isn't lowercase letters, digits and dashes is refused, naming the server's key.</summary>
    [TestCase("Gate")]
    [TestCase("my_server")]
    [TestCase("my server")]
    [TestCase("gâte")]
    public void AServerNamedWrong_IsRefused_NamingItsKey(string name)
    {
        var options = new McpServersOptions { Servers = new Dictionary<string, McpServerOptions> { [name] = Good() } };

        Assert.That(Refusals(options), Has.One.Contains($"{McpServersOptions.KeyOf(name)} isn't a name"));
    }

    /// <summary>A name of lowercase letters, digits and dashes is taken.</summary>
    [TestCase("gate")]
    [TestCase("camera-2")]
    [TestCase("9lives")]
    public void AServerNamedWithLettersDigitsAndDashes_Starts(string name)
    {
        var options = new McpServersOptions { Servers = new Dictionary<string, McpServerOptions> { [name] = Good() } };

        Assert.That(Refusals(options), Is.Empty);
    }

    /// <summary>A missing or blank address is refused, naming its key.</summary>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void AnAddressThatIsMissing_IsRefused_NamingItsKey(string? address) =>
        Assert.That(Refusals(Settings(Good(server => server.Address = address))),
            Has.One.Contains($"{Gate("Address")} isn't set"));

    /// <summary>An address that isn't a whole http or https one is refused, naming its key and not itself.</summary>
    [TestCase("ftp://example.com/mcp")]
    [TestCase("file:///c:/mcp")]
    [TestCase("not an address")]
    [TestCase("/mcp")]
    [TestCase("example.com/mcp")]
    public void AnAddressThatIsNotHttpOrHttps_IsRefused_NamingItsKey(string address)
    {
        List<string> refusals = Refusals(Settings(Good(server => server.Address = address)));

        Assert.Multiple(() =>
        {
            Assert.That(refusals, Has.One.Contains($"{Gate("Address")} isn't an http or https address"));
            Assert.That(string.Concat(refusals), Does.Not.Contain(address));
        });
    }

    /// <summary>
    /// An address with a user or a password is refused, and its message holds neither. It points at the setting that
    /// makes a product's token travel with every request, which is the way a server that asks for a key is reached.
    /// </summary>
    [TestCase("http://user:s3cret@127.0.0.1:5100/mcp")]
    [TestCase("https://user@example.com/mcp")]
    [TestCase("https://:s3cret@example.com/mcp")]
    public void AnAddressWithAUserOrPassword_IsRefused_ButNeverRepeated(string address)
    {
        List<string> refusals = Refusals(Settings(Good(server => server.Address = address)));

        Assert.Multiple(() =>
        {
            Assert.That(refusals, Has.One.Contains($"{Gate("Address")} holds a user or a password"));
            Assert.That(string.Concat(refusals), Does.Contain("CarriesToken").And.Not.Contain("isn't supported yet"));
            Assert.That(string.Concat(refusals), Does.Not.Contain(address).And.Not.Contain("s3cret"));
            Assert.That(string.Concat(refusals), Does.Not.Contain("example.com").And.Not.Contain("user@"));
        });
    }

    /// <summary>Plain http to another machine is refused, a name that only resolves to this machine too.</summary>
    [TestCase("http://example.com/mcp")]
    [TestCase("http://192.168.1.5:5100/mcp")]
    [TestCase("http://10.0.0.1/mcp")]
    [TestCase("http://localhost.example.com/mcp")]
    [TestCase("http://my-box.local/mcp")]
    [TestCase("http://[::ffff:192.168.1.5]/mcp")]
    [TestCase("http://0.0.0.0/mcp")]
    public void PlainHttpToAnotherMachine_IsRefused_NamingItsKey(string address)
    {
        List<string> refusals = Refusals(Settings(Good(server => server.Address = address)));

        Assert.Multiple(() =>
        {
            Assert.That(refusals, Has.One.Contains($"{Gate("Address")} is plain http to another machine"));
            Assert.That(string.Concat(refusals), Does.Not.Contain("192.168").And.Not.Contain("example.com"));
        });
    }

    /// <summary>Plain http is taken to this machine, however its address is written, and https anywhere.</summary>
    [TestCase("http://127.0.0.1:5100/mcp")]
    [TestCase("http://127.5.5.5/mcp")]
    [TestCase("http://localhost/mcp")]
    [TestCase("http://LOCALHOST:5100/mcp")]
    [TestCase("http://localhost./mcp")]
    [TestCase("http://[::1]:5100/mcp")]
    [TestCase("http://[::ffff:127.0.0.1]/mcp")]
    [TestCase("https://example.com/mcp")]
    [TestCase("https://192.168.1.5/mcp")]
    public void PlainHttpToThisMachine_AndHttpsAnywhere_Starts(string address) =>
        Assert.That(Refusals(Settings(Good(server => server.Address = address))), Is.Empty);

    /// <summary>A server with no tools named is refused, naming the key of its tools.</summary>
    [Test]
    public void NoToolsNamed_IsRefused_NamingItsKey() =>
        Assert.That(Refusals(Settings(Good(server => server.Tools = []))),
            Has.One.Contains($"{Gate("Tools")} names no tool"));

    /// <summary>A tool named twice is refused, naming the tool and the key of its second place.</summary>
    [Test]
    public void AToolNamedTwice_IsRefused_NamingItAndItsKey() =>
        Assert.That(Refusals(Settings(Good(server => server.Tools = ["look", "turn", "look"]))),
            Has.One.Contains($"{Gate("Tools:2")} names look again"));

    /// <summary>A blank tool name is refused, naming its key.</summary>
    [Test]
    public void ABlankToolName_IsRefused_NamingItsKey() =>
        Assert.That(Refusals(Settings(Good(server => server.Tools = ["look", " "]))),
            Has.One.Contains($"{Gate("Tools:1")} is blank"));

    /// <summary>A tool whose composed name a provider refuses is refused, naming the key and the name made.</summary>
    [TestCase("look.at")]
    [TestCase("look at")]
    [TestCase("regard\u00e9")]
    public void AToolWhoseNameAProviderRefuses_IsRefused_NamingItsKey(string tool) =>
        Assert.That(Refusals(Settings(Good(server => server.Tools = [tool]))),
            Has.One.Contains($"{Gate("Tools:0")} makes the tool name {ServerToolName.Of("gate", tool)}"));

    /// <summary>A composed name past 64 characters is refused, and one of exactly 64 is taken.</summary>
    [Test]
    public void AComposedNamePast64Characters_IsRefused_And64Starts()
    {
        string longest = new('x', ServerToolName.LongestName - "gate_".Length);

        Assert.Multiple(() =>
        {
            Assert.That(Refusals(Settings(Good(server => server.Tools = [longest]))), Is.Empty);
            Assert.That(Refusals(Settings(Good(server => server.Tools = [longest + "x"]))),
                Has.One.Contains($"{Gate("Tools:0")} makes the tool name"));
        });
    }

    /// <summary>
    /// A tool the settings name read_link is refused when the server reads links, naming its key, since its reader
    /// takes that name; with links off, the name is free.
    /// </summary>
    [Test]
    public void AToolNamedReadLink_IsRefused_OnlyWhenTheServerReadsLinks()
    {
        List<string> reading = Refusals(Settings(Good(server =>
        {
            server.ReadsLinks = true;
            server.Tools = ["look", "read_link"];
        })));
        List<string> notReading = Refusals(Settings(Good(server => server.Tools = ["look", "read_link"])));

        Assert.Multiple(() =>
        {
            Assert.That(reading, Has.One.Contains($"{Gate("Tools:1")} names the tool read_link")
                .And.Contains("gate_read_link"));
            Assert.That(notReading, Is.Empty);
        });
    }

    /// <summary>
    /// A reader whose composed name a provider refuses is refused when links are read, naming its key.
    /// </summary>
    [Test]
    public void AReaderNameAProviderRefuses_IsRefused_NamingTheReadsLinksKey()
    {
        var tooLongForTheReader = new string('a', ServerToolName.LongestName - "_read_link".Length + 1);
        var settings = new McpServersOptions
        {
            Servers = new Dictionary<string, McpServerOptions>
            {
                [tooLongForTheReader] = Good(server => server.ReadsLinks = true)
            }
        };

        string readsLinks = McpServersOptions.KeyOf(tooLongForTheReader, nameof(McpServerOptions.ReadsLinks));

        Assert.That(Refusals(settings), Has.One.Contains($"{readsLinks} makes the tool name"));
    }

    /// <summary>A link limit at zero or below is refused, naming the limit's key.</summary>
    [TestCase(nameof(McpServerLimits.LinksKept))]
    [TestCase(nameof(McpServerLimits.LinksLastFor))]
    public void ALinkLimitAtZeroOrBelow_IsRefused_NamingItsKey(string limit)
    {
        foreach (int amount in new[] { 0, -1 })
        {
            object value = limit == nameof(McpServerLimits.LinksKept) ? amount : TimeSpan.FromMinutes(amount);
            var limits = new McpServerLimits();
            typeof(McpServerLimits).GetProperty(limit)!.SetValue(limits, value);

            Assert.That(Refusals(Settings(Good()), limits),
                Has.One.Contains($"{McpServerLimits.Section}:{limit} is {value}, which is not above zero"),
                $"{limit} at {value}");
        }
    }

    /// <summary>A limit at zero or below is refused, naming the limit's key.</summary>
    [TestCase(nameof(McpServerLimits.ConnectTimeout))]
    [TestCase(nameof(McpServerLimits.CallTimeout))]
    [TestCase(nameof(McpServerLimits.AskAgainEvery))]
    [TestCase(nameof(McpServerLimits.ListAgainEvery))]
    [TestCase(nameof(McpServerLimits.ReplyBytes))]
    public void ALimitAtZeroOrBelow_IsRefused_NamingItsKey(string limit)
    {
        foreach (long seconds in new long[] { 0, -1 })
        {
            object value = limit == nameof(McpServerLimits.ReplyBytes) ? seconds : TimeSpan.FromSeconds(seconds);
            var limits = new McpServerLimits();
            typeof(McpServerLimits).GetProperty(limit)!.SetValue(limits, value);

            Assert.That(Refusals(Settings(Good()), limits),
                Has.One.Contains($"{McpServerLimits.Section}:{limit} is {value}, which is not above zero"),
                $"{limit} at {value}");
        }
    }

    /// <summary>
    /// A time longer than .NET can wait is refused, naming its key, since it would fail every time it was waited for;
    /// the longest one it can wait is taken as a time, though a connect limit that long leaves no call limit longer.
    /// </summary>
    [TestCase(nameof(McpServerLimits.ConnectTimeout))]
    [TestCase(nameof(McpServerLimits.ListTimeout))]
    [TestCase(nameof(McpServerLimits.CallTimeout))]
    [TestCase(nameof(McpServerLimits.AskAgainEvery))]
    [TestCase(nameof(McpServerLimits.ListAgainEvery))]
    public void ATimeTooLongToWait_IsRefused_NamingItsKey(string limit)
    {
        var longest = TimeSpan.FromMilliseconds(int.MaxValue);
        var limits = new McpServerLimits { ListTimeout = longest };
        typeof(McpServerLimits).GetProperty(limit)!.SetValue(limits, longest);
        List<string> atTheEdge = Refusals(Settings(Good()), limits);

        typeof(McpServerLimits).GetProperty(limit)!.SetValue(limits, longest + TimeSpan.FromMilliseconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(atTheEdge, Has.None.Contains("that can be waited for"));
            Assert.That(Refusals(Settings(Good()), limits),
                Has.Some.Contains($"{McpServerLimits.Section}:{limit} is 24.20:31:23.6480000, longer than"));
        });
    }

    /// <summary>A list limit at zero, or shorter than the connect limit, is refused, naming its key.</summary>
    [Test]
    public void AListLimitShorterThanTheConnectLimit_IsRefused_NamingItsKey()
    {
        var shorter = new McpServerLimits
        {
            ConnectTimeout = TimeSpan.FromSeconds(8),
            ListTimeout = TimeSpan.FromSeconds(7)
        };
        var zero = new McpServerLimits { ListTimeout = TimeSpan.Zero };

        Assert.Multiple(() =>
        {
            Assert.That(Refusals(Settings(Good()), shorter),
                Has.One.Contains($"{McpServerLimits.Section}:ListTimeout is 00:00:07, shorter than"));
            Assert.That(Refusals(Settings(Good()), zero),
                Has.Some.Contains($"{McpServerLimits.Section}:ListTimeout is 00:00:00"));
        });
    }

    /// <summary>
    /// A call limit no longer than the connect limit is refused, naming both keys: a call whose connection or token
    /// never came must be told so before the call's own limit runs out.
    /// </summary>
    [TestCase(8)]
    [TestCase(7)]
    public void ACallLimitNoLongerThanTheConnectLimit_IsRefused_NamingBothKeys(int callSeconds)
    {
        var limits = new McpServerLimits
        {
            ConnectTimeout = TimeSpan.FromSeconds(8),
            CallTimeout = TimeSpan.FromSeconds(callSeconds)
        };

        string section = McpServerLimits.Section;
        string told =
            $"{section}:CallTimeout is 00:00:0{callSeconds}, no longer than {section}:ConnectTimeout at 00:00:08";

        Assert.That(Refusals(Settings(Good()), limits), Has.One.Contains(told));
    }

    /// <summary>
    /// A list limit equal to the connect limit, a call limit a second longer than it, and the defaults, start.
    /// </summary>
    [Test]
    public void ALimitAtTheEdge_AndTheDefaults_Start()
    {
        var equal = new McpServerLimits
        {
            ConnectTimeout = TimeSpan.FromSeconds(10),
            ListTimeout = TimeSpan.FromSeconds(10)
        };
        var callJustLonger = new McpServerLimits
        {
            ConnectTimeout = TimeSpan.FromSeconds(8),
            CallTimeout = TimeSpan.FromSeconds(9)
        };

        Assert.Multiple(() =>
        {
            Assert.That(Refusals(Settings(Good()), equal), Is.Empty);
            Assert.That(Refusals(Settings(Good()), callJustLonger), Is.Empty);
            Assert.That(Refusals(Settings(Good())), Is.Empty);
        });
    }

    /// <summary>Every mistake of every server, and of the limits, is reported at once.</summary>
    [Test]
    public void EveryMistake_IsReportedAtOnce_EachNamingItsKey()
    {
        var options = new McpServersOptions
        {
            Servers = new Dictionary<string, McpServerOptions>
            {
                ["Bad"] = new McpServerOptions { Address = "http://example.com/mcp" },
                ["gate"] = Good(server => server.Tools = ["look", "look"]),
            },
        };
        var limits = new McpServerLimits { CallTimeout = TimeSpan.Zero };

        List<string> refusals = Refusals(options, limits);

        Assert.That(refusals, Has.Count.EqualTo(5));
        Assert.Multiple(() =>
        {
            Assert.That(refusals, Has.One.Contains($"{McpServersOptions.KeyOf("Bad")} isn't a name"));
            Assert.That(refusals, Has.One.Contains($"{McpServersOptions.KeyOf("Bad", "Address")} is plain http"));
            Assert.That(refusals, Has.One.Contains($"{McpServersOptions.KeyOf("Bad", "Tools")} names no tool"));
            Assert.That(refusals, Has.One.Contains($"{Gate("Tools:1")} names look again"));
            Assert.That(refusals, Has.One.Contains($"{McpServerLimits.Section}:CallTimeout is"));
        });
    }
}
