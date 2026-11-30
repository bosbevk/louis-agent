using LouisAgent.Composition.Words;
using LouisAgent.Web.Controls.Now.Parts;
using LouisAgent.Web.Framework.Content.Now.Parts;

namespace LouisAgent.Web.Framework.Content.Now;

/// <summary>
/// What the /now page says around the board, and its band on the Overview: its name, heading and summary, when the
/// report was read, what it says while it waits or when GitHub couldn't be reached, and its links to the records.
/// </summary>
/// <remarks>
/// The page's words as data, so the page only configures the framework's parts (ADR 0125), each a dictionary factory
/// keyed by its parts (ADR 0132): the page's own, and the live board's parts for what the page says around it. The
/// board's own words are the board's.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class NowPageWords
{
    /// <summary>The site's name, which ends every page's title.</summary>
    private const string SiteName = "louis-agent";

    /// <summary>Each part's words.</summary>
    public static readonly PartWords<NowPagePart, string> Words = PartWords<NowPagePart, string>.Of(part => part switch
    {
        NowPagePart.Name => "Now",
        NowPagePart.Description =>
            """
            What the louis-agent framework is busy with right now, what landed in the last three weeks and where it's going next, read live from its repository on GitHub.
            """,
        NowPagePart.Topic => "Now",
        NowPagePart.Title => "What we are building, and what just landed.",
        NowPagePart.Summary =>
            """
            The work moving right now, everything that landed in the last three weeks, and where it's going next. It's read from the project's TODO, work log and roadmap on GitHub, so nobody writes this page by hand.
            """,
        NowPagePart.WorkLog => "The work log",
        NowPagePart.Todo => "The TODO",
        NowPagePart.BandTopic => "Lately",
        NowPagePart.BandTitle => "Built in the open, every day.",
        NowPagePart.BandSummary =>
            """
            This is what's moving right now, read live from the project's TODO and work log on GitHub.
            """,
        NowPagePart.BandLink => "See everything we're building",
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
    });

    /// <summary>
    /// What the page says around the live board: while it waits, when the report was read, and when there is none.
    /// </summary>
    public static readonly PartWords<LiveNowPart, string> Reading = PartWords<LiveNowPart, string>.Of(part =>
        part switch
        {
            LiveNowPart.Waiting => "Reading the latest from GitHub.",
            LiveNowPart.ReadAt => "Read from GitHub on {0} at {1}.",
            LiveNowPart.Unreachable =>
                """
                GitHub couldn't be reached right now, so there's nothing to show here yet. The work log and the TODO on GitHub say what landed and what's open.
                """,
            _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
        });

    /// <summary>The page's title: its name, then the site's, as the framework's other pages end.</summary>
    public static string PageTitle => $"{Words[NowPagePart.Name]} · {SiteName}";
}
