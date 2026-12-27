using LouisAgent.Accounts.Contracts;

namespace LouisAgent.Web.Accounts.Client.TwoFactor;

/// <summary>
/// The sign-in's second step: one box takes either the app's six digits or a recovery code, and this puts what was
/// typed in the right field of the body, so the form doesn't ask which kind it is.
/// </summary>
public static class SecondStep
{
    /// <summary>Digits only is the app's code; anything else (Identity's codes have a dash) is a recovery code.</summary>
    public static ExternalCodeBody Of(string code)
    {
        string trimmed = code.Trim();
        return trimmed.All(char.IsAsciiDigit)
            ? new ExternalCodeBody(TwoFactorCode: trimmed)
            : new ExternalCodeBody(TwoFactorRecoveryCode: trimmed);
    }

    /// <summary>The same code, beside the email and the password it goes with.</summary>
    public static LoginBody Of(string email, string password, string code)
    {
        var typed = Of(code);
        return new LoginBody(email, password, typed.TwoFactorCode, typed.TwoFactorRecoveryCode);
    }
}
