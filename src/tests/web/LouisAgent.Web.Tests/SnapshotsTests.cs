using LouisAgent.Web.Testing;

namespace LouisAgent.Web.Tests;

/// <summary>
/// What the snapshot helper takes out of a component's markup before the golden sees it: a component with its own
/// styles (CL58) carries Blazor's scope attribute on every element it draws, a hash of its file's path that would
/// change the golden when the file moves.
/// </summary>
public class SnapshotsTests
{
    [Test]
    public void TheScopeAttribute_IsNormalised() =>
        Assert.That(Snapshots.Normalise("<div b-k3x9z2m1qa class=\"account-shell\"><main b-k3x9z2m1qa>x</main></div>"),
            Is.EqualTo("<div b-SCOPE class=\"account-shell\"><main b-SCOPE>x</main></div>\n"));

    [Test]
    public void TheScopeAttribute_WithAnEmptyValue_IsNormalisedTheSame() =>
        Assert.That(
            Snapshots.Normalise("<div class=\"page-head\" b-k3x9z2m1qa=\"\"><h1 b-k3x9z2m1qa=\"\">x</h1></div>"),
            Is.EqualTo("<div class=\"page-head\" b-SCOPE><h1 b-SCOPE>x</h1></div>\n"));

    /// <summary>
    /// An element's reference reads the same whether Blazor has given it its GUID yet or not, so a render the
    /// snapshot catches a moment early matches the golden too.
    /// </summary>
    [TestCase("blazor:elementReference=\"5f0c1a2e-8b3d-4c7a-9e21-0d6f4b7a1c33\"")]
    [TestCase("blazor:elementReference=\"\"")]
    public void AnElementReference_GivenOrNotYet_IsNormalisedTheSame(string reference) =>
        Assert.That(Snapshots.Normalise($"<div {reference}>x</div>"),
            Is.EqualTo("<div blazor:elementReference=\"ID\">x</div>\n"));

    [Test]
    public void AWordThatLooksLikeAScope_InText_Stays() =>
        Assert.That(Snapshots.Normalise("<p>the b-side, and b-k3x9z2m1qa too</p>"),
            Is.EqualTo("<p>the b-side, and b-k3x9z2m1qa too</p>\n"));
}
