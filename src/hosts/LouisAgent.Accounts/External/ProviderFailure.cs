using LouisAgent.Accounts.Contracts;
using Microsoft.AspNetCore.Authentication;

namespace LouisAgent.Accounts.External;

/// <summary>
/// What a browser is answered when it comes back from a provider without a sign-in, whether the person said no there
/// or the provider's answer can't be read. The handler has logged why by then.
/// </summary>
internal static class ProviderFailure
{
    /// <summary>The sign-in page, saying that signing in through a provider didn't work.</summary>
    public static string Page => $"/{AccountPages.Login}?failed={LoginQuery.FailedExternal}";

    /// <summary>Sends the browser there, where the handler would otherwise throw.</summary>
    /// <seealso href="https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.authentication.remoteauthenticationevents.onremotefailure">Microsoft: OnRemoteFailure</seealso>
    public static Task ShowAsync(RemoteFailureContext failure)
    {
        failure.Response.Redirect(Page);
        failure.HandleResponse();
        return Task.CompletedTask;
    }
}
