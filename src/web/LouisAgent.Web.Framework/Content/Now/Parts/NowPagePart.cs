namespace LouisAgent.Web.Framework.Content.Now.Parts;

/// <summary>
/// The parts of the /now page, and of its band on the Overview, whose words the page picks, each with its words in
/// <see cref="NowPageWords"/>.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public enum NowPagePart
{
    /// <summary>The page's name, in the menu and its title.</summary>
    Name,

    /// <summary>What a search engine and a link's preview say of the page.</summary>
    Description,

    /// <summary>The small label over the page's heading.</summary>
    Topic,

    /// <summary>The page's heading.</summary>
    Title,

    /// <summary>The words under the heading.</summary>
    Summary,

    /// <summary>When the report was read from GitHub, its day and its time.</summary>
    ReadAt,

    /// <summary>What the page says while it waits for its host's answer.</summary>
    Waiting,

    /// <summary>What the page says when its host couldn't answer with a report.</summary>
    Unreachable,

    /// <summary>The link to the work log on GitHub, when there is no report.</summary>
    WorkLog,

    /// <summary>The link to the TODO on GitHub, when there is no report.</summary>
    Todo,

    /// <summary>The small label over the Overview's band.</summary>
    BandTopic,

    /// <summary>The Overview's band's heading.</summary>
    BandTitle,

    /// <summary>The words under the band's heading.</summary>
    BandSummary,

    /// <summary>The band's link to the whole page.</summary>
    BandLink
}
