using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using LouisAgent.Accounts.External;
using LouisAgent.Choices;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.MicrosoftAccount;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace LouisAgent.Accounts.Tests.External;

/// <summary>
/// One whole sign-in through a provider's real handler, with the provider's answers played by the test: the browser
/// leaves with a challenge, comes back with a code, and what the handler hands on is read from the external cookie.
/// </summary>
internal static class ProviderRoundTrip
{
    /// <summary>The site the browser is on; https, since the handlers' own cookies need it.</summary>
    private static readonly Uri Site = new("https://site.test");

    /// <summary>Who signs the id tokens, by LinkedIn's name for itself, and the test's key for it.</summary>
    private const string Issuer = "https://www.linkedin.com";

    private static readonly RsaSecurityKey SigningKey = new(RSA.Create(2048)) { KeyId = "test" };

    /// <summary>
    /// The person the handler hands on, when the provider answers this about them: as its person data, and, for one
    /// that signs an id token, in that token.
    /// </summary>
    public static async Task<ClaimsPrincipal> ComeBackAsync(IExternalProvider provider, string personJson,
        IDictionary<string, object>? idToken = null)
    {
        string nonce = "";
        var answers = new StubHandler(request => AnswerOf(request, personJson, IdTokenOf(idToken, nonce)));
        ClaimsPrincipal? person = null;
        await using var app = await StartAsync(provider, answers, who => person = who);
        using var browser = app.GetTestClient();
        browser.BaseAddress = Site;

        // Off to the provider, which gets a state it must send back, and a nonce it must put in the id token.
        using var away = await browser.GetAsync("/away");
        var asked = QueryHelpers.ParseQuery(away.Headers.Location!.Query);
        nonce = asked.TryGetValue("nonce", out var given) ? given.ToString() : "";

        // Back with a code, on the cookies the handler set as it sent the browser off.
        string back = $"/signin-{provider.Name.Wire()}?code=a-code&state={Uri.EscapeDataString(asked["state"]!)}";
        using var signedIn = await SendAsync(browser, back, away);
        Assert.That(signedIn.StatusCode, Is.EqualTo(HttpStatusCode.Redirect), "the handler took the answer");

        using var read = await SendAsync(browser, "/who", signedIn);
        return person!;
    }

    /// <summary>
    /// Where the browser is sent when it comes back to a provider's address with this query, STATE standing for the
    /// one the handler gave, or when the provider doesn't take the code; the status where it is sent nowhere.
    /// </summary>
    public static async Task<string> FailAsync(IExternalProvider provider, string query)
    {
        var answers = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.BadRequest));
        await using var app = await StartAsync(provider, answers, _ => { });
        using var browser = app.GetTestClient();
        browser.BaseAddress = Site;
        using var away = await browser.GetAsync("/away");
        string state = QueryHelpers.ParseQuery(away.Headers.Location!.Query)["state"].ToString();

        string back = $"/signin-{provider.Name.Wire()}{query.Replace("STATE", Uri.EscapeDataString(state))}";
        using var answer = await SendAsync(browser, back, away);
        return answer.Headers.Location?.ToString() ?? ((int)answer.StatusCode).ToString();
    }

    /// <summary>One get with the cookies an earlier answer set.</summary>
    private static async Task<HttpResponseMessage> SendAsync(HttpClient browser, string url,
        HttpResponseMessage earlier)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        var cookies = earlier.Headers.GetValues("Set-Cookie").Select(cookie => cookie.Split(';')[0]);
        request.Headers.Add("Cookie", string.Join("; ", cookies));
        return await browser.SendAsync(request);
    }

    /// <summary>A site with Identity's cookies and this provider, whose handler talks only to the test.</summary>
    private static async Task<WebApplication> StartAsync(IExternalProvider provider, StubHandler answers,
        Action<ClaimsPrincipal> onRead)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var auth = builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme);
        auth.AddIdentityCookies();
        provider.AddTo(auth);

        // The provider is the test: its answers come from here, and its published settings are given, not fetched.
        builder.Services.ConfigureAll<GoogleOptions>(options => options.BackchannelHttpHandler = answers);
        builder.Services.ConfigureAll<MicrosoftAccountOptions>(options => options.BackchannelHttpHandler = answers);
        builder.Services.ConfigureAll<OpenIdConnectOptions>(options =>
        {
            options.BackchannelHttpHandler = answers;
            options.Configuration = PublishedSettings();
        });

        var app = builder.Build();
        // A real server answers an error its host didn't handle; the test server would throw it at the test.
        app.Use(async (HttpContext context, RequestDelegate next) =>
        {
            try
            {
                await next(context);
            }
            catch (AuthenticationFailureException)
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            }
        });
        app.UseAuthentication();
        app.MapGet("/away", () => Results.Challenge(new AuthenticationProperties { RedirectUri = "/who" },
            [provider.Name.Wire()]));
        app.MapGet("/who", async (HttpContext context) =>
        {
            var said = await context.AuthenticateAsync(IdentityConstants.ExternalScheme);
            onRead(said.Principal!);
        });
        await app.StartAsync();
        return app;
    }

    /// <summary>What the provider answers: its tokens where a code is swapped, else the person's data.</summary>
    private static HttpResponseMessage AnswerOf(HttpRequestMessage request, string personJson, string idToken)
    {
        string body = request.Method == HttpMethod.Post
            ? $$"""{"access_token":"a-token","token_type":"Bearer","expires_in":3600,"id_token":"{{idToken}}"}"""
            : personJson;
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
    }

    /// <summary>What an OpenID Connect provider publishes about itself: LinkedIn's addresses and our key.</summary>
    private static OpenIdConnectConfiguration PublishedSettings()
    {
        var settings = new OpenIdConnectConfiguration
        {
            Issuer = Issuer,
            AuthorizationEndpoint = "https://www.linkedin.com/oauth/v2/authorization",
            TokenEndpoint = "https://www.linkedin.com/oauth/v2/accessToken",
            UserInfoEndpoint = "https://api.linkedin.com/v2/userinfo"
        };
        settings.SigningKeys.Add(SigningKey);
        return settings;
    }

    /// <summary>The signed id token with these claims; empty for a provider that sends none.</summary>
    private static string IdTokenOf(IDictionary<string, object>? claims, string nonce)
    {
        if (claims is null) return "";
        var token = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = "id",
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.RsaSha256),
            Claims = new Dictionary<string, object>(claims) { ["nonce"] = nonce }
        };
        return new JsonWebTokenHandler().CreateToken(token);
    }
}
