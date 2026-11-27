using LouisAgent.Web.Accounts.Text;
using LouisAgent.Web.Controls.Forms;

namespace LouisAgent.Web.Accounts.Tests.Text;

/// <summary>The way back to signing in says it in the site's words and goes to the sign-in page.</summary>
public class AccountLinksTests
{
    [Test]
    public void BackToSignIn_IsInTheSitesWords_AndGoesToTheSignInPage()
    {
        var text = new AccountText { BackToSignIn = "Terug" };

        var links = AccountLinks.BackToSignIn(text);

        Assert.That(links, Is.EqualTo(new[] { new FormLink("Terug", "login") }));
    }
}
