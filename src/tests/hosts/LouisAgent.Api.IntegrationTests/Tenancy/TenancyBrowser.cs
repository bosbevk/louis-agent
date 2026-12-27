using System.Net.Http.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.Tenants;
using LouisAgent.Core.Guardrails.Auth;
using Microsoft.Net.Http.Headers;

namespace LouisAgent.Api.IntegrationTests.Tenancy;

/// <summary>
/// One person's browser at one product's address: it keeps its cookies as a browser does, and every call says it is
/// the web app's own. A test can read the sign-in's cookie, and put another in its place.
/// </summary>
internal sealed class TenancyBrowser(HttpMessageHandler server, string address) : IDisposable
{
    /// <summary>The name Identity gives the sign-in's cookie.</summary>
    private const string SignInName = ".AspNetCore.Identity.Application";

    private readonly Dictionary<string, string> _cookies = [];
    private readonly HttpClient _client = new(server) { BaseAddress = new Uri($"http://{address}") };

    /// <summary>The sign-in's cookie; none when nobody is signed in.</summary>
    public string? SignIn
    {
        get => _cookies.GetValueOrDefault(SignInName);
        set => _cookies[SignInName] = value!;
    }

    /// <summary>Signs in with the password, which must work.</summary>
    public async Task SignInAsync(string person)
    {
        var login = new LoginBody(TenancyHost.EmailOf(person), TenancyHost.Password);
        using var response = await SendAsync(HttpMethod.Post, "/account/login?useCookies=true", login);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Chooses a tenant to work in, and gives back the answer.</summary>
    public Task<HttpResponseMessage> ChooseAsync(string? tenant) =>
        SendAsync(HttpMethod.Put, "/account/tenant", new ChooseTenantBody(tenant!));

    /// <summary>The ids of the tenants this person is offered here, in the order they are.</summary>
    public async Task<IReadOnlyList<string>> ListTenantsAsync()
    {
        using var response = await SendAsync(HttpMethod.Get, "/account/tenants");
        response.EnsureSuccessStatusCode();
        var reply = await response.Content.ReadFromJsonAsync<TenantChoicesReply>(AccountJson.Web);
        return [.. reply!.Tenants.Select(tenant => tenant.Id)];
    }

    /// <summary>
    /// Whose work the API takes a call for: the product and the tenant, or the answer's status when it takes none.
    /// </summary>
    public async Task<string> ReadScopeAsync(string? tenantHeader = null)
    {
        using var response = await SendAsync(HttpMethod.Get, TenancyHost.ScopePath, tenantHeader: tenantHeader);
        return response.IsSuccessStatusCode
            ? await response.Content.ReadAsStringAsync()
            : $"{(int)response.StatusCode}";
    }

    /// <summary>Sends one call as the web app would, and keeps the cookies its answer sets.</summary>
    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null,
        string? tenantHeader = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add(HostAuth.RequestedWithHeader, HostAuth.RequestedWithWeb);
        if (tenantHeader is not null) request.Headers.Add("X-Tenant", tenantHeader);
        if (_cookies.Count > 0)
            request.Headers.Add("Cookie", string.Join("; ", _cookies.Select(cookie => $"{cookie.Key}={cookie.Value}")));
        if (body is not null) request.Content = JsonContent.Create(body, body.GetType(), options: AccountJson.Web);

        var response = await _client.SendAsync(request);
        foreach (var cookie in SetBy(response)) Keep(cookie);
        return response;
    }

    /// <summary>The cookies an answer sets; one with an empty value takes a cookie away.</summary>
    public static IReadOnlyList<SetCookieHeaderValue> SetBy(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var set)
            ? [.. SetCookieHeaderValue.ParseList([.. set])]
            : [];

    /// <summary>Keeps a cookie, or drops the one it takes away.</summary>
    private void Keep(SetCookieHeaderValue cookie)
    {
        if (cookie.Value.Length > 0) _cookies[cookie.Name.ToString()] = cookie.Value.ToString();
        else _cookies.Remove(cookie.Name.ToString());
    }

    /// <summary>Closes the browser.</summary>
    public void Dispose() => _client.Dispose();
}
