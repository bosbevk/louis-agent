using LouisAgent.Mcp.Transport;

namespace LouisAgent.Mcp.Tests.Transport;

/// <summary>
/// <c>Mcp:Transport</c> as an enum, parsed once where it enters: unset is stdio, the way a local client starts the
/// server; a value that names nothing stops start-up instead of falling back to stdio without a word. It is read ahead
/// of the host from the same sources, in the same order, as the host's own configuration.
/// </summary>
[NonParallelizable]
public class McpTransportSettingTests
{
    /// <summary>The environment's name for the setting.</summary>
    private const string EnvironmentName = "Mcp__Transport";

    private string? _machines;

    /// <summary>Keeps the machine's own setting, and clears it so it can't decide a test.</summary>
    [SetUp]
    public void ClearTheMachines()
    {
        _machines = Environment.GetEnvironmentVariable(EnvironmentName);
        Environment.SetEnvironmentVariable(EnvironmentName, null);
    }

    /// <summary>Puts the machine's setting back.</summary>
    [TearDown]
    public void PutTheMachinesBack() => Environment.SetEnvironmentVariable(EnvironmentName, _machines);

    /// <summary>Unset or blank is stdio; stdio and http are read in any case.</summary>
    [TestCase(null, McpTransport.Stdio)]
    [TestCase("", McpTransport.Stdio)]
    [TestCase("   ", McpTransport.Stdio)]
    [TestCase("stdio", McpTransport.Stdio)]
    [TestCase("http", McpTransport.Http)]
    [TestCase(" HTTP ", McpTransport.Http)]
    public void TheTransport_IsStdioUnlessHttpIsSaid(string? setting, McpTransport expected) =>
        Assert.That(McpTransportSetting.Parse(setting), Is.EqualTo(expected));

    /// <summary>A value that names nothing stops the start, naming the setting, the value and what it may be.</summary>
    [TestCase("https")]
    [TestCase("1")]
    public void AnUnknownTransport_NamesTheSettingAndItsValues(string setting)
    {
        var error = Assert.Throws<ArgumentException>(() => McpTransportSetting.Parse(setting))!;

        Assert.That(error.Message,
            Does.Contain("Mcp:Transport").And.Contain(setting).And.Contain("stdio").And.Contain("http"));
    }

    /// <summary>Read ahead with nothing set, the transport is stdio; on the command line, what it names.</summary>
    [TestCase(new string[0], McpTransport.Stdio)]
    [TestCase(new[] { "--Mcp:Transport=stdio" }, McpTransport.Stdio)]
    [TestCase(new[] { "--Mcp:Transport=http" }, McpTransport.Http)]
    public void ReadAhead_TheCommandLineNamesIt(string[] args, McpTransport expected) =>
        Assert.That(McpTransportSetting.From(args), Is.EqualTo(expected));

    /// <summary>Read ahead, the environment's <c>Mcp__Transport</c> names it too.</summary>
    [Test]
    public void ReadAhead_TheEnvironmentNamesIt()
    {
        Environment.SetEnvironmentVariable(EnvironmentName, "http");

        Assert.That(McpTransportSetting.From([]), Is.EqualTo(McpTransport.Http));
    }

    /// <summary>Where the environment and the command line disagree, the command line wins, as in the host.</summary>
    [Test]
    public void ReadAhead_TheCommandLineBeatsTheEnvironment()
    {
        Environment.SetEnvironmentVariable(EnvironmentName, "stdio");

        Assert.That(McpTransportSetting.From(["--Mcp:Transport=http"]), Is.EqualTo(McpTransport.Http));
    }

    /// <summary>Read ahead, a value that names nothing stops the start, naming the setting.</summary>
    [Test]
    public void ReadAhead_AnUnknownTransport_StopsTheStart() =>
        Assert.That(() => McpTransportSetting.From(["--Mcp:Transport=carrier-pigeon"]),
            Throws.ArgumentException.With.Message.Contains("Mcp:Transport"));
}
