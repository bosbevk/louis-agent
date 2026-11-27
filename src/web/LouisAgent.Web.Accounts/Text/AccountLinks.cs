using LouisAgent.Web.Controls.Forms;

namespace LouisAgent.Web.Accounts.Text;

/// <summary>The ways on that more than one account page offers, in the site's words.</summary>
public static class AccountLinks
{
    /// <summary>Back to signing in, under a page that is done or was reached by mistake.</summary>
    public static IReadOnlyList<FormLink> BackToSignIn(AccountText text) => [new(text.BackToSignIn, "login")];
}
