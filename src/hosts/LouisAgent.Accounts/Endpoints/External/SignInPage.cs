using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.External;

namespace LouisAgent.Accounts.Endpoints.External;

/// <summary>
/// The sign-in page's address for each way a provider's sign-in can end there. It names the provider at most, never
/// the person.
/// </summary>
internal static class SignInPage
{
    /// <summary>The provider's answer named no person or no email, or the account can't sign in now.</summary>
    public static string Failed => ProviderFailure.SignInPage;

    /// <summary>The provider doesn't vouch for the email it gave.</summary>
    public static string Unproved(string provider) => For(LoginQuery.FailedUnproved, provider);

    /// <summary>The person signs in the way they did before, and adds the provider after.</summary>
    public static string SignInFirst(string provider) => For(LoginQuery.FailedSignInFirst, provider);

    /// <summary>The second step is left, with the page to go back to after it.</summary>
    public static string Code(string? returnUrl) =>
        $"/{AccountPages.Login}?step={LoginQuery.StepCode}&returnUrl={Uri.EscapeDataString(LocalPath.Of(returnUrl))}";

    /// <summary>Why it stopped, and through which provider.</summary>
    private static string For(string failed, string provider) =>
        $"/{AccountPages.Login}?failed={failed}&provider={Uri.EscapeDataString(provider)}";
}
