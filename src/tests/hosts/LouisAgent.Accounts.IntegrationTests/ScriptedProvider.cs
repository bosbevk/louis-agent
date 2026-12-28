using System.Security.Claims;
using LouisAgent.Abstractions.Tenancy.Routes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace LouisAgent.Accounts.IntegrationTests;

/// <summary>
/// A provider a test can script: a route the test host alone maps, which signs an external identity into Identity's
/// external cookie exactly as a provider's handler would (the id, the email, the name, the marks about the email, the
/// provider's name, and the anti-forgery id when linking). The callback then runs unchanged, on the same cookie it
/// reads in production.
/// </summary>
internal static class ScriptedProvider
{
    /// <summary>Maps the route a <see cref="ScriptedAnswer"/> is sent to.</summary>
    public static void Map(WebApplication app) =>
        app.MapGet("/test/external", SignInAsync).WithMetadata(RouteCallers.Anyone);

    /// <summary>The provider says this in the person's browser, then the callback runs.</summary>
    public static async Task<HttpResponseMessage> ComeBackAsync(HttpClient browser, ScriptedAnswer answer,
        string returnUrl = "/gesels", bool link = false)
    {
        using var said = await browser.GetAsync("/test/external" + answer.ToQuery());
        said.EnsureSuccessStatusCode();
        return await browser.GetAsync(
            $"/account/external/callback?returnUrl={Uri.EscapeDataString(returnUrl)}&link={link}");
    }

    /// <summary>Writes the external cookie with what a provider would have said.</summary>
    private static async Task<IResult> SignInAsync(HttpContext context, [AsParameters] ScriptedAnswer answer)
    {
        var claims = new List<Claim>();
        if (answer.Key is not null) claims.Add(new Claim(ClaimTypes.NameIdentifier, answer.Key));
        if (answer.Email is not null) claims.Add(new Claim(ClaimTypes.Email, answer.Email));
        if (answer.Name is not null) claims.Add(new Claim(ClaimTypes.Name, answer.Name));
        if (answer.Verified is not null) claims.Add(new Claim("email_verified", answer.Verified));
        if (answer.Domain is not null) claims.Add(new Claim("hd", answer.Domain));
        var properties = new AuthenticationProperties { Items = { ["LoginProvider"] = answer.Provider } };
        if (answer.Xsrf is not null) properties.Items["XsrfId"] = answer.Xsrf;

        await context.SignInAsync(IdentityConstants.ExternalScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, answer.Provider)), properties);
        return Results.NoContent();
    }
}

/// <summary>
/// What a provider says about a person: which provider, their id there, their email and name, its two marks about
/// the email, and who asked to link it.
/// </summary>
internal sealed record ScriptedAnswer(
    string Provider,
    string? Key,
    string? Email = null,
    string? Name = null,
    string? Verified = null,
    string? Domain = null,
    string? Xsrf = null)
{
    /// <summary>The answer of a provider that vouches for the email, each in the way it does.</summary>
    public static ScriptedAnswer Proving(string provider, string key, string email) =>
        new(provider, key, email, Verified: "True", Domain: provider == "google" ? "example.com" : null);

    /// <summary>The answer as the scripted route reads it.</summary>
    public string ToQuery() => QueryString.Create(new Dictionary<string, string?>
    {
        [nameof(Provider)] = Provider,
        [nameof(Key)] = Key,
        [nameof(Email)] = Email,
        [nameof(Name)] = Name,
        [nameof(Verified)] = Verified,
        [nameof(Domain)] = Domain,
        [nameof(Xsrf)] = Xsrf
    }.Where(part => part.Value is not null)).ToString();
}
