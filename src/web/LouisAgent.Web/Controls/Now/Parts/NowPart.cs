namespace LouisAgent.Web.Controls.Now.Parts;

/// <summary>
/// The parts of the now board whose words the code picks, each with its words in <see cref="NowWords"/>.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public enum NowPart
{
    /// <summary>The heading over the work we are busy with.</summary>
    BusyTitle,

    /// <summary>The heading over what landed lately, day by day.</summary>
    ShippedTitle,

    /// <summary>A busy tile's badge when its work names parts: how many are in, of how many.</summary>
    PartsIn,

    /// <summary>A busy tile's badge when its work names no parts yet.</summary>
    NoPartsNamed,

    /// <summary>The day a piece of work was last worked on, after its id.</summary>
    LastWorkedOn,

    /// <summary>A day's chip that counts the features and cleanups that landed.</summary>
    Shipped,

    /// <summary>A day's chip when one fix landed.</summary>
    Fix,

    /// <summary>A day's chip when more fixes than one landed.</summary>
    Fixes,

    /// <summary>The heading over the roadmap's milestones.</summary>
    AheadTitle,

    /// <summary>A milestone's name, as the title of its step.</summary>
    MilestoneName,

    /// <summary>When a milestone is expected, in the roadmap's own words, after its name.</summary>
    MilestoneExpected
}
