using LouisAgent.Composition.Words;
using LouisAgent.Web.Controls.Now;
using LouisAgent.Web.Framework.Content.Now;
using LouisAgent.Web.Framework.Content.Now.Parts;

namespace LouisAgent.Web.Framework.Pages.Decide;

/// <summary>
/// What we are building, at <c>/now</c>: the work we are busy with, what landed day by day and where it's going, as
/// the site's host last read it from GitHub, with when that was. When the host has no report, the page says GitHub
/// couldn't be reached and links the work log and the TODO.
/// </summary>
/// <remarks>
/// The page is its heading and the framework's <see cref="LiveNowBoard"/>, given the page's words and its links to
/// the records, which reads the report, waits for it and draws it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
public partial class NowPage
{
    /// <summary>The page's words.</summary>
    private static PartWords<NowPagePart, string> Words => NowPageWords.Words;
}
