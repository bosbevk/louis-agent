using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Core.Config;

namespace LouisAgent.Core.Tests.Guardrails.Auth;

/// <summary>
/// A host that serves the agent's tools over the network fails closed: what its Auth setting means, what start-up
/// does with it and the key, and the key check per request, all without a web host.
/// </summary>
public class HostAuthTests
{
    /// <summary>Unset or blank is required; only off, in any case, opens.</summary>
    [TestCase(null, AuthMode.Required)]
    [TestCase("", AuthMode.Required)]
    [TestCase("   ", AuthMode.Required)]
    [TestCase("required", AuthMode.Required)]
    [TestCase("REQUIRED", AuthMode.Required)]
    [TestCase("off", AuthMode.Off)]
    [TestCase(" Off ", AuthMode.Off)]
    public void TheMode_IsRequiredUnlessOffIsSaid(string? setting, AuthMode expected) =>
        Assert.That(HostAuth.Mode(setting), Is.EqualTo(expected));

    /// <summary>A word no mode has, or a number, is refused with the setting and the modes there are.</summary>
    [TestCase("sometimes")]
    [TestCase("1")]
    public void AnUnknownMode_NamesTheSettingAndItsValues(string setting)
    {
        var error = Assert.Throws<ArgumentException>(() => HostAuth.Mode(setting))!;
        Assert.That(error.Message,
            Does.Contain("Auth").And.Contain(setting).And.Contain("required").And.Contain("off"));
    }

    /// <summary>
    /// A blank key is no key, so the next one still counts: <c>??</c> alone falls back only from null, which would
    /// leave a host open with a key set.
    /// </summary>
    [TestCase(new[] { "mcp", "agent" }, "mcp")]
    [TestCase(new[] { "", "agent" }, "agent")]
    [TestCase(new[] { "   ", "agent" }, "agent")]
    [TestCase(new[] { null, "agent" }, "agent")]
    [TestCase(new[] { " k " }, "k")]
    [TestCase(new string?[] { "", null }, null)]
    [TestCase(new string?[] { }, null)]
    public void TheKey_IsTheFirstNonBlankOne_Trimmed(string?[] candidates, string? expected) =>
        Assert.That(HostAuth.Key(candidates), Is.EqualTo(expected));

    /// <summary>A blank first key falls back to the next, and start-up checks that one.</summary>
    [Test]
    public void ABlankPreferredKey_FallsBackToTheOther_SoStartupStillChecksIt()
    {
        string? key = HostAuth.Key("", "agent");
        Assert.That(HostAuth.AtStartup(AuthMode.Required, key), Is.EqualTo(HostAuthDecision.Start));
        Assert.That(HostAuth.AtStartup(AuthMode.Off, key), Is.EqualTo(HostAuthDecision.Start),
            "off never opens a host that has a key");
    }

    /// <summary>No key stops the start unless off is said; off never silences a key that is set.</summary>
    [TestCase(AuthMode.Required, null, HostAuthDecision.Refuse)]
    [TestCase(AuthMode.Required, "  ", HostAuthDecision.Refuse)]
    [TestCase(AuthMode.Off, null, HostAuthDecision.StartOpen)]
    [TestCase(AuthMode.Required, "k", HostAuthDecision.Start)]
    [TestCase(AuthMode.Off, "k", HostAuthDecision.Start)]
    public void AtStartup_RefusesWithoutAKey_UnlessOffIsSaid(AuthMode mode, string? key, HostAuthDecision expected) =>
        Assert.That(HostAuth.AtStartup(mode, key), Is.EqualTo(expected));

    /// <summary>
    /// x-api-key first, then a bearer token; a bare key in Authorization still passes, but the word "Bearer" anywhere
    /// else is part of a wrong key.
    /// </summary>
    [TestCase("k", null, true)]
    [TestCase(null, "Bearer k", true)]
    [TestCase(null, "bearer k", true)]
    [TestCase("wrong", null, false)]
    [TestCase("", null, false)]
    [TestCase(null, null, false)]
    [TestCase("k2", null, false)]
    [TestCase(null, "Bearer k2", false)]
    [TestCase("k", "Bearer wrong", true)]
    [TestCase("wrong", "Bearer k", false)]
    [TestCase(null, "k", true)]
    [TestCase(null, "Basic k", false)]
    [TestCase(null, "kBearer ", false)]
    public void HasKey_ReadsXApiKeyThenBearer_AndComparesWhole(string? apiKeyHeader, string? authorization,
        bool expected) =>
        Assert.That(HostAuth.HasKey(apiKeyHeader, authorization, expected: "k"), Is.EqualTo(expected));

    /// <summary>
    /// A signed-in person counts in place of the key only on a call the browser app made itself, which the header
    /// says; a cross-site form carries the cookie but can't add the header.
    /// </summary>
    [TestCase(true, "LouisAgent.Web", true)]
    [TestCase(true, " louisagent.web ", true)]
    [TestCase(true, null, false)]
    [TestCase(true, "", false)]
    [TestCase(true, "XMLHttpRequest", false)]
    [TestCase(false, "LouisAgent.Web", false)]
    [TestCase(false, null, false)]
    public void IsSignedIn_NeedsTheCookieAndTheHeader(bool authenticated, string? requestedWith, bool expected) =>
        Assert.That(HostAuth.IsSignedIn(authenticated, requestedWith), Is.EqualTo(expected));
}
