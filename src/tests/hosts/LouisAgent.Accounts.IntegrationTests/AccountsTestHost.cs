using System.Net.Http.Json;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.External;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Users;
using LouisAgent.Testing.Folders;
using LouisAgent.Testing.Logging;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Accounts.IntegrationTests;

/// <summary>
/// The accounts as <c>AccountsStartup</c> builds them, on a test server with no port and a database of the fixture's
/// own: the same services, middleware and routes a demo's program gets. The mail goes to <see cref="Mail"/>, so a
/// test can follow a confirmation link, and the client keeps the sign-in cookie between calls.
/// </summary>
internal sealed class AccountsTestHost : IAsyncDisposable
{
    /// <summary>
    /// The sign-in keys' folder of every host here, one of the tests' own, made once for the run: a start outside
    /// Development needs one.
    /// </summary>
    private static string KeysFolder { get; } = RunFolder.Make("accounts-test-keys-");

    public WebApplication App { get; }
    public HttpClient Client { get; }

    /// <summary>What was mailed, newest last: the link or code of each message.</summary>
    public CapturingEmailSender Mail { get; }

    /// <summary>Every line the host logged, down to its finest, but for the database's own.</summary>
    public KeptLog Log { get; }

    private AccountsTestHost(WebApplication app, CapturingEmailSender mail, KeptLog log)
    {
        App = app;
        Mail = mail;
        Log = log;
        Client = NewBrowser();
    }

    /// <summary>
    /// Starts the host on the fixture's database, with one product whose new accounts join this open tenant. A test
    /// about a host that doesn't start gives the log it reads, one about an upgrade the word that a copy was taken,
    /// one about several products the settings of the others, one about passkeys the most an account may have,
    /// one about two requests at once what stands between the host and its database, and one about Google's and
    /// LinkedIn's own handlers what answers in LinkedIn's place.
    /// </summary>
    public static async Task<AccountsTestHost> StartAsync(string database, string? openTenant = "home",
        Action<WebApplication>? map = null, KeptLog? log = null, string? copyTakenBefore = null,
        IReadOnlyDictionary<string, string?>? otherProducts = null, int? maxPasskeys = null,
        IInterceptor? between = null, HttpMessageHandler? providers = null)
    {
        var address = new SqlConnectionStringBuilder(TestDatabase.Url) { InitialCatalog = database };
        var mail = new CapturingEmailSender();
        log ??= new KeptLog();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.AddProvider(log).AddFilter<KeptLog>(null, LogLevel.Trace)
            .AddFilter<KeptLog>("Microsoft.EntityFrameworkCore", LogLevel.Warning);
        // Accounts belong to a product, so the host names one, at the test server's address.
        builder.Configuration.AddInMemoryCollection([
            KeyValuePair.Create<string, string?>("Products:test:Hosts:0", "localhost"),
            KeyValuePair.Create("Products:test:OpenTenant", openTenant),
            .. otherProducts ?? new Dictionary<string, string?>()
        ]);
        var accounts = new AccountsOptions
        {
            SqlUrl = address.ConnectionString,
            CopyTakenBefore = copyTakenBefore,
            SignInKeysDirectory = KeysFolder,
            MaxPasskeys = maxPasskeys
        };
        if (providers is not null)
        {
            accounts.Google = accounts.LinkedIn = new ProviderKeys { ClientId = "id", ClientSecret = "secret" };
            builder.Services.ConfigureAll<OpenIdConnectOptions>(options => options.BackchannelHttpHandler = providers);
        }

        builder.AddLouisAgentAccounts(accounts);
        if (between is not null)
            builder.Services.ConfigureDbContext<AccountsDbContext>(db => db.AddInterceptors(between));
        builder.Services.AddSingleton<IEmailSender<AccountUser>>(mail);
        var app = builder.Build();
        app.UseLouisAgentAccounts(ChildAccount.Host);
        app.MapLouisAgentAccounts();
        map?.Invoke(app);
        await app.StartAsync();

        return new AccountsTestHost(app, mail, log);
    }

    /// <summary>
    /// Registers, follows the confirmation link and signs in, so a test starts as a signed-in person.
    /// </summary>
    public Task SignUpAsync(string email, string password) => SignUpAsync(Client, email, password);

    /// <summary>The same, in a browser of the test's own.</summary>
    public async Task SignUpAsync(HttpClient browser, string email, string password)
    {
        var account = new RegisterBody(email, password);
        using var registered = await browser.PostAsJsonAsync("/account/register", account, AccountJson.Web);
        registered.EnsureSuccessStatusCode();
        using var confirmed = await browser.GetAsync(Mail.Links.Last());
        confirmed.EnsureSuccessStatusCode();
        await SignInAsync(browser, email, password);
    }

    /// <summary>Signs in an account that exists and is confirmed, keeping the cookie.</summary>
    public Task SignInAsync(string email, string password) => SignInAsync(Client, email, password);

    /// <summary>Signs in with the password, in this browser.</summary>
    public static async Task SignInAsync(HttpClient browser, string email, string password)
    {
        var login = new LoginBody(email, password);
        using var signedIn = await browser.PostAsJsonAsync("/account/login?useCookies=true", login, AccountJson.Web);
        signedIn.EnsureSuccessStatusCode();
    }

    /// <summary>Another person's browser: a client that keeps its own cookies and starts with none.</summary>
    public HttpClient NewBrowser() => new(new CookieHandler(App.GetTestServer().CreateHandler()))
    {
        BaseAddress = App.GetTestServer().BaseAddress
    };

    /// <summary>A client with no cookie at all, for what a stranger sees.</summary>
    public HttpClient PlainClient() => new(App.GetTestServer().CreateHandler())
    {
        BaseAddress = App.GetTestServer().BaseAddress
    };

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await App.StopAsync();
        await App.DisposeAsync();
    }

    /// <summary>Sends the cookies the server set, as a browser would; the test server's client doesn't.</summary>
    private sealed class CookieHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        private readonly System.Net.CookieContainer _jar = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string cookies = _jar.GetCookieHeader(request.RequestUri!);
            if (cookies.Length > 0) request.Headers.Add("Cookie", cookies);
            var response = await base.SendAsync(request, cancellationToken);
            if (response.Headers.TryGetValues("Set-Cookie", out var set))
                foreach (string header in set)
                    _jar.SetCookies(request.RequestUri!, header);
            return response;
        }
    }
}
