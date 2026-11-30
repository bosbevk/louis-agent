using LouisAgent.Site.Content.Landing;
using LouisAgent.Web.Controls.Showcase;

namespace LouisAgent.Site.Components.Landing.Offer;

/// <summary>
/// The demos on the landing: three made-up businesses, each a photograph of its own website that opens its demo.
/// </summary>
public partial class LandingDemos
{
    /// <summary>The three businesses, left to right, from the landing's words (ADR 0132).</summary>
    private static IReadOnlyList<Shot> Shots => LandingWords.Demos.InOrder;
}
