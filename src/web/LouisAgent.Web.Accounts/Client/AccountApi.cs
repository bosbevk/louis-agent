using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.Refusals;
using LouisAgent.Accounts.Contracts.Tenants;
using LouisAgent.Accounts.Contracts.TwoFactor;
using LouisAgent.Api.Contracts;

namespace LouisAgent.Web.Accounts.Client;

/// <summary>
/// How the browser app talks to the <c>/account</c> routes, which the same API serves: register and confirm, sign in
/// and out with the cookie, forgot and reset, the profile, the tenants to choose from, and the providers. Every call
/// carries the header that makes the cookie count (<see cref="ApiHeaders"/>); a refusal is an
/// <see cref="AccountApiException"/> with what the route said.
/// </summary>
/// <remarks>
/// Gateway (Fowler, PoEAA), as <c>AgentApi</c> is for the agent's routes: one class knows the addresses, the header,
/// the error shape and the wire's options, and every page goes through it. The bodies and replies are the contracts'
/// records (ADR 0045).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
public sealed class AccountApi(HttpClient http)
{
    /// <summary>
    /// Who is signed in, or null when nobody is (a 401) or the instance has no accounts (a 404, or its own page).
    /// </summary>
    public async Task<AccountInfo?> MeAsync()
    {
        using var response = await SendAsync(HttpMethod.Get, "account/me", refuse: false);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.NotFound) return null;
        await ThrowIfRefusedAsync(response);
        if (!IsFromTheAccountRoutes(response)) return null;
        return await response.Content.ReadFromJsonAsync<AccountInfo>(AccountJson.Web);
    }

    /// <summary>
    /// Whether this instance has accounts at all: the providers' list answers, or there's no such route (a 404, or the
    /// host's own page). One with accounts and no product at this address says so in its 404; any other refusal says
    /// neither, and is thrown.
    /// </summary>
    public async Task<bool> EnabledAsync()
    {
        using var response = await SendAsync(HttpMethod.Get, "account/providers", refuse: false);
        if (response.StatusCode is HttpStatusCode.NotFound)
            return AccountProblem.Read(await response.Content.ReadAsStringAsync()).Is(AccountRefusal.NoProductHere);
        await ThrowIfRefusedAsync(response);
        return IsFromTheAccountRoutes(response);
    }

    /// <summary>
    /// Whether a call failed without an answer to go by: refused, never arrived, given up on, or not to be read. A part
    /// that only shows something then shows nothing, and the page goes on.
    /// </summary>
    internal static bool IsNoAnswer(Exception failure) =>
        failure is AccountApiException or HttpRequestException or OperationCanceledException or JsonException;

    /// <summary>
    /// The account routes answer JSON. A host without them answers its own page to an address it doesn't map, so a
    /// page is no accounts, never an answer to read.
    /// </summary>
    private static bool IsFromTheAccountRoutes(HttpResponseMessage response) =>
        response.Content.Headers.ContentType?.MediaType?.EndsWith("json", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Makes an account; its email is confirmed before it can sign in.</summary>
    public Task RegisterAsync(RegisterBody body) => PostAsync("account/register", body);

    /// <summary>Signs in with the cookie; a refusal carries Identity's code (Failed, LockedOut, NotAllowed).</summary>
    public Task LoginAsync(LoginBody body) => PostAsync("account/login?useCookies=true", body);

    /// <summary>Signs out, dropping the cookie.</summary>
    public Task LogoutAsync() => PostAsync("account/logout", null);

    /// <summary>
    /// Sends the code that is left after a provider's sign-in; a refusal carries Identity's word for it.
    /// </summary>
    public Task SignInWithCodeAsync(ExternalCodeBody body) => PostAsync("account/external/code", body);

    /// <summary>Sends the confirmation email again.</summary>
    public Task ResendConfirmationAsync(ResendConfirmationBody body) =>
        PostAsync("account/resendConfirmationEmail", body);

    /// <summary>Follows a confirmation link's parts: the API answers plain text, which nobody needs to read.</summary>
    public async Task ConfirmEmailAsync(string userId, string code, string? changedEmail)
    {
        string url = $"account/confirmEmail?userId={Uri.EscapeDataString(userId)}&code={Uri.EscapeDataString(code)}";
        if (changedEmail is not null) url += $"&changedEmail={Uri.EscapeDataString(changedEmail)}";
        using var _ = await SendAsync(HttpMethod.Get, url);
    }

    /// <summary>Asks for a reset link by email.</summary>
    public Task ForgotPasswordAsync(ForgotPasswordBody body) => PostAsync("account/forgotPassword", body);

    /// <summary>Sets a new password with the code the reset link carried.</summary>
    public Task ResetPasswordAsync(ResetPasswordBody body) => PostAsync("account/resetPassword", body);

    /// <summary>A new email (confirmed again) or a new password with the old one.</summary>
    public Task ChangeInfoAsync(InfoBody body) => PostAsync("account/manage/info", body);

    /// <summary>Changes the profile, and hands back the account as it is now.</summary>
    public async Task<AccountInfo> UpdateProfileAsync(ProfileBody body)
    {
        using var response = await SendAsync(HttpMethod.Put, "account/profile", body);
        return await ReadAsync<AccountInfo>(response);
    }

    /// <summary>The person's own tenants at this product, by name, and which one they are in.</summary>
    public async Task<TenantChoicesReply> ReadTenantsAsync()
    {
        using var response = await SendAsync(HttpMethod.Get, "account/tenants");
        return await ReadAsync<TenantChoicesReply>(response);
    }

    /// <summary>
    /// Works in this tenant from the next call on; one that isn't the person's here now is refused with a 404.
    /// </summary>
    public async Task ChooseTenantAsync(ChooseTenantBody body)
    {
        using var _ = await SendAsync(HttpMethod.Put, "account/tenant", body);
    }

    /// <summary>Deletes the signed-in person's account.</summary>
    public async Task DeleteAccountAsync()
    {
        using var _ = await SendAsync(HttpMethod.Delete, "account");
    }

    /// <summary>Takes a provider off the account; the last way in is refused without a password.</summary>
    public async Task UnlinkAsync(string provider)
    {
        using var _ = await SendAsync(HttpMethod.Delete, $"account/external/{Uri.EscapeDataString(provider)}");
    }

    /// <summary>A first password for an account that came in through a provider.</summary>
    public Task SetPasswordAsync(SetPasswordBody body) => PostAsync("account/password", body);

    /// <summary>The options the browser needs to make a passkey, as Identity wrote them.</summary>
    public async Task<string> PasskeyCreationOptionsAsync()
    {
        using var response = await SendAsync(HttpMethod.Post, "account/passkeys/options");
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>Keeps the passkey the browser made.</summary>
    public Task AddPasskeyAsync(PasskeyBody body) => PostAsync("account/passkeys", body);

    /// <summary>The passkeys on the account; none when the reply is empty.</summary>
    public async Task<PasskeysReply> PasskeysAsync()
    {
        using var response = await SendAsync(HttpMethod.Get, "account/passkeys");
        return await response.Content.ReadFromJsonAsync<PasskeysReply>(AccountJson.Web) ?? new PasskeysReply([]);
    }

    /// <summary>Takes a passkey off the account.</summary>
    public async Task RemovePasskeyAsync(string id)
    {
        using var _ = await SendAsync(HttpMethod.Delete, $"account/passkeys/{Uri.EscapeDataString(id)}");
    }

    /// <summary>The options the browser needs to sign in with a passkey; the email narrows them to one person's.</summary>
    public async Task<string> PasskeyRequestOptionsAsync(string? email)
    {
        string url = "account/passkeys/request-options";
        if (!string.IsNullOrWhiteSpace(email)) url += $"?email={Uri.EscapeDataString(email.Trim())}";
        using var response = await SendAsync(HttpMethod.Post, url);
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>Signs in with the credential the browser got; a refusal carries Identity's code.</summary>
    public Task PasskeyLoginAsync(PasskeyLoginBody body) => PostAsync("account/passkeys/login", body);

    /// <summary>Two-factor's state, or a change to it: an empty body only reads.</summary>
    public async Task<TwoFactorReply> TwoFactorAsync(TwoFactorBody body)
    {
        using var response = await SendAsync(HttpMethod.Post, "account/manage/2fa", body);
        return await ReadAsync<TwoFactorReply>(response);
    }

    /// <summary>
    /// The key for a new authenticator app, and the proposal to send back with its first code. The old app stays until
    /// then.
    /// </summary>
    public async Task<AuthenticatorProposalReply> ProposeAuthenticatorAsync()
    {
        using var response = await SendAsync(HttpMethod.Post, "account/authenticator");
        return await ReadAsync<AuthenticatorProposalReply>(response);
    }

    /// <summary>Puts the proposed app in the old one's place, and hands back the new recovery codes.</summary>
    public async Task<TwoFactorReply> ConfirmAuthenticatorAsync(ConfirmAuthenticatorBody body)
    {
        using var response = await SendAsync(HttpMethod.Post, "account/authenticator/confirm", body);
        return await ReadAsync<TwoFactorReply>(response);
    }

    /// <summary>The sign-in providers this instance offers; one with no accounts offers none.</summary>
    public async Task<ProvidersReply> ProvidersAsync()
    {
        using var response = await SendAsync(HttpMethod.Get, "account/providers");
        if (!IsFromTheAccountRoutes(response)) return new ProvidersReply([]);
        return await ReadAsync<ProvidersReply>(response);
    }

    /// <summary>What an answer holds; one that holds nothing can't be read, as one that is no JSON can't.</summary>
    private static async Task<T> ReadAsync<T>(HttpResponseMessage response) where T : class =>
        await response.Content.ReadFromJsonAsync<T>(AccountJson.Web) ?? throw new JsonException();

    /// <summary>One post whose reply nobody needs to read.</summary>
    private async Task PostAsync(string url, object? body)
    {
        using var _ = await SendAsync(HttpMethod.Post, url, body);
    }

    /// <summary>One call with the header, the body as JSON, and a refusal thrown with what the route said.</summary>
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null,
        bool refuse = true)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Add(ApiHeaders.RequestedWith, ApiHeaders.RequestedWithWeb);
        if (body is not null) request.Content = JsonContent.Create(body, options: AccountJson.Web);
        var response = await http.SendAsync(request);
        if (refuse) await ThrowIfRefusedAsync(response);
        return response;
    }

    /// <summary>A status outside 2xx becomes the exception the pages read.</summary>
    private static async Task ThrowIfRefusedAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        var problem = AccountProblem.Read(await response.Content.ReadAsStringAsync());
        response.Dispose();
        throw new AccountApiException(response.StatusCode, problem);
    }
}
