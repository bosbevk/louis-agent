using LouisAgent.Web.Framework.Reading;
using LouisAgent.Web.Now;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Framework.Pages;

/// <summary>
/// The Overview, at the framework site's root: the framework at a glance, then its sections, and last a taste of what
/// we're building, the first busy tiles of the report the site's host read from GitHub.
/// </summary>
/// <remarks>
/// The band shows what the page fetched and keeps no copy of its own (ADR 0042). With no report, drawn on the server
/// or when GitHub couldn't be reached, the band keeps its heading and its way to /now, and the tiles are left out.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0042-the-web-shows-the-live-results.md">ADR 0042: the web shows the live results</seealso>
public partial class OverviewPage
{
    /// <summary>The page's services, where the browser's client is when there is one.</summary>
    [Inject] private IServiceProvider Services { get; set; } = null!;

    /// <summary>The report the host gave, or none.</summary>
    private NowReport? _now;

    /// <summary>Asks the host for the report, when there is a host to ask.</summary>
    protected override async Task OnInitializedAsync() => _now = await NowApi.For(Services).ReadAsync();
}
