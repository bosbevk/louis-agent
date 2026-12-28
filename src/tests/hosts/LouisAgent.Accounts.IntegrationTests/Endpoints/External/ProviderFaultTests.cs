using System.Net;
using System.Net.Http.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.IntegrationTests.Endpoints.Passkeys;
using LouisAgent.Accounts.IntegrationTests.Endpoints.Requests;
using LouisAgent.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static LouisAgent.Accounts.IntegrationTests.ScriptedProvider;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.External;

/// <summary>
/// What a browser is told when a sign-in through a provider can't go on: the provider can't be reached, the person
/// says no there, or the database fails. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class ProviderFaultTests
{
    private const string Database = "puls_accounts_test_provider_fault";

    /// <summary>The site over https, which a provider's own cookies need.</summary>
    private const string Site = "https://localhost";

    private readonly BeforeACommandInterceptor _commands = new();
    private Func<HttpResponseMessage> _providersAnswer = () => new HttpResponseMessage(HttpStatusCode.NotFound);
    private AccountsTestHost _host = null!;

    [OneTimeSetUp]
    public async Task Start()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await AccountsTestHost.StartAsync(Database, map: app =>
        {
            ServerAnswers.Map(app);
            ScriptedProvider.Map(app);
        }, between: _commands, providers: new StubHandler(_ => _providersAnswer()));
    }

    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    [TearDown]
    public void LetEveryCommandThrough() => _commands.Before = null;

    /// <summary>
    /// LinkedIn's own description of itself can't be read, as it answers an error or not at all: the person is on the
    /// page they started from, told it didn't work, and the host has logged which provider it was.
    /// </summary>
    [TestCase(false, "/login?failed=external")]
    [TestCase(true, "/profile?failed=link")]
    public async Task AProviderThatCantBeReached_SendsNobodyOff(bool link, string landing)
    {
        _providersAnswer = link
            ? () => throw new HttpRequestException("no connection")
            : () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        using var browser = _host.NewBrowser();
        await _host.SignUpAsync(browser, $"unreached-{link}@example.com", "Long-enough-1");
        int before = LinesAboutLinkedIn();

        using var answer = await browser.GetAsync($"{Site}/account/external/linkedin?link={link}");

        string said = await answer.Content.ReadAsStringAsync();
        Assert.That(answer.Headers.Location?.ToString(), Is.EqualTo(landing), said);
        Assert.That(LinesAboutLinkedIn(), Is.EqualTo(before + 1));
    }

    /// <summary>Somebody signed in who starts to link a provider and says no there is back on their profile.</summary>
    [Test]
    public async Task ANoWhileLinking_GoesBackToTheProfile()
    {
        using var browser = _host.NewBrowser();
        await _host.SignUpAsync(browser, "says-no@example.com", "Long-enough-1");
        using var away = await browser.GetAsync($"{Site}/account/external/google?link=true");
        string state = QueryHelpers.ParseQuery(away.Headers.Location!.Query)["state"].ToString();

        using var back = await browser.GetAsync(
            $"{Site}/signin-google?error=access_denied&state={Uri.EscapeDataString(state)}");

        Assert.That(back.Headers.Location?.ToString(), Is.EqualTo("/profile?failed=link"));
        Assert.That(await IdOfAsync(browser), Is.Not.Empty, "still signed in");
    }

    /// <summary>
    /// A database that fails as the login is saved is the host's error, for a link and for a new account alike.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task ADatabaseThatFails_IsNoRefusedLogin(bool link)
    {
        using var browser = _host.NewBrowser();
        var answer = ScriptedAnswer.Proving("google", $"fails-{link}", $"fails-new-{link}@example.com");
        if (link)
        {
            await _host.SignUpAsync(browser, "fails@example.com", "Long-enough-1");
            answer = answer with { Xsrf = await IdOfAsync(browser) };
        }

        _commands.Before = command => IsLoginSaved(command) ? FailAsync() : Task.CompletedTask;

        using var back = await ComeBackAsync(browser, answer, link: link);

        Assert.That((int)back.StatusCode, Is.EqualTo(500), back.Headers.Location?.ToString());
    }

    /// <summary>An account that is deleted right before its new login is saved is a no, not the host's error.</summary>
    [Test]
    public async Task AnAccountThatGoesDuringItsLink_IsANo()
    {
        using var browser = _host.NewBrowser();
        await _host.SignUpAsync(browser, "goes-linking@example.com", "Long-enough-1");
        string id = await IdOfAsync(browser);
        _commands.Before = async command =>
        {
            if (!IsLoginSaved(command)) return;
            await using var db = Open(Database);
            await db.Users.Where(user => user.Id == id).ExecuteDeleteAsync();
        };

        using var back = await ComeBackAsync(browser, new ScriptedAnswer("google", "goes", Xsrf: id), link: true);

        string said = await back.Content.ReadAsStringAsync();
        Assert.That(back.Headers.Location?.ToString(), Is.EqualTo("/profile?failed=link"), said);
    }

    /// <summary>How many errors in the host's log say that LinkedIn's sign-in couldn't start.</summary>
    private int LinesAboutLinkedIn() =>
        _host.Log.LinesFrom(LogLevel.Error).Count(line => line.Contains("Signing in through linkedin couldn't start"));

    private static bool IsLoginSaved(string command) => command.Contains("INSERT INTO [AspNetUserLogins]");

    /// <summary>An error of SQL Server's own.</summary>
    private static async Task FailAsync()
    {
        await using var db = Open(Database);
        await db.Database.ExecuteSqlRawAsync("THROW 50000, 'The database is out of order.', 1");
    }

    private static async Task<string> IdOfAsync(HttpClient browser) =>
        (await browser.GetFromJsonAsync<AccountInfo>("/account/me", AccountJson.Web))!.UserId;
}
