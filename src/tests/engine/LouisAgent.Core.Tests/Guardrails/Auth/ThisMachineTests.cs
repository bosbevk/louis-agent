using LouisAgent.Core.Guardrails.Auth;

namespace LouisAgent.Core.Tests.Guardrails.Auth;

/// <summary>
/// What counts as this machine, in the name a request was made to and in the origin of the page that made it:
/// <c>localhost</c> or a loopback address, and no name that only looks like one.
/// </summary>
public class ThisMachineTests
{
    /// <summary>The name <c>localhost</c>, in any case, and a loopback address, in brackets too.</summary>
    [TestCase("localhost")]
    [TestCase("LocalHost")]
    [TestCase("127.0.0.1")]
    [TestCase("[::1]")]
    public void LocalhostOrALoopbackAddress_IsThisMachinesHost(string host) =>
        Assert.That(ThisMachine.IsHost(host), Is.True);

    /// <summary>
    /// Another site's name, one that only starts like this machine's, a name a network could give to another machine,
    /// an address others reach, a container's name, and none at all.
    /// </summary>
    [TestCase("evil.example")]
    [TestCase("localhost.evil.example")]
    [TestCase("127.0.0.1.evil.example")]
    [TestCase("loopback")]
    [TestCase("0.0.0.0")]
    [TestCase("192.168.1.5")]
    [TestCase("api")]
    [TestCase("")]
    [TestCase(null)]
    public void AnyOtherName_IsNotThisMachinesHost(string? host) =>
        Assert.That(ThisMachine.IsHost(host), Is.False);

    /// <summary>A web page this machine served, on any port.</summary>
    [TestCase("http://localhost:6274")]
    [TestCase("http://127.0.0.1:5090")]
    [TestCase("http://[::1]:5090")]
    [TestCase("https://localhost")]
    public void APageThisMachineServed_IsItsOrigin(string origin) =>
        Assert.That(ThisMachine.IsOrigin(origin), Is.True);

    /// <summary>
    /// Another site's page, one whose name only starts like this machine's, a name a network could give to another
    /// machine, a page that isn't on the web, and none at all.
    /// </summary>
    [TestCase("http://evil.example")]
    [TestCase("http://loopback")]
    [TestCase("http://loopback:8000")]
    [TestCase("null")]
    [TestCase("http://localhost.evil.example")]
    [TestCase("http://127.0.0.1.evil.example")]
    [TestCase("file:///c:/page.html")]
    [TestCase("vscode-webview://abc")]
    [TestCase("")]
    [TestCase(null)]
    public void AnyOtherPage_IsNotThisMachinesOrigin(string? origin) =>
        Assert.That(ThisMachine.IsOrigin(origin), Is.False);

    /// <summary>A caller that sends no <c>Origin</c> is no web page, and one page of this machine is its own.</summary>
    [TestCase]
    [TestCase("http://localhost:6274")]
    public void NoOrigin_OrOneOfThisMachine_IsAllowed(params string[] origins) =>
        Assert.That(ThisMachine.AllowsOrigins(origins), Is.True);

    /// <summary>Another site's page is refused, and so is more than one origin, whatever each names.</summary>
    [TestCase("http://evil.example")]
    [TestCase("")]
    [TestCase("http://localhost:6274", "http://evil.example")]
    [TestCase("http://localhost:6274", "http://localhost:6274")]
    public void AnotherSitesOrigin_OrMoreThanOne_IsRefused(params string[] origins) =>
        Assert.That(ThisMachine.AllowsOrigins(origins), Is.False);

    /// <summary>
    /// An address loaded with no <c>Origin</c> is refused when the browser says another site's page loads it, in any
    /// case and beside any other value.
    /// </summary>
    [TestCase("cross-site")]
    [TestCase("Cross-Site")]
    [TestCase("none", "cross-site")]
    public void ALoadFromAnotherSite_IsRefused(params string[] fetchSites) =>
        Assert.That(ThisMachine.AllowsLoad([], fetchSites), Is.False);

    /// <summary>One the browser doesn't place on another site, or says nothing of, is allowed.</summary>
    [TestCase]
    [TestCase("none")]
    [TestCase("same-origin")]
    [TestCase("same-site")]
    [TestCase("somewhere-else")]
    public void ALoadNotShownToBeFromAnotherSite_IsAllowed(params string[] fetchSites) =>
        Assert.That(ThisMachine.AllowsLoad([], fetchSites), Is.True);

    /// <summary>A request that names its origin is judged by that, however far away the browser says it is.</summary>
    [Test]
    public void ARequestThatNamesItsOrigin_IsNotALoad() =>
        Assert.That(ThisMachine.AllowsLoad(["http://localhost:3000"], ["cross-site"]), Is.True);
}
