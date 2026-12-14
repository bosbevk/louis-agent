using System.ComponentModel;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Core.Config;

namespace LouisAgent.Core.Tests.Guardrails.Auth;

/// <summary>
/// A host that serves the agent's tools over the network fails closed: what start-up does with its Auth setting and
/// the key, and the key check per request, all without a web host. How the setting is read is the choice converter's.
/// </summary>
public class HostAuthTests
{
    /// <summary>Blank is required, and only off, in any case, opens.</summary>
    [TestCase("", AuthMode.Required)]
    [TestCase("required", AuthMode.Required)]
    [TestCase("REQUIRED", AuthMode.Required)]
    [TestCase(" Off ", AuthMode.Off)]
    public void TheSetting_IsRequiredUnlessOffIsSaid(string setting, AuthMode expected) =>
        Assert.That(TypeDescriptor.GetConverter(typeof(AuthMode)).ConvertFromInvariantString(setting),
            Is.EqualTo(expected));

    /// <summary>A number or a word no mode has is refused, so <c>1</c> never opens a host.</summary>
    [TestCase("1")]
    [TestCase("sometimes")]
    public void ANumberOrAnUnknownWord_IsRefused(string setting) =>
        Assert.That(() => TypeDescriptor.GetConverter(typeof(AuthMode)).ConvertFromInvariantString(setting),
            Throws.TypeOf<FormatException>());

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
        Assert.That(HostAuth.AtStartup(AuthMode.Required, key, lastingHashKey: false),
            Is.EqualTo(HostAuthDecision.Start));
        Assert.That(HostAuth.AtStartup(AuthMode.Off, key, lastingHashKey: false), Is.EqualTo(HostAuthDecision.Start),
            "off never opens a host that has a key");
    }

    /// <summary>
    /// No key stops the start unless off is said; off never silences a key that is set; and an open start is refused
    /// while a lasting hash key is set, since the values of a caller it names no one would hash under that key.
    /// </summary>
    [TestCase(AuthMode.Required, null, false, HostAuthDecision.Refuse)]
    [TestCase(AuthMode.Required, "  ", false, HostAuthDecision.Refuse)]
    [TestCase(AuthMode.Required, null, true, HostAuthDecision.Refuse)]
    [TestCase(AuthMode.Off, null, false, HostAuthDecision.StartOpen)]
    [TestCase(AuthMode.Off, null, true, HostAuthDecision.RefuseOpenWithLastingHashKey)]
    [TestCase(AuthMode.Off, "  ", true, HostAuthDecision.RefuseOpenWithLastingHashKey)]
    [TestCase(AuthMode.Required, "k", false, HostAuthDecision.Start)]
    [TestCase(AuthMode.Required, "k", true, HostAuthDecision.Start)]
    [TestCase(AuthMode.Off, "k", false, HostAuthDecision.Start)]
    [TestCase(AuthMode.Off, "k", true, HostAuthDecision.Start)]
    public void AtStartup_RefusesWithoutAKey_UnlessOffIsSaid(AuthMode mode, string? key, bool lastingHashKey,
        HostAuthDecision expected) =>
        Assert.That(HostAuth.AtStartup(mode, key, lastingHashKey), Is.EqualTo(expected));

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
