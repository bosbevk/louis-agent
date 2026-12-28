using System.Net.Http.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.Addresses;

/// <summary>
/// One route that takes an email address, with how a browser sends one to it and what it answers for an address it can
/// take that no account has. Its name is the route's, so a failing test says which one.
/// </summary>
internal sealed record AddressRoute(
    string Name,
    int AnswerForPlain,
    int AnswerForAccented,
    Func<AccountsTestHost, string, Task<HttpResponseMessage>> SendAsync)
{
    /// <summary>The password every account here has.</summary>
    public const string Password = "Long-enough-1";

    /// <summary>The account that is signed in in the host's own browser.</summary>
    public const string SignedIn = "ann@example.com";

    /// <summary>Every route under <c>/account</c> that takes an address and answers with a status of its own.</summary>
    public static IEnumerable<AddressRoute> All =>
    [
        new("register", 200, 400, (host, address) =>
            PostAsync(host, "/account/register", new RegisterBody(address, Password))),
        new("login", 401, 401, (host, address) =>
            PostAsync(host, "/account/login?useCookies=true", new LoginBody(address, Password))),
        new("forgotPassword", 200, 200, (host, address) =>
            PostAsync(host, "/account/forgotPassword", new ForgotPasswordBody(address))),
        new("resetPassword", 400, 400, (host, address) =>
            PostAsync(host, "/account/resetPassword", new ResetPasswordBody(address, "Y29kZQ", Password))),
        new("resendConfirmationEmail", 200, 200, (host, address) =>
            PostAsync(host, "/account/resendConfirmationEmail", new ResendConfirmationBody(address))),
        new("passkeys/request-options", 200, 200, (host, address) =>
            host.PlainClient().PostAsync(
                $"/account/passkeys/request-options?email={Uri.EscapeDataString(address)}", null)),
        new("manage/info", 200, 400, (host, address) =>
            host.Client.PostAsJsonAsync("/account/manage/info", new InfoBody(address), AccountJson.Web)),
        new("confirmEmail", 200, 400, async (host, address) =>
            await host.PlainClient().GetAsync(await ChangeLinkAsync(host, address)))
    ];

    /// <summary>
    /// The link that changes a new account's address to this one, with a code Identity itself made for it.
    /// </summary>
    public static async Task<string> ChangeLinkAsync(AccountsTestHost host, string address)
    {
        string own = $"{Guid.NewGuid():N}@example.com";
        await host.SignUpAsync(host.NewBrowser(), own, Password);

        await using var scope = host.App.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AccountUser>>();
        var user = (await users.FindByEmailAsync(own))!;
        string code = await users.GenerateChangeEmailTokenAsync(user, address);
        return $"/account/confirmEmail?userId={user.Id}" +
               $"&code={System.Buffers.Text.Base64Url.EncodeToString(System.Text.Encoding.UTF8.GetBytes(code))}" +
               $"&changedEmail={Uri.EscapeDataString(address)}";
    }

    /// <summary>The route's name, as the test's own shows it.</summary>
    public override string ToString() => Name;

    /// <summary>Posts this from a browser nobody is signed in in.</summary>
    private static Task<HttpResponseMessage> PostAsync<TBody>(AccountsTestHost host, string route, TBody body) =>
        host.PlainClient().PostAsJsonAsync(route, body, AccountJson.Web);
}
