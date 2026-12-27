using LouisAgent.Accounts.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace LouisAgent.Accounts.Tenants;

/// <summary>
/// The tenant a person chose to work in, kept in the notes of their sign-in: it stays when the cookie is renewed and
/// goes when they sign out. It says what they asked for, never what they may have.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
internal static class ChosenTenant
{
    /// <summary>What this request's sign-in remembers; none when they never chose.</summary>
    public static async Task<string?> ReadAsync(HttpContext context)
    {
        var signIn = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        return signIn.Properties?.GetString(SignInNotes.Tenant);
    }

    /// <summary>Remembers it from here on, in the sign-in the request came with.</summary>
    public static async Task KeepAsync(HttpContext context, string tenant)
    {
        var signIn = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        if (!signIn.Succeeded) return;

        // The same person and the same notes go back into the cookie, its age among them, so a choice never puts off
        // the check that ends a sign-in after a password change.
        signIn.Properties.SetString(SignInNotes.Tenant, tenant);
        await context.SignInAsync(IdentityConstants.ApplicationScheme, signIn.Principal, signIn.Properties);
    }
}
