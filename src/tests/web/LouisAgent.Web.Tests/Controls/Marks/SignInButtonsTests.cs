using LouisAgent.Web.Controls.Marks;
using LouisAgent.Web.Controls.Text;

namespace LouisAgent.Web.Tests.Controls.Marks;

/// <summary>
/// The other ways to sign in: a provider with a brand wears its own look with its logo, as its guidelines ask, and
/// one with none keeps the plain button; a word between the ways is a line with the word in its middle.
/// </summary>
public class SignInButtonsTests
{
    [Test]
    public void ABrand_WearsItsOwnLook_AndAnyOtherThePlainOne()
    {
        using var ctx = new BunitContext();
        IReadOnlyList<SignInChoice> choices =
        [
            new(ProviderBrand.Google, "Sign in with Google", "account/external/google"),
            new(null, "Sign in with Acme", "account/external/acme")
        ];

        var cut = ctx.Render<SignInButtons>(p => p.Add(buttons => buttons.Choices, choices));

        var links = cut.FindAll(".sign-in-buttons a");
        Assert.Multiple(() =>
        {
            Assert.That(links.Select(link => link.ClassName),
                Is.EqualTo(new[] { "provider-button is-google", "provider-button is-plain" }));
            Assert.That(links[0].QuerySelector("svg.provider-logo"), Is.Not.Null, "the brand's logo beside its words");
            Assert.That(links[1].QuerySelector("svg"), Is.Null, "no logo for a provider with no brand");
            Assert.That(links[0].GetAttribute("href"), Is.EqualTo("account/external/google"));
            Assert.That(links[0].TextContent.Trim(), Is.EqualTo("Sign in with Google"));
        });
    }

    [Test]
    public void NoChoices_DrawNothing()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<SignInButtons>(p => p.Add(buttons => buttons.Choices, []));

        Assert.That(cut.Markup.Trim(), Is.Empty);
    }

    [Test]
    public void TheDivider_SaysItsWord()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<WordDivider>(p => p.Add(divider => divider.Text, "or"));

        Assert.That(cut.Find(".word-divider").TextContent, Is.EqualTo("or"));
    }
}
