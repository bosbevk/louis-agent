namespace LouisAgent.Site.Tests.Deploy;

/// <summary>
/// Both Azure apps turn on ASP.NET Core's own switch for the headers the proxy in front of them adds. Without it a
/// sign-in sends the person back to an http address Google refuses, and every visitor shares one day's cap of chats.
/// </summary>
/// <remarks>Plain string checks on the file's lines, no regex (ADR 0057).</remarks>
public class ForwardedHeadersTests
{
    /// <summary>The app's yaml sets the switch, and sets it on.</summary>
    [TestCase("louis-agent-app.yaml")]
    [TestCase("louis-agent-framework-app.yaml")]
    public void TheApp_ReadsTheForwardedScheme(string yaml)
    {
        var lines = File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, "src/site/deploy/azure", yaml))
            .Select(line => line.Trim()).ToList();
        int name = lines.IndexOf("- name: ASPNETCORE_FORWARDEDHEADERS_ENABLED");

        Assert.That(name, Is.GreaterThanOrEqualTo(0), "the switch is missing");
        Assert.That(lines[name + 1], Is.EqualTo("value: 'true'"));
    }
}
