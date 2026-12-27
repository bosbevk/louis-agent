using System.Net;
using System.Net.Http.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.IntegrationTests.Endpoints.Passkeys;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.Requests;

/// <summary>
/// One address that two people ask for at the same moment is one person's, and the other is answered as somebody who
/// came later. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class SameMomentTests
{
    private const string Database = "puls_accounts_test_same_moment";
    private const string Password = "Long-enough-1";

    private readonly BeforeACommandInterceptor _commands = new();
    private AccountsTestHost _host = null!;

    [OneTimeSetUp]
    public async Task Start()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await AccountsTestHost.StartAsync(Database, map: ServerAnswers.Map, between: _commands);
    }

    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    [TearDown]
    public void LetEveryCommandThrough() => _commands.Before = null;

    /// <summary>Two register with one address: the second to be saved reads what a third one does.</summary>
    [Test]
    public async Task TwoWhoRegisterOneAddress_AreAnsweredAsOneAfterTheOther()
    {
        var taken = Before("INSERT INTO [AspNetUsers]", () => RegisterAsync("same@example.com"));

        var late = await RegisterAsync("same@example.com");

        var first = await taken;
        var third = await RegisterAsync("same@example.com");
        Assert.That(first.Status, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(late, Is.EqualTo(third));
        Assert.That(third.Status, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    /// <summary>An address registered while somebody else's change to it is saved stays the new account's.</summary>
    [Test]
    public async Task AnAddressTakenWhileAChangeToItIsSaved_StaysTheOthers()
    {
        await _host.SignUpAsync("changes@example.com", Password);
        var change = new InfoBody("wanted@example.com");
        using var asked = await _host.Client.PostAsJsonAsync("/account/manage/info", change, AccountJson.Web);
        asked.EnsureSuccessStatusCode();
        string link = _host.Mail.Links.Last();
        var taken = Before("UPDATE [AspNetUsers]", () => RegisterAsync("wanted@example.com"));

        using var confirmed = await _host.Client.GetAsync(link);

        string said = await confirmed.Content.ReadAsStringAsync();
        Assert.That((await taken).Status, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((int)confirmed.StatusCode, Is.EqualTo(401), said);
        var me = await _host.Client.GetFromJsonAsync<AccountInfo>("/account/me", AccountJson.Web);
        Assert.That(me!.Email, Is.EqualTo("changes@example.com"));
    }

    /// <summary>Does this once, right before the first command with these words, and gives what it answered.</summary>
    private Task<T> Before<T>(string words, Func<Task<T>> work)
    {
        var done = new TaskCompletionSource<T>();
        int met = 0;
        _commands.Before = async command =>
        {
            if (!command.Contains(words) || Interlocked.Increment(ref met) != 1) return;
            done.SetResult(await work());
        };
        return done.Task;
    }

    /// <summary>Registers this address, and gives the status and the whole answer.</summary>
    private async Task<(HttpStatusCode Status, string Said)> RegisterAsync(string email)
    {
        using var stranger = _host.PlainClient();
        using var answer = await stranger.PostAsJsonAsync("/account/register", new RegisterBody(email, Password),
            AccountJson.Web);
        return (answer.StatusCode, await answer.Content.ReadAsStringAsync());
    }
}
