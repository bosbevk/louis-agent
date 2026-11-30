using LouisAgent.Composition.Words;
using LouisAgent.Web.Framework.Content.Now;
using LouisAgent.Web.Framework.Content.Now.Parts;
using LouisAgent.Web.Framework.Reading;
using LouisAgent.Web.Now;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Framework.Pages.Decide;

/// <summary>
/// What we are building, at <c>/now</c>: the work we are busy with, what landed day by day and where it's going, as
/// the site's host last read it from GitHub, with when that was. When the host has no report, the page says GitHub
/// couldn't be reached.
/// </summary>
/// <remarks>
/// The page shows what it fetched and keeps no copy of its own (ADR 0042). It asks once, as it opens; the host keeps
/// the report fresh, so a visitor who comes back reads a newer one. Drawn on the server, where there is no address to
/// ask, it shows its heading and that it is reading, and the browser's app fills it in.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0042-the-web-shows-the-live-results.md">ADR 0042: the web shows the live results</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
public partial class NowPage
{
    /// <summary>The page's services, where the browser's client is when there is one.</summary>
    [Inject] private IServiceProvider Services { get; set; } = null!;

    /// <summary>The report the host gave, or none yet.</summary>
    private NowReport? _report;

    /// <summary>Whether the host has answered, with a report or without one.</summary>
    private bool _answered;

    /// <summary>The page's words.</summary>
    private static PartWords<NowPagePart, string> Words => NowPageWords.Words;

    /// <summary>The host answered, and had no report to give.</summary>
    private bool Unreachable => _answered && _report is null;

    /// <summary>Asks the host for the report, when there is a host to ask.</summary>
    protected override async Task OnInitializedAsync()
    {
        var api = NowApi.For(Services);
        if (!api.CanAsk) return;

        _report = await api.ReadAsync();
        _answered = true;
    }

    /// <summary>When the report was read, in the visitor's own time.</summary>
    private static string ReadLineOf(NowReport report) => NowPageWords.SayReadAt(report.ReadAt, TimeZoneInfo.Local);
}
