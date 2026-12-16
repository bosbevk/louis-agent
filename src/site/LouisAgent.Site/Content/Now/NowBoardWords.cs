using LouisAgent.Web.Controls.Now;
using LouisAgent.Web.Controls.Now.Parts;
using LouisAgent.Web.Words;

namespace LouisAgent.Site.Content.Now;

/// <summary>
/// The words the site's /now page gives the framework's now board, for a business owner: plain headings and plain
/// counts, with the framework's own words kept where they already say it simply. Each piece of work keeps its id.
/// </summary>
/// <remarks>
/// A dictionary factory over the board's own parts (ADR 0132), so the site replaces the board's words without a
/// parameter for each phrase, and a part it keeps says so by naming the framework's words.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class NowBoardWords
{
    /// <summary>Each part's words.</summary>
    public static readonly PartWords<NowPart, string> Words = PartWords<NowPart, string>.Of(part => part switch
    {
        NowPart.BusyTitle => "What we're working on",
        NowPart.BusyInMilestone => "{0}, {1}, expected {2}",
        NowPart.ShippedTitle => "Just finished",
        NowPart.GitHubActivityUnavailable => NowWords.Words[part],
        NowPart.AheadTitle => "What comes next",
        NowPart.PartsIn => "{0} of {1} parts done",
        NowPart.PhaseFixes => "A small fix",
        NowPart.Shipped => "{0} finished",
        NowPart.FixNotesTitle => "A few fixes",
        NowPart.Fix => "{0} small fix",
        NowPart.Fixes => "{0} small fixes",
        NowPart.LastWorkedOn or NowPart.MilestoneName or NowPart.MilestoneExpected
            or NowPart.MilestoneDetail or NowPart.PhaseNow or NowPart.PhaseNext or NowPart.PhaseLater
            or NowPart.PhaseCleanups or NowPart.PhaseWaiting =>
            NowWords.Words[part],
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
    });
}
