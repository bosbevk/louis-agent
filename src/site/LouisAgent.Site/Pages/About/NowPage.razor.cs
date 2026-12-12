using LouisAgent.Site.Content.Now;
using LouisAgent.Site.Content.Now.Parts;
using LouisAgent.Web.Controls.Now;
using LouisAgent.Web.Words;

namespace LouisAgent.Site.Pages.About;

/// <summary>
/// The work going on behind the site, at <c>/now</c>: what we are busy with, what was finished day by day and what
/// comes next, as the site's host last read it from the public work feed and GitHub, with when that was. When the host has no report, the page
/// says the work couldn't be fetched and links the records on GitHub.
/// </summary>
/// <remarks>
/// The page is its heading and the framework's <see cref="LiveNowBoard"/>, given the site's words for the page and
/// the board and its links to the records, which reads the report, waits for it and draws it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
public partial class NowPage
{
    /// <summary>The page's words.</summary>
    private static PartWords<NowPagePart, string> Words => NowPageWords.Words;
}
