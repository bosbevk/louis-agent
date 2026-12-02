using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web.Browsing;
using LouisAgent.Core.Web.Browsing.Chrome;
using LouisAgent.Core.Web.Replay;
using LouisAgent.Core.Sessions.Replay.Store;

namespace LouisAgent.Core.Web.Tests.Browsing;

/// <summary>
/// The process's one browser, built from configuration: none without a usable BROWSER_URL; the Chrome it names with
/// the user agent the setting says and the host's page cap; and a recording browser around it when a store is passed.
/// The store names its folder, not the factory.
/// </summary>
public class WebBrowserFactoryTests
{
    /// <summary>No usable address is no browser, a store or not.</summary>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("not a url")]
    public void WithoutAUsableBrowserUrl_ThereIsNoBrowser_EvenWithAStore(string? url) =>
        Assert.That(WebBrowserFactory.Create(new AgentOptions { BrowserUrl = url }, new WebLimits(),
            new ReplayStore("/data/replay")), Is.Null);

    /// <summary>With no store it is Chrome itself, telling sites what the setting says it is.</summary>
    [Test]
    public void WithoutAStore_ItIsTheChromeItself_WithTheUserAgentTheSettingSays()
    {
        var options = new AgentOptions
        {
            BrowserUrl = "http://puls-browser:9222",
            BrowserUserAgent = "Puls/1.0 (+https://example.test)"
        };

        var browser = WebBrowserFactory.Create(options, new WebLimits());

        Assert.That(browser, Is.TypeOf<ChromeWebBrowser>());
        Assert.That(((ChromeWebBrowser)browser!).UserAgent, Is.EqualTo("Puls/1.0 (+https://example.test)"));
    }

    /// <summary>The Chrome keeps to the host's page cap.</summary>
    [Test]
    public void TheChrome_KeepsToTheHostsPageCap()
    {
        var browser = WebBrowserFactory.Create(new AgentOptions { BrowserUrl = "http://puls-browser:9222" },
            new WebLimits { BrowserPages = 2 });

        Assert.That(((ChromeWebBrowser)browser!).Pages, Is.SameAs(PageGate.For(2)));
    }

    /// <summary>With a store, the same Chrome is recorded.</summary>
    [Test]
    public void WithAStore_ItIsRecordedAroundTheSameChrome()
    {
        var browser = WebBrowserFactory.Create(new AgentOptions { BrowserUrl = "http://puls-browser:9222" },
            new WebLimits(), new ReplayStore("/data/replay"));

        Assert.That(browser, Is.TypeOf<RecordedWebBrowser>());
    }

    /// <summary>A replay folder in the settings alone records nothing: the store, passed in, does.</summary>
    [Test]
    public void AReplayDirectoryWithNoStorePassed_IsStillTheChromeItself()
    {
        var options = new AgentOptions
        {
            BrowserUrl = "http://puls-browser:9222",
            ReplayDirectory = "/data/replay"
        };

        Assert.That(WebBrowserFactory.Create(options, new WebLimits()), Is.TypeOf<ChromeWebBrowser>(),
            "the factory no longer names the folder: the store does");
    }
}
