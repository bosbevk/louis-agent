using System.Globalization;
using LouisAgent.Composition.Words;
using LouisAgent.Site.Content.Now.Parts;

namespace LouisAgent.Site.Content.Now;

/// <summary>
/// What the site's /now page says around the framework's now board, to a business owner: its name, heading and
/// summary, when the work was last read, and what it says while it waits or when the work couldn't be fetched, with
/// where the records are kept on GitHub.
/// </summary>
/// <remarks>
/// The page's words as data, so the page only configures the framework's parts (ADR 0125), a dictionary factory keyed
/// by its parts (ADR 0132). The words the page gives the board are in <see cref="NowBoardWords"/>.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class NowPageWords
{
    /// <summary>Where the project's records are kept, on GitHub's main branch.</summary>
    private const string Records = "https://github.com/bosbevk/louis-agent/blob/main";

    /// <summary>The work log on GitHub, what was finished, day by day.</summary>
    public const string WorkLogOnGitHub = $"{Records}/src/docs/work-log.md";

    /// <summary>The TODO on GitHub, what is still open.</summary>
    public const string TodoOnGitHub = $"{Records}/TODO.md";

    /// <summary>How the day it was read is written, "22 Nov 2026", as the board writes a shipped day.</summary>
    private const string DayFormat = "d MMM yyyy";

    /// <summary>How the time it was read is written, on the 24-hour clock.</summary>
    private const string TimeFormat = "HH:mm";

    /// <summary>The site's name, which ends every page's title.</summary>
    private const string SiteName = "louis-agent";

    /// <summary>Each part's words.</summary>
    public static readonly PartWords<NowPagePart, string> Words = PartWords<NowPagePart, string>.Of(part => part switch
    {
        NowPagePart.Name => "What's new",
        NowPagePart.Description =>
            """
            The work going on behind louis-agent.dev right now, what we finished in the last three weeks, and what comes next. It keeps itself up to date.
            """,
        NowPagePart.Topic => "Behind the site",
        NowPagePart.Title => "What we're building right now, and what we just finished.",
        NowPagePart.Summary =>
            """
            This is the work going on behind this site, as it happens. You can see what we're busy with, what we finished in the last three weeks and what comes next. It keeps itself up to date, so nobody writes this page by hand.
            """,
        NowPagePart.ReadAt => "Updated on {0} at {1}.",
        NowPagePart.Waiting => "Fetching the latest work.",
        NowPagePart.Unreachable =>
            """
            We couldn't fetch the latest work just now, so there's nothing to show here yet. Our records on GitHub list what we finished and what's still to do.
            """,
        NowPagePart.Records => "Our records on GitHub",
        NowPagePart.WorkLog => "The work log on GitHub",
        NowPagePart.Todo => "The to-do list on GitHub",
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
    });

    /// <summary>The page's title: its name, then the site's, as the site's other pages end.</summary>
    public static string PageTitle => $"{Words[NowPagePart.Name]} · {SiteName}";

    /// <summary>When the work was last read, its day and time in the visitor's own zone.</summary>
    public static string SayReadAt(DateTimeOffset readAt, TimeZoneInfo zone)
    {
        var there = TimeZoneInfo.ConvertTime(readAt, zone);
        return string.Format(CultureInfo.InvariantCulture, Words[NowPagePart.ReadAt],
            there.ToString(DayFormat, CultureInfo.InvariantCulture),
            there.ToString(TimeFormat, CultureInfo.InvariantCulture));
    }
}
