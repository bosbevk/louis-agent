using LouisAgent.Web.Controls.Now.Parts;
using LouisAgent.Web.Framework.Content.Now.Parts;
using LouisAgent.Web.Words;

namespace LouisAgent.Web.Framework.Content.Now;

/// <summary>
/// What the /now page says around the board, and its band on the Overview: its name, heading and summary, when the
/// report was read, and what it says while the report is loading or unavailable.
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
            What the louis-agent framework is busy with right now, what landed in the last three weeks and where it's going next.
            """,
        NowPagePart.Topic => "Now",
        NowPagePart.Title => "What we are building, and what just landed.",
        NowPagePart.Summary =>
            """
            The work moving right now, everything that landed in the last three weeks, and where it's going next. This page is updated from the project's live records.
            """,
        NowPagePart.BandTopic => "Lately",
        NowPagePart.BandTitle => "Built in the open, every day.",
        NowPagePart.BandSummary =>
            """
            This is what's moving right now, read live from the project's records.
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
            LiveNowPart.Waiting => "Reading the latest project update.",
            LiveNowPart.ReadAt => "Read live on {0} at {1}.",
            LiveNowPart.Unreachable =>
                """
                The live project update is unavailable right now. Please check back shortly.
                """,
            _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
        });

    /// <summary>The page's title: its name, then the site's, as the framework's other pages end.</summary>
    public static string PageTitle => $"{Words[NowPagePart.Name]} · {SiteName}";
}
