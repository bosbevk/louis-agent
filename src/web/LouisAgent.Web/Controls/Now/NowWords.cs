using System.Globalization;
using LouisAgent.Composition.Words;
using LouisAgent.Web.Controls.Lists;
using LouisAgent.Web.Controls.Now.Parts;
using LouisAgent.Web.Now;

namespace LouisAgent.Web.Controls.Now;

/// <summary>
/// The now board's words, one entry a part, and how a busy tile's badge, its id's line, a shipped day's chips and
/// date, and a milestone are said.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class NowWords
{
    /// <summary>How a shipped day's date is written, "22 Nov 2026".</summary>
    private const string DayFormat = "d MMM yyyy";

    /// <summary>How the day a piece was last worked on is written, "22 Nov", since it is always lately.</summary>
    private const string RecentDayFormat = "d MMM";

    /// <summary>Each part's words.</summary>
    public static readonly PartWords<NowPart, string> Words = PartWords<NowPart, string>.Of(part => part switch
    {
        NowPart.BusyTitle => "Busy with",
        NowPart.ShippedTitle => "Shipped lately",
        NowPart.PartsIn => "{0} of {1} parts in",
        NowPart.NoPartsNamed => "Planned this week",
        NowPart.LastWorkedOn => "last worked on {0}",
        NowPart.Shipped => "{0} shipped",
        NowPart.Fix => "{0} fix",
        NowPart.Fixes => "{0} fixes",
        NowPart.AheadTitle => "Where it's going",
        NowPart.MilestoneName => "{0}.",
        NowPart.MilestoneExpected => "{0}.",
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
    });

    /// <summary>
    /// A busy tile's badge: how many of its parts are in when the work names them, and otherwise that it is planned.
    /// </summary>
    public static string SayBadge(BusyItem item) =>
        item.PartsPlanned > 0 ? Fill(NowPart.PartsIn, item.PartsIn, item.PartsPlanned) : Words[NowPart.NoPartsNamed];

    /// <summary>The words after a busy tile's id: the day it was last worked on.</summary>
    public static string SayLastWorkedOn(BusyItem item) =>
        Fill(NowPart.LastWorkedOn, item.LastWorkedOn.ToString(RecentDayFormat, CultureInfo.InvariantCulture));

    /// <summary>
    /// A shipped day's chips: what shipped, then the fixes, one fix said as one. A count of none has no chip, so a
    /// day of only fixes shows just those.
    /// </summary>
    public static IReadOnlyList<string> SayChips(ShippedDay day)
    {
        var chips = new List<string>();
        if (day.Items.Count > 0) chips.Add(Fill(NowPart.Shipped, day.Items.Count));
        if (day.Fixes > 0) chips.Add(Fill(day.Fixes == 1 ? NowPart.Fix : NowPart.Fixes, day.Fixes));
        return chips;
    }

    /// <summary>A milestone as a step: its name, then when it is expected, in the roadmap's own words.</summary>
    public static Step SayMilestone(Milestone milestone) =>
        new(Fill(NowPart.MilestoneName, milestone.Name), Fill(NowPart.MilestoneExpected, milestone.Expected));

    /// <summary>A shipped day's date, the same in every culture.</summary>
    public static string FormatDay(DateOnly day) => day.ToString(DayFormat, CultureInfo.InvariantCulture);

    /// <summary>A part's words with its holes filled, in order, the same in every culture.</summary>
    private static string Fill(NowPart part, params object[] holes) =>
        string.Format(CultureInfo.InvariantCulture, Words[part], holes);
}
