namespace LouisAgent.Accounts.Contracts;

/// <summary>
/// The claims the sign-in cookie carries beyond Identity's own (the user id is <c>ClaimTypes.NameIdentifier</c>),
/// named once here so the accounts library writes them and the API reads them by the same name.
/// </summary>
public static class AccountClaims
{
    /// <summary>The tenant the account is in; an account in none carries no such claim (ADR 0147).</summary>
    public const string Tenant = "tenant";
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
