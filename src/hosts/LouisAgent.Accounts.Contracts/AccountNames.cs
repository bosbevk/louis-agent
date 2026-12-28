namespace LouisAgent.Accounts.Contracts;

/// <summary>
/// The claims the browser app gives a signed-in person beyond the usual ones (the user id is
/// <c>ClaimTypes.NameIdentifier</c>). They are for its pages to read: no route of the server takes one.
/// </summary>
public static class AccountClaims
{
    /// <summary>The tenant the person is in now; somebody in none carries no such claim.</summary>
    public const string Tenant = "tenant";
}

/// <summary>
/// What a sign-in keeps beside the person, in the cookie's own sealed properties: named once here, so the accounts
/// write them and the API reads them by the same name.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public static class SignInNotes
{
    /// <summary>The product it was made at, the only one it opens.</summary>
    public const string Product = "louis-agent.product";

    /// <summary>The tenant the person chose there: only their wish, and whoever reads it asks if it holds.</summary>
    public const string Tenant = "louis-agent.tenant";

    /// <summary>
    /// The second step that was done in this sign-in, and when: only the accounts can read it, and whoever finds it
    /// asks them if it still counts.
    /// </summary>
    public const string SecondStep = "louis-agent.second-step";

    /// <summary>
    /// When an operator signed in with a recovery code: for setting up a new second step, and for nothing else.
    /// </summary>
    public const string Recovery = "louis-agent.recovery";
}

/// <summary>
/// The addresses of the framework's account pages, named once so the server can send a browser to them (the
/// confirmation link's landing, a provider's return) and the web draws them at the same place.
/// </summary>
public static class AccountPages
{
    public const string Login = "login";
    public const string Register = "register";

    /// <summary>
    /// Where a browser lands after following the confirmation mail's link: <c>?done=true</c> or <c>?failed=true</c>.
    /// </summary>
    public const string ConfirmEmail = "confirm-email";

    public const string ForgotPassword = "forgot-password";
    public const string ResetPassword = "reset-password";
    public const string Profile = "profile";
}

/// <summary>
/// What the sign-in page's address says when the API sends a browser there from a provider: why the sign-in stopped,
/// or which step is left. It never carries the email or anything of the account.
/// </summary>
public static class LoginQuery
{
    /// <summary>
    /// <c>?failed=external</c>: the provider's answer named no person or no email, or the account can't sign in now.
    /// </summary>
    public const string FailedExternal = "external";

    /// <summary>
    /// <c>?failed=unproved&amp;provider=google</c>: the provider doesn't vouch for the email it gave.
    /// </summary>
    public const string FailedUnproved = "unproved";

    /// <summary>
    /// <c>?failed=sign-in-first&amp;provider=google</c>: sign in the usual way, then add the provider.
    /// </summary>
    public const string FailedSignInFirst = "sign-in-first";

    /// <summary>
    /// <c>?step=code&amp;returnUrl=…</c>: the second step is left, for <c>POST /account/external/code</c>.
    /// </summary>
    public const string StepCode = "code";
}
