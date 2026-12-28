using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Accounts.Endpoints.External;
using LouisAgent.Accounts.Endpoints.Passkeys;
using LouisAgent.Accounts.Endpoints.Tenants;
using LouisAgent.Accounts.Endpoints.TwoFactor;
using LouisAgent.Accounts.Operators;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Authorization;

namespace LouisAgent.Accounts.Endpoints;

/// <summary>The routes on the <c>/account</c> group: Identity's own, and ours beside them.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0087-identity-is-the-identity-server.md">ADR 0087: Identity is the identity server</seealso>
public static class AccountRoutes
{
    /// <summary>Identity's route that renews a bearer token, which a sign-in with a cookie has none of.</summary>
    private const string RenewToken = "/refresh";

    /// <summary>Identity's route that reads the code's state, turns it on and off, and renews its parts.</summary>
    private const string ChangeCode = "/2fa";

    /// <summary>
    /// Maps Identity's routes, all but the one that renews a token: a request for it finds no such address.
    /// </summary>
    /// <seealso href="https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.routing.suppressmatchingmetadata?view=aspnetcore-11.0">Microsoft: a route that no request is matched to</seealso>
    public static IEndpointRouteBuilder MapIdentityRoutes(this IEndpointRouteBuilder account)
    {
        var identity = account.MapIdentityApi<AccountUser>();
        identity.Add(route =>
        {
            if (route is not RouteEndpointBuilder { RoutePattern.RawText: { } address }) return;
            // Identity maps its routes all together, with no way to leave one out, so this one is set aside after.
            if (address.EndsWith(RenewToken)) route.Metadata.Add(new SuppressMatchingMetadata());
            // Its answer holds the app's key, so asking how the code stands is guarded as a change of it is.
            if (address.EndsWith(ChangeCode)) route.Metadata.Add(SecondStepChange.None);
        });
        // Once each has all its marks, since Identity says itself which of its routes need the sign-in.
        identity.Finally(route => route.Metadata.Add(route.Metadata.OfType<IAuthorizeData>().Any()
            ? RouteCallers.SignedIn
            : RouteCallers.Anyone));
        return account;
    }

    /// <summary>Marks a route as anyone's, signed in or not.</summary>
    private static void ForAnyone(this RouteHandlerBuilder route) => route.WithMetadata(RouteCallers.Anyone);

    /// <summary>Marks a route as the signed-in person's own, which the cookie opens and nothing else.</summary>
    private static void ForTheirOwn(this RouteHandlerBuilder route) =>
        route.RequireAuthorization().WithMetadata(RouteCallers.SignedIn);

    /// <summary>Maps our routes: the ones about a person need the cookie, the providers' list is open.</summary>
    public static IEndpointRouteBuilder MapAccountRoutes(this IEndpointRouteBuilder account)
    {
        account.MapGet("/me", AccountHandlers.Me).ForTheirOwn();
        account.MapPut("/profile", AccountHandlers.UpdateProfile).ForTheirOwn();
        account.MapPost("/logout", AccountHandlers.Logout).ForTheirOwn();
        account.MapDelete("", AccountHandlers.DeleteAccount).ForTheirOwn();
        account.MapGet("/providers", AccountHandlers.Providers).ForAnyone();

        // The person's own tenants for the product at this address, and which of them they work in.
        account.MapGet("/tenants", TenantHandlers.List).ForTheirOwn();
        account.MapPut("/tenant", TenantHandlers.Choose).ForTheirOwn();

        // Through a provider: the challenge, the callback and the second step's code are open, since a browser arrives
        // from the provider with no sign-in of ours yet; unlinking and a first password are the person's own.
        account.MapGet("/external/{provider}", ExternalLoginHandlers.Challenge).ForAnyone();
        account.MapGet("/external/callback", ExternalLoginHandlers.Callback).ForAnyone();
        account.MapPost("/external/code", ExternalLoginHandlers.SignInWithCode).ForAnyone();
        account.MapDelete("/external/{provider}", ExternalLoginHandlers.Unlink).ForTheirOwn();
        account.MapPost("/password", ExternalLoginHandlers.SetPassword).ForTheirOwn();

        // A new authenticator app: a proposal changes nothing, and its first code puts it in the old one's place.
        var authenticator = account.MapGroup("/authenticator");
        authenticator.MapPost("", AuthenticatorHandlers.Propose).ChangesTheSecondStep(SecondStepChange.None)
            .ForTheirOwn();
        authenticator.MapPost("/confirm", AuthenticatorHandlers.Confirm)
            .ChangesTheSecondStep(SecondStepChange.CodeTurnedOn).ForTheirOwn();

        // Passkeys: making and keeping one is the person's own; the options to sign in, and the sign-in, are
        // open, since the person has no cookie of ours yet.
        var passkeys = account.MapGroup("/passkeys");
        passkeys.MapPost("/options", PasskeyHandlers.CreationOptions).ChangesTheSecondStep(SecondStepChange.None)
            .ForTheirOwn();
        passkeys.MapPost("", PasskeyHandlers.Add).ChangesTheSecondStep(SecondStepChange.PasskeyAdded).ForTheirOwn();
        passkeys.MapGet("", PasskeyHandlers.List).ForTheirOwn();
        passkeys.MapDelete("/{id}", PasskeyHandlers.Remove).ChangesTheSecondStep(SecondStepChange.PasskeyRemoved)
            .ForTheirOwn();
        passkeys.MapPost("/request-options", PasskeyHandlers.RequestOptions).ForAnyone();
        passkeys.MapPost("/login", PasskeyHandlers.Login).ForAnyone();
        return account;
    }
}
