using LouisAgent.Abstractions.Words;
using LouisAgent.Web.Controls.Now.Parts;
using LouisAgent.Web.Now;
using LouisAgent.Web.Now.Reading;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Now;

/// <summary>
/// The body of a /now page: it asks the site's host for the now report and draws it on the board, with when it was
/// read in the visitor's own time and each of the board's parts at its own address. While it waits it shows the
/// board's outline, and when the host has no report it says that instead and shows the page's links to the records.
/// The page gives the words, the links and, if it likes, the board's words.
/// </summary>
/// <remarks>
/// Composite, in Razor, as <see cref="NowBoard"/> is: it lays out the framework's note line, loader and board, and a
/// slot takes the page's own links, so a site links its records however it keeps them. It shows what it fetched and
/// keeps no copy of its own: it asks once, as it opens, and the host keeps the report fresh. Drawn on the server,
/// where the client has no address to ask, it shows the board's outline, and the browser's app fills it in.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0042-the-web-shows-the-live-results.md">ADR 0042: the web shows the live results</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
public partial class LiveNowBoard
{
    /// <summary>The page's services, where the browser's client is when there is one.</summary>
    [Inject] private IServiceProvider Services { get; set; } = null!;

    /// <summary>The page's words for what it says around the board.</summary>
    [Parameter, EditorRequired] public PartWords<LiveNowPart, string> Words { get; set; } = default!;

    /// <summary>The words the board says: the site's own, or none for the framework's.</summary>
    [Parameter] public PartWords<NowPart, string>? BoardWords { get; set; }

    /// <summary>The page's links to its records, shown when there is no report.</summary>
    [Parameter] public RenderFragment? Records { get; set; }

    /// <summary>The report the host gave, or none yet.</summary>
    private NowReport? _report;

    /// <summary>Whether the host has answered, with a report or without one.</summary>
    private bool _answered;

    /// <summary>The host answered, and had no report to give.</summary>
    private bool Unreachable => _answered && _report is null;

    /// <summary>When the report was read, in the visitor's own time.</summary>
    private string ReadLine => LiveNowWords.SayReadAt(Words, _report!.ReadAt, TimeZoneInfo.Local);

    /// <summary>Asks the host for the report, when there is a host to ask.</summary>
    protected override async Task OnInitializedAsync()
    {
        var api = NowApi.For(Services);
        if (!api.CanAsk) return;

        _report = await api.ReadAsync();
        _answered = true;
    }
}
