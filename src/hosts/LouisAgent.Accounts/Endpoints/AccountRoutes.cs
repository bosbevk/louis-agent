using LouisAgent.Accounts.Endpoints.External;
using LouisAgent.Accounts.Endpoints.Passkeys;
using LouisAgent.Accounts.Endpoints.Tenants;
using LouisAgent.Accounts.Users;

namespace LouisAgent.Accounts.Endpoints;

/// <summary>The routes on the <c>/account</c> group: Identity's own, and ours beside them.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0087-identity-is-the-identity-server.md">ADR 0087: Identity is the identity server</seealso>
public static class AccountRoutes
{
    /// <summary>Identity's route that renews a bearer token, which a sign-in with a cookie has none of.</summary>
    private const string RenewToken = "/refresh";

    /// <summary>
    /// Maps Identity's routes, all but the one that renews a token: a request for it finds no such address.
    /// </summary>
    /// <seealso href="https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.routing.suppressmatchingmetadata?view=aspnetcore-11.0">Microsoft: a route that no request is matched to</seealso>
    public static IEndpointRouteBuilder MapIdentityRoutes(this IEndpointRouteBuilder account)
    {
        account.MapIdentityApi<AccountUser>().Add(route =>
        {
            // Identity maps its routes all together, with no way to leave one out, so this one is set aside after.
            if (route is RouteEndpointBuilder { RoutePattern.RawText: { } address } && address.EndsWith(RenewToken))
                route.Metadata.Add(new SuppressMatchingMetadata());
        });
        return account;
    }

    /// <summary>Maps our routes: the ones about a person need the cookie, the providers' list is open.</summary>
    public static IEndpointRouteBuilder MapAccountRoutes(this IEndpointRouteBuilder account)
    {
        account.MapGet("/me", AccountHandlers.Me).RequireAuthorization();
        account.MapPut("/profile", AccountHandlers.UpdateProfile).RequireAuthorization();
        account.MapPost("/logout", AccountHandlers.Logout).RequireAuthorization();
        account.MapDelete("", AccountHandlers.DeleteAccount).RequireAuthorization();
        account.MapGet("/providers", AccountHandlers.Providers);

        // The person's own tenants for the product at this address, and which of them they work in.
        account.MapGet("/tenants", TenantHandlers.List).RequireAuthorization();
        account.MapPut("/tenant", TenantHandlers.Choose).RequireAuthorization();

        // Through a provider: the challenge, the callback and the second step's code are open, since a browser arrives
        // from the provider with no sign-in of ours yet; unlinking and a first password are the person's own.
        account.MapGet("/external/{provider}", ExternalLoginHandlers.Challenge);
        account.MapGet("/external/callback", ExternalLoginHandlers.Callback);
        account.MapPost("/external/code", ExternalLoginHandlers.SignInWithCode);
        account.MapDelete("/external/{provider}", ExternalLoginHandlers.Unlink).RequireAuthorization();
        account.MapPost("/password", ExternalLoginHandlers.SetPassword).RequireAuthorization();

        // Passkeys: making and keeping one is the person's own; the options to sign in, and the sign-in, are
        // open, since the person has no cookie of ours yet.
        var passkeys = account.MapGroup("/passkeys");
        passkeys.MapPost("/options", PasskeyHandlers.CreationOptions).RequireAuthorization();
        passkeys.MapPost("", PasskeyHandlers.Add).RequireAuthorization();
        passkeys.MapGet("", PasskeyHandlers.List).RequireAuthorization();
        passkeys.MapDelete("/{id}", PasskeyHandlers.Remove).RequireAuthorization();
        passkeys.MapPost("/request-options", PasskeyHandlers.RequestOptions);
        passkeys.MapPost("/login", PasskeyHandlers.Login);
        return account;
    }
}
