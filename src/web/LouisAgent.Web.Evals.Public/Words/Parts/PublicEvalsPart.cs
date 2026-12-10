namespace LouisAgent.Web.Evals.Public.Words.Parts;

/// <summary>Each part of the public Evals page that has words, the key of its dictionary.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public enum PublicEvalsPart
{
    /// <summary>The page's title, in the browser's tab and a search result.</summary>
    PageTitle,

    /// <summary>What the page is about, under its title in a search result.</summary>
    PageDescription,

    /// <summary>The page's name, where a site lists its pages.</summary>
    Name,

    /// <summary>The page's name said as what a visitor learns there, for a site that names its pages that way.</summary>
    NameInPlainWords,

    /// <summary>The small label over the page's first band.</summary>
    TopTopic,

    /// <summary>The page's heading.</summary>
    TopTitle,

    /// <summary>What the page is, under its heading.</summary>
    TopSummary,

    /// <summary>The label over the band of what an eval is made of.</summary>
    PartsTopic,

    /// <summary>The heading of the band of what an eval is made of.</summary>
    PartsTitle,

    /// <summary>The tile of the conversations a visitor might type.</summary>
    VisitorWordsTitle,

    /// <summary>What that tile says.</summary>
    VisitorWordsText,

    /// <summary>The tile of the facts code checks.</summary>
    FactsTitle,

    /// <summary>What that tile says.</summary>
    FactsText,

    /// <summary>The tile of the judge that marks the criteria.</summary>
    JudgeTitle,

    /// <summary>What that tile says.</summary>
    JudgeText,

    /// <summary>The tile of the repeats.</summary>
    RepeatsTitle,

    /// <summary>What that tile says.</summary>
    RepeatsText,

    /// <summary>The line under the tiles, of a recorded run played back.</summary>
    ReplayNote,

    /// <summary>The label over the band of the published run.</summary>
    RunTopic,

    /// <summary>The heading of the band of the published run.</summary>
    RunTitle,

    /// <summary>That the run is a snapshot, the day it ran, its commit and why it was picked.</summary>
    Snapshot,

    /// <summary>That the run is a snapshot and the day it ran, for a run with no note beside it.</summary>
    SnapshotWithoutNote,

    /// <summary>Which model the agent answered on, and which judged it.</summary>
    Models,

    /// <summary>While the run is being read.</summary>
    Loading,

    /// <summary>A site that publishes no run.</summary>
    NoRun,

    /// <summary>A run the page could not read.</summary>
    CouldNotRead,

    /// <summary>The label over the band of the run's conversations.</summary>
    ConversationsTopic,

    /// <summary>The heading of the band of the run's conversations.</summary>
    ConversationsTitle,

    /// <summary>What the conversations' rows say.</summary>
    ConversationsSummary,

    /// <summary>A conversation's page title, in the browser's tab and a search result, by the conversation's id.</summary>
    ConversationPageTitle,

    /// <summary>What a conversation's page is about, under its title in a search result.</summary>
    ConversationPageDescription,

    /// <summary>The small label over a conversation's page's first band.</summary>
    ConversationTopic,

    /// <summary>A conversation's page on a site that publishes no run.</summary>
    NoConversationToShow,

    /// <summary>The link from a conversation's page back to the Evals page.</summary>
    BackToEvals,

    /// <summary>The label over the band of a repeat's turns.</summary>
    TurnsTopic,

    /// <summary>The heading of the band of a repeat's turns.</summary>
    TurnsTitle
}
