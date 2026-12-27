using LouisAgent.Accounts.Endpoints.Addresses;
using LouisAgent.Accounts.Endpoints.External;
using LouisAgent.Accounts.Endpoints.Passkeys;
using LouisAgent.Accounts.Endpoints.Tenants;

namespace LouisAgent.Accounts.Endpoints;

/// <summary>The routes of ours beside Identity's, on the <c>/account</c> group.</summary>
public static class AccountRoutes
{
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
        passkeys.MapPost("/request-options", PasskeyHandlers.RequestOptions).WithAddressLimit();
        passkeys.MapPost("/login", PasskeyHandlers.Login);
        return account;
    }
}
