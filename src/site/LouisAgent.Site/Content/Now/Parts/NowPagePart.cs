namespace LouisAgent.Site.Content.Now.Parts;

/// <summary>
/// The parts of the site's /now page whose words the page picks, each with its words in <see cref="NowPageWords"/>.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public enum NowPagePart
{
    /// <summary>The page's name, in the menu, the footer and its title.</summary>
    Name,

    /// <summary>What a search engine and a link's preview say of the page.</summary>
    Description,

    /// <summary>The small label over the page's heading.</summary>
    Topic,

    /// <summary>The page's heading.</summary>
    Title,

    /// <summary>The words under the heading.</summary>
    Summary,

    /// <summary>The name a screen reader says for the links to the records, when there is no report.</summary>
    Records,

    /// <summary>The link to the work log on GitHub, when there is no report.</summary>
    WorkLog,

    /// <summary>The link to the TODO on GitHub, when there is no report.</summary>
    Todo
}
