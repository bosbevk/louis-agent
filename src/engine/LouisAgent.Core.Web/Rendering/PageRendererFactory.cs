using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Abstractions.Web.Rendering;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web.Abstractions.Choices;
using LouisAgent.Core.Web.Abstractions.Messages;
using LouisAgent.Core.Web.Abstractions.Rendering;
using LouisAgent.Core.Web.Rendering.Setups;

namespace LouisAgent.Core.Web.Rendering;

/// <summary>
/// Picks the page renderer you configured, or else the first one that's set up: our own Chrome, then Tavily's Extract.
/// A missing setting never stops start-up; a call just tells the model what to set.
/// </summary>
/// <remarks>
/// Strategy, with a Null Object. The renderers are a list of setups instead of a switch on the name, so adding a
/// renderer is one new class. A renderer that isn't set up gives one that explains what's missing, so nothing has to
/// check for null.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public static class PageRendererFactory
{
    /// <summary>The renderers, in the order we fall back to them.</summary>
    internal static IReadOnlyList<IPageRendererSetup> Setups { get; } = [new ChromeSetup(), new TavilyRenderSetup()];

    /// <summary>Which renderer these settings pick: the one named, or else the first that's set up.</summary>
    public static PageRendererKind? Resolve(AgentOptions options) => Pick(options)?.Kind;

    /// <summary>Whether the renderer these settings pick is actually set up.</summary>
    public static bool IsReady(AgentOptions options) => Pick(options)?.IsReady(options) ?? false;

    /// <summary>
    /// The renderer you named, set up or not; with none named, the first that is set up, and nothing if none is.
    /// </summary>
    private static IPageRendererSetup? Pick(AgentOptions options) => options.PageRenderer is { } named
        ? Setups.Single(setup => setup.Kind == named)
        : Setups.FirstOrDefault(setup => setup.IsReady(options));

    /// <summary>
    /// The renderer these settings pick. If it isn't set up, or nothing is, you get one that tells the model what to
    /// set.
    /// </summary>
    /// <param name="limits">The host's web limits, which a browser Chrome builds for itself keeps to.</param>
    /// <param name="browser">
    /// The process's one guarded browser, so a recorded run holds every page the shops read too. Chrome builds its own
    /// only if none is given.
    /// </param>
    public static IPageRenderer Create(AgentOptions options, WebLimits limits, HttpClient? http = null,
        IWebBrowser? browser = null) =>
        Pick(options) is { } setup
            ? setup.Create(options, limits, http, browser)
            : new UnavailablePageRenderer(MessageText.Format(WebToolMessage.RenderNotConfigured));
}
