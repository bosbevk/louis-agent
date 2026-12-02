using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Abstractions.Web.Choices;
using LouisAgent.Abstractions.Web.Messages;
using LouisAgent.Abstractions.Web.Rendering;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Web.Browsing;
using LouisAgent.Core.Web.Messages;
using LouisAgent.Core.Web.Rendering.Providers;

namespace LouisAgent.Core.Web.Rendering.Setups;

/// <summary>
/// Reads pages through our own headless Chrome. If we don't know where Chrome runs, you get a renderer that tells the
/// model to set `Agent:BrowserUrl`.
/// </summary>
/// <remarks>
/// Strategy, with a Null Object. Each renderer knows for itself whether it's set up and how to build itself, so "is it
/// ready?" and "build it" can't drift apart, and a new renderer is one new class instead of another case in two
/// switches. When Chrome isn't set up it hands back a renderer that explains what's missing, so nothing has to check
/// for null and the model still gets a useful answer.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0038-the-browser-says-what-it-is.md">ADR 0038: the browser says what it is</seealso>
internal sealed class ChromeSetup : IPageRendererSetup
{
    /// <summary>This is the Chrome one.</summary>
    public PageRendererKind Kind => PageRendererKind.Chrome;

    /// <summary>We can only use Chrome if we know where it runs.</summary>
    public bool IsReady(AgentOptions options) => AddressOf(options) is not null;

    /// <summary>
    /// Builds the Chrome renderer on the browser it's given, or on its own one that keeps to the host's limits; or
    /// the one that says to set the browser's address.
    /// </summary>
    public IPageRenderer Create(AgentOptions options, WebLimits limits, HttpClient? http, IWebBrowser? browser)
    {
        if (AddressOf(options) is not { } address)
            return new UnavailablePageRenderer(MessageText.Format(WebToolMessage.BrowserNotConfigured));

        var chrome = browser ?? new ChromeWebBrowser(address, limits, userAgent: options.BrowserUserAgent);
        return new ChromePageRenderer(chrome);
    }

    /// <summary>Reads the browser's address, or nothing if it isn't a real URL.</summary>
    private static Uri? AddressOf(AgentOptions options) =>
        Uri.TryCreate(options.BrowserUrl?.Trim(), UriKind.Absolute, out var url) ? url : null;
}
