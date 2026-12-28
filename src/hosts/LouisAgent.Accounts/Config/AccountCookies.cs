using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Products;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace LouisAgent.Accounts.Config;

/// <summary>
/// How the sign-in cookie behaves: a script can't read it, a cross-site form doesn't send it, it works only at the
/// product it was made at, and a call without it gets a 401, not a redirect to a login page, since the API answers
/// JSON and the browser app draws the page itself.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public static class AccountCookies
{
    /// <summary>The rules on Identity's application cookie, on top of what Identity set there.</summary>
    public static void Configure(CookieAuthenticationOptions cookie)
    {
        cookie.Cookie.HttpOnly = true;
        cookie.Cookie.SameSite = SameSiteMode.Lax;
        // Secure where the request is, so the PC's http://127.0.0.1 works and a hosted https site is never without it.
        cookie.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        cookie.SlidingExpiration = true;
        cookie.ExpireTimeSpan = TimeSpan.FromDays(14);

        // Ours comes before Identity's own check, which still runs: that one ends a sign-in after a password change.
        var identitysCheck = cookie.Events.OnValidatePrincipal;
        cookie.Events.OnSigningIn = NoteProduct;
        cookie.Events.OnValidatePrincipal = context => CheckAsync(context, identitysCheck);

        // An API answers with a status, never with a page.
        cookie.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        cookie.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    }

    /// <summary>Writes the product the person signs in at into the sign-in's notes, beside the rest.</summary>
    private static Task NoteProduct(CookieSigningInContext context)
    {
        var product = ProductOf(context.HttpContext);
        if (product.IsSet) context.Properties.SetString(SignInNotes.Product, product.Id);
        return Task.CompletedTask;
    }

    /// <summary>Takes a sign-in only at the product its notes name, and then only if Identity takes it too.</summary>
    private static async Task CheckAsync(CookieValidatePrincipalContext context,
        Func<CookieValidatePrincipalContext, Task> identitysCheck)
    {
        var product = ProductOf(context.HttpContext);
        if (product.IsSet && context.Properties.GetString(SignInNotes.Product) == product.Id)
        {
            await identitysCheck(context);
            return;
        }

        // Signed out as well as refused, as Identity's own check does: a cookie past half its life would be renewed
        // otherwise, refused or not.
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(context.Scheme.Name);
    }

    /// <summary>The product this request reached.</summary>
    private static CurrentProduct ProductOf(HttpContext context) =>
        context.RequestServices.GetRequiredService<CurrentProduct>();
}
