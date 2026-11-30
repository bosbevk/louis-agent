using LouisAgent.Site.Content.Landing;
using LouisAgent.Web.Controls.Site.Product.Page;

namespace LouisAgent.Site.Components.Landing.Offer;

/// <summary>
/// The landing's morning after: the street by day, and the request the guesthouse's owner finds waiting, sent by the
/// agent the night before once the guest said yes.
/// </summary>
public partial class MorningAfter
{
    /// <summary>The request's facts, in the order the owner reads them.</summary>
    private static IReadOnlyList<SlipRow> Request => LandingWords.Morning.InOrder;
}
