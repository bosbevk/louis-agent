using System.Security.Claims;
using LouisAgent.Choices;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace LouisAgent.Accounts.External.Providers;

/// <summary>
/// Sign in with Google, on Microsoft's own handler; the person's email and name come with the sign-in.
/// </summary>
public sealed class GoogleProvider(ProviderKeys keys) : IExternalProvider
{
    /// <summary>The Workspace domain the Google account belongs to; only an account of one has it.</summary>
    private const string WorkspaceClaim = "hd";

    /// <summary>The addresses Google itself hands out.</summary>
    private const string GmailEnding = "@gmail.com";

    public ExternalProvider Name => ExternalProvider.Google;

    public string Label => "Google";

    public bool IsConfigured => keys.IsSet;

    /// <summary>Google's OAuth 2.0 flow, back at <c>/signin-google</c>, into Identity's external cookie.</summary>
    public void AddTo(AuthenticationBuilder auth) => auth.AddGoogle(Name.Wire(), Label, google =>
    {
        google.ClientId = keys.ClientId!;
        google.ClientSecret = keys.ClientSecret!;
        google.SignInScheme = IdentityConstants.ExternalScheme;
        google.CallbackPath = "/signin-google";
        google.Events.OnRemoteFailure = ProviderFailure.ShowAsync;

        // Microsoft's handler hands on the email alone; these two say whether Google vouches for it.
        google.ClaimActions.MapJsonKey(SaidEmail.VerifiedClaim, SaidEmail.VerifiedClaim);
        google.ClaimActions.MapJsonKey(WorkspaceClaim, WorkspaceClaim);
    });

    /// <summary>
    /// Google speaks for a Gmail address and for a verified one of a Workspace domain, as its own guide says; any
    /// other address it only passes on.
    /// </summary>
    /// <seealso href="https://developers.google.com/identity/sign-in/web/backend-auth">Google: verify the ID token on your server</seealso>
    public string? FindProvedEmail(ClaimsPrincipal person)
    {
        var said = SaidEmail.From(person);
        if (said is null) return null;

        bool isGmail = said.Address.EndsWith(GmailEnding, StringComparison.OrdinalIgnoreCase);
        bool isWorkspace = said.IsMarkedVerified && person.HasClaim(claim => claim.Type == WorkspaceClaim);
        return isGmail || isWorkspace ? said.Address : null;
    }
}
