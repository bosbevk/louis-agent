using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.IntegrationTests;
using LouisAgent.Accounts.IntegrationTests.Endpoints.TwoFactor;

namespace LouisAgent.Api.IntegrationTests.Tenancy.Operators;

/// <summary>
/// What a person does in their browser about their second step, and what the API answers them: the app's code turned on
/// and off, a passkey made and used, an admin route asked for, and the raw reply about themselves.
/// </summary>
internal static class SecondSteps
{
    /// <summary>An admin route that needs nothing but to be let in.</summary>
    public const string AdminPath = "/v1/admin/prompts";

    /// <summary>What <see cref="AskAdminAsync"/> says of somebody who was let in.</summary>
    public const string LetIn = "200";

    /// <summary>What it says of somebody signed in for whom the route isn't there.</summary>
    public const string NotThere = "404";

    /// <summary>What it says of nobody.</summary>
    public const string Nobody = "401";

    /// <summary>The status an admin route answers this browser with, on the web app's call unless said not.</summary>
    public static async Task<string> AskAdminAsync(this TenancyBrowser browser, bool asTheWeb = true)
    {
        using var response = await browser.SendAsync(HttpMethod.Get, AdminPath, asTheWeb: asTheWeb);
        return $"{(int)response.StatusCode}";
    }

    /// <summary>The answer to a call as it stands: its status, what it says it is, and its body.</summary>
    public static async Task<string> ReadAnswerAsync(this TenancyBrowser browser, string path)
    {
        using var response = await browser.SendAsync(HttpMethod.Get, path);
        string body = await response.Content.ReadAsStringAsync();
        return $"{(int)response.StatusCode} {response.Content.Headers.ContentType} {body}";
    }

    /// <summary>The reply about oneself, word for word.</summary>
    public static async Task<JsonElement> ReadMeAsync(this TenancyBrowser browser)
    {
        using var response = await browser.SendAsync(HttpMethod.Get, "/account/me");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>What a reply about oneself says of the operator; none when it has no such field.</summary>
    public static string? OperatorIn(JsonElement me) =>
        me.TryGetProperty("operator", out var state) ? state.ToString() : null;

    /// <summary>Turns the app's code on for whoever is signed in; its key and the recovery codes come back.</summary>
    public static async Task<TwoFactorReply> TurnCodeOnAsync(this TenancyBrowser browser)
    {
        var off = await browser.ChangeCodeAsync(new TwoFactorBody());
        return await browser.ChangeCodeAsync(new TwoFactorBody(Enable: true, TwoFactorCode: Totp.Now(off.SharedKey)));
    }

    /// <summary>Sends a change of the second step, which must work.</summary>
    public static async Task<TwoFactorReply> ChangeCodeAsync(this TenancyBrowser browser, TwoFactorBody change)
    {
        using var response = await browser.SendAsync(HttpMethod.Post, "/account/manage/2fa", change);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TwoFactorReply>(AccountJson.Web))!;
    }

    /// <summary>
    /// Makes a passkey for whoever is signed in, at this address, and gives back the id the browser keeps with it.
    /// </summary>
    public static async Task<string> AddPasskeyAsync(this TenancyBrowser browser, SoftwareAuthenticator authenticator,
        string address)
    {
        browser.Headers["Origin"] = $"http://{address}";
        using var options = await browser.SendAsync(HttpMethod.Post, "/account/passkeys/options");
        string asked = await options.Content.ReadAsStringAsync();
        var made = new PasskeyBody(authenticator.Create(asked, browser.Headers["Origin"]), "Laptop");
        using var added = await browser.SendAsync(HttpMethod.Post, "/account/passkeys", made);
        added.EnsureSuccessStatusCode();

        using var parsed = JsonDocument.Parse(asked);
        return parsed.RootElement.GetProperty("user").GetProperty("id").GetString()!;
    }

    /// <summary>Signs in with the passkey, which must work.</summary>
    public static async Task SignInWithPasskeyAsync(this TenancyBrowser browser, SoftwareAuthenticator authenticator,
        string userHandle, string address)
    {
        browser.Headers["Origin"] = $"http://{address}";
        using var options = await browser.SendAsync(HttpMethod.Post, "/account/passkeys/request-options");
        string credential = authenticator.Get(await options.Content.ReadAsStringAsync(), browser.Headers["Origin"],
            userHandle);
        using var signedIn = await browser.SendAsync(HttpMethod.Post, "/account/passkeys/login",
            new PasskeyLoginBody(credential));
        signedIn.EnsureSuccessStatusCode();
    }
}
