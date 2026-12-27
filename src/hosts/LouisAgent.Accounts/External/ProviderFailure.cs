using LouisAgent.Accounts.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace LouisAgent.Accounts.External;

/// <summary>
/// Where a browser goes when a provider gives no sign-in: it couldn't be reached, the person said no there, or its
/// answer can't be read. Somebody linking the provider is back on their profile, everybody else on the sign-in page.
/// </summary>
internal static class ProviderFailure
{
    /// <summary>The mark of a link, in what the provider sends back unread.</summary>
    private const string Linking = "linking";

    /// <summary>Who throws when what a provider publishes about itself can't be fetched or read.</summary>
    private static readonly string Reader =
        typeof(ConfigurationManager<OpenIdConnectConfiguration>).Assembly.GetName().Name!;

    /// <summary>The sign-in page, saying that signing in through a provider didn't work.</summary>
    public static string SignInPage => $"/{AccountPages.Login}?failed={LoginQuery.FailedExternal}";

    /// <summary>The person's profile, saying that the provider couldn't be linked.</summary>
    public static string ProfilePage => $"/{AccountPages.Profile}?failed=link";

    /// <summary>Marks what goes to the provider and back as a signed-in person's link.</summary>
    public static void MarkAsLink(AuthenticationProperties properties) => properties.Items[Linking] = bool.TrueString;

    /// <summary>Whether the sign-in couldn't start because of what the provider publishes about itself.</summary>
    public static bool IsUnreachable(Exception error) => error.Source == Reader;

    /// <summary>Sends the browser to its page, where the handler would throw; it has logged why.</summary>
    /// <seealso href="https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.authentication.remoteauthenticationevents.onremotefailure">Microsoft: OnRemoteFailure</seealso>
    public static Task ShowAsync(RemoteFailureContext failure)
    {
        bool isLink = failure.Properties?.Items.ContainsKey(Linking) is true;
        failure.Response.Redirect(isLink ? ProfilePage : SignInPage);
        failure.HandleResponse();
        return Task.CompletedTask;
    }
}
