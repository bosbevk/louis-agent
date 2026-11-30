using LouisAgent.Site.Content.Landing;

namespace LouisAgent.Site.Components.Landing.Offer;

/// <summary>
/// The landing's how it works: three steps, you tell us how you work, we build it and you try it before you pay, and
/// it goes live as yours, each a small drawing and its sentence on the framework's tiles.
/// </summary>
public partial class HowItWorks
{
    /// <summary>The three steps, in the order the work goes, from the landing's words (ADR 0132).</summary>
    private static IReadOnlyList<DrawnStep> Steps => LandingWords.HowItWorks.InOrder;
}
