using System.Globalization;
using LouisAgent.Web.Controls.Lists;
using LouisAgent.Web.Controls.Now.Parts;
using LouisAgent.Web.Now;
using LouisAgent.Web.Now.Phases;
using LouisAgent.Web.Words;

namespace LouisAgent.Web.Controls.Now;

/// <summary>
/// The now board's own words, one entry a part, and how a busy tile's badge, its id's line, a shipped day's chips and
/// date, and a milestone are said, in these words or a site's.
/// </summary>
/// <remarks>
/// Each saying takes the words it says, so a site that hands the board its own dictionary of the same parts is heard
/// in every phrase the board fills in, and the framework's words stay the default.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class NowWords
{
    /// <summary>How a shipped day's date is written, "22 Nov 2026".</summary>
    private const string DayFormat = "d MMM yyyy";

    /// <summary>How the day a piece was last worked on is written, "22 Nov", since it is always lately.</summary>
    private const string RecentDayFormat = "d MMM";

    /// <summary>Each part's words, the framework's own.</summary>
    public static readonly PartWords<NowPart, string> Words = PartWords<NowPart, string>.Of(part => part switch
    {
        NowPart.BusyTitle => "Busy with",
        NowPart.BusyInMilestone => "{0} {1}, expected {2}",
        NowPart.ShippedTitle => "Shipped lately",
        NowPart.GitHubActivityUnavailable =>
            "Recent GitHub activity is temporarily unavailable, so this report only shows published work.",
        NowPart.PartsIn => "{0} of {1} parts in",
        NowPart.PhaseNow => "Now",
        NowPart.PhaseNext => "Next",
        NowPart.PhaseLater => "Later",
        NowPart.PhaseCleanups => "A cleanup",
        NowPart.PhaseFixes => "A fix",
        NowPart.PhaseWaiting => "Waiting",
        NowPart.LastWorkedOn => "last worked on {0}",
        NowPart.Shipped => "{0} shipped",
        NowPart.FixNotesTitle => "A few fixes",
        NowPart.Fix => "{0} fix",
        NowPart.Fixes => "{0} fixes",
        NowPart.AheadTitle => "Where it's going",
        NowPart.MilestoneName => "{0}.",
        NowPart.MilestoneExpected => "{0}.",
        NowPart.MilestoneDetail => "{0}. {1}.",
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
    });

    /// <summary>
    /// The busy heading: the milestone the work belongs to and when it is expected, after the heading's words, or the
    /// heading's words alone when the roadmap names no milestone. When it is expected is the roadmap's own words, said
    /// mid-sentence, so its first letter is small: "expected around 2026-12-21".
    /// </summary>
    public static string SayBusyTitle(PartWords<NowPart, string> words, Milestone? current)
    {
        if (current is null) return words[NowPart.BusyTitle];

        string expected = current.Expected.Length == 0
            ? current.Expected
            : $"{char.ToLowerInvariant(current.Expected[0])}{current.Expected[1..]}";
        return Fill(words, NowPart.BusyInMilestone, words[NowPart.BusyTitle], current.Name, expected);
    }

    /// <summary>
    /// A busy tile's badge: how many of its parts are in when the work names them, otherwise its phase in the plan,
    /// and no badge at all when it has neither, so the board never says a plan the records didn't.
    /// </summary>
    public static string? SayBadge(PartWords<NowPart, string> words, BusyItem item) =>
        item switch
        {
            { PartsPlanned: > 0 } => Fill(words, NowPart.PartsIn, item.PartsIn, item.PartsPlanned),
            { Phase: { } phase } => words[PartFor(phase)],
            _ => null
        };

    /// <summary>
    /// The words after a busy tile's id: the day it was last worked on, or none when it had no work lately, so the
    /// board never names a day nobody worked on it.
    /// </summary>
    public static string? SayLastWorkedOn(PartWords<NowPart, string> words, BusyItem item) =>
        item.LastWorkedOn is { } day
            ? Fill(words, NowPart.LastWorkedOn, day.ToString(RecentDayFormat, CultureInfo.InvariantCulture))
            : null;

    /// <summary>
    /// A shipped day's chips: what shipped, then the fixes, one fix said as one. A count of none has no chip, so a
    /// day of only fixes shows just those.
    /// </summary>
    public static IReadOnlyList<string> SayChips(PartWords<NowPart, string> words, ShippedDay day)
    {
        var chips = new List<string>();
        int shipped = day.Items.Count(item => !item.IsFix);
        if (shipped > 0) chips.Add(Fill(words, NowPart.Shipped, shipped));
        if (day.Fixes > 0) chips.Add(Fill(words, day.Fixes == 1 ? NowPart.Fix : NowPart.Fixes, day.Fixes));
        return chips;
    }

    /// <summary>
    /// A milestone as a step: its name, then what it is when it has a description, then when it is expected, in the
    /// roadmap's own words.
    /// </summary>
    public static Step SayMilestone(PartWords<NowPart, string> words, Milestone milestone)
    {
        string title = Fill(words, NowPart.MilestoneName, milestone.Name);
        if (string.IsNullOrWhiteSpace(milestone.Detail))
            return new Step(title, Fill(words, NowPart.MilestoneExpected, milestone.Expected));

        string detail = milestone.Detail.TrimEnd('.');
        return new Step(title, Fill(words, NowPart.MilestoneDetail, detail, milestone.Expected));
    }

    /// <summary>A shipped day's date, the same in every culture.</summary>
    public static string FormatDay(DateOnly day) => day.ToString(DayFormat, CultureInfo.InvariantCulture);

    /// <summary>The part of the board whose words say a phase on a badge.</summary>
    private static NowPart PartFor(WorkPhase phase) =>
        phase switch
        {
            WorkPhase.Now => NowPart.PhaseNow,
            WorkPhase.Next => NowPart.PhaseNext,
            WorkPhase.Later => NowPart.PhaseLater,
            WorkPhase.Cleanups => NowPart.PhaseCleanups,
            WorkPhase.Fixes => NowPart.PhaseFixes,
            WorkPhase.Waiting => NowPart.PhaseWaiting,
            _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, null)
        };

    /// <summary>A part's words with its holes filled, in order, the same in every culture.</summary>
    private static string Fill(PartWords<NowPart, string> words, NowPart part, params object[] holes) =>
        string.Format(CultureInfo.InvariantCulture, words[part], holes);
}
