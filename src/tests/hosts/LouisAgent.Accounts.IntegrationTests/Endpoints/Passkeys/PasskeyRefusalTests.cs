using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.IntegrationTests.Endpoints.Requests;
using Microsoft.EntityFrameworkCore;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.Passkeys;

/// <summary>
/// A passkey that can't be taken is a plain no, whatever was sent and whatever it was sent after: the sign-in says
/// the same for each, and nothing is kept. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class PasskeyRefusalTests
{
    private const string Database = "puls_accounts_test_passkey_refusal";
    private const string Origin = "http://localhost", Password = "Long-enough-1", Ann = "ann@example.com";

    /// <summary>The whole answer to a sign-in with a passkey that can't be taken.</summary>
    private const string Refusal =
        """{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.2","title":"Unauth""" +
        """orized","status":401,"detail":"Failed"}""";

    /// <summary>What the browser asked for before it sent the credential.</summary>
    private const string Nothing = "nothing", ToAdd = "to add one", ToSignIn = "to sign in";

    /// <summary>Every credential here that no route may take, by what is wrong with it.</summary>
    private static readonly string[] Wrong =
    [
        "any text", "null", "a number", "a list", "an empty object", "cut off", "nested deep", "nested deep inside",
        "very long", "no response", "another type", "an id that is no base64", "a very long id", "half a letter",
        "client data that is no JSON", "authenticator data cut off", "an attestation cut off", "a wrong signature",
        "a person who isn't there", "of nobody", "for other options"
    ];

    private readonly BeforeACommandInterceptor _commands = new();
    private readonly SoftwareAuthenticator _anns = new();
    private AccountsTestHost _host = null!;
    private string _annsId = "";

    [OneTimeSetUp]
    public async Task StartWithAPasskey()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await AccountsTestHost.StartAsync(Database, map: ServerAnswers.Map, between: _commands);
        _host.Client.DefaultRequestHeaders.Add("Origin", Origin);
        _annsId = await SignUpWithPasskeyAsync(_host.Client, Ann, _anns);
    }

    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        _anns.Dispose();
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    [TearDown]
    public void LetEveryCommandThrough() => _commands.Before = null;

    /// <summary>Signing in: one and the same no, nobody is signed in, and the next good one still works.</summary>
    [Test, Combinatorial]
    public async Task ASignInThatCantBeTaken_GetsOneAnswer(
        [Values(Nothing, ToAdd, ToSignIn)] string asked, [ValueSource(nameof(Wrong))] string credential)
    {
        using var browser = Browser();
        // Only somebody signed in can ask to add one, and signing out would take back what was asked.
        if (asked == ToAdd) await AccountsTestHost.SignInAsync(browser, Ann, Password);
        string options = await AskAsync(browser, asked);

        using var answer = await SignInAsync(browser, WrongOne(credential, options, signIn: true));

        string said = await answer.Content.ReadAsStringAsync();
        using var me = await browser.GetAsync("/account/me");
        using var next = await SignInAsync(browser, SignedBy(_anns, await AskAsync(browser, ToSignIn), _annsId));
        Assert.Multiple(() =>
        {
            Assert.That((int)answer.StatusCode, Is.EqualTo(401), said);
            Assert.That(said, Is.EqualTo(Refusal));
            Assert.That(me.IsSuccessStatusCode, Is.EqualTo(asked == ToAdd), "signed in only if it was before");
            Assert.That(next.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the next good one");
        });
    }

    /// <summary>Adding one: refused in our words, nothing is kept, and the person stays signed in.</summary>
    [Test, Combinatorial]
    public async Task APasskeyThatCantBeTaken_IsntAdded(
        [Values(Nothing, ToAdd, ToSignIn)] string asked, [ValueSource(nameof(Wrong))] string credential)
    {
        string options = await AskAsync(_host.Client, asked);
        string wrong = WrongOne(credential, options, signIn: false);

        using var answer = await _host.Client.PostAsJsonAsync("/account/passkeys", new PasskeyBody(wrong, "Laptop"),
            AccountJson.Web);

        string said = await answer.Content.ReadAsStringAsync();
        Assert.That((int)answer.StatusCode, Is.EqualTo(400), said);
        Assert.That(said, Does.Contain("The passkey couldn't be added: "));
        Assert.That(await ListAsync(_host.Client), Is.EqualTo(new[] { _anns.CredentialId }));
    }

    /// <summary>
    /// A passkey's name can be as long as a person's own: one longer is refused before the credential is looked at, so
    /// the same one is kept under a shorter name.
    /// </summary>
    [Test]
    public async Task APasskeysName_HasALimit()
    {
        using var browser = Browser();
        using var authenticator = new SoftwareAuthenticator();
        await _host.SignUpAsync(browser, "names@example.com", Password);
        string credential = authenticator.Create(await AskAsync(browser, ToAdd), Origin);

        using var tooLong = await AddAsync(browser, credential, new string('n', 257));
        string said = await tooLong.Content.ReadAsStringAsync();
        string[] kept = await ListAsync(browser);
        using var atTheLimit = await AddAsync(browser, credential, new string('n', 256));

        Assert.That((int)tooLong.StatusCode, Is.EqualTo(400), said);
        Assert.That(said, Does.Contain("""{"Name":["A name is at most 256 characters."]}"""));
        Assert.That(kept, Is.Empty);
        Assert.That(atTheLimit.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    /// <summary>What the browser asked for answers once: sent again, the same credential signs nobody in.</summary>
    [Test]
    public async Task ACredentialSentTwice_SignsInOnce()
    {
        using var browser = Browser();
        string credential = SignedBy(_anns, await AskAsync(browser, ToSignIn), _annsId);
        using var first = await SignInAsync(browser, credential);
        using var signedOut = await browser.PostAsync("/account/logout", null);

        using var second = await SignInAsync(browser, credential);

        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(await second.Content.ReadAsStringAsync(), Is.EqualTo(Refusal));
    }

    /// <summary>
    /// The passkey, or the whole account, goes while its sign-in is under way, right before each question the sign-in
    /// asks the database in turn. It ends in the same no, or in a sign-in that was done before, and nothing comes back.
    /// </summary>
    [TestCase("DELETE FROM AspNetUserPasskeys WHERE UserId = {0}")]
    [TestCase("DELETE FROM AspNetUsers WHERE Id = {0}")]
    public async Task WhatGoesDuringItsSignIn_StaysGone(string removal)
    {
        var answers = new List<HttpStatusCode>();
        for (int at = 1; at == 1 || answers.Count == at - 1; at++)
        {
            using var authenticator = new SoftwareAuthenticator();
            using var person = Browser();
            string email = $"goes-{removal.Length}-{at}@example.com";
            string id = await SignUpWithPasskeyAsync(person, email, authenticator);
            using var browser = Browser();
            string credential = SignedBy(authenticator, await AskAsync(browser, ToSignIn), id);
            bool reached = await RemoveBeforeAsync(at, removal, id, async () =>
            {
                using var answer = await SignInAsync(browser, credential);
                string said = await answer.Content.ReadAsStringAsync();
                answers.Add(answer.StatusCode);
                Assert.That(said, Is.EqualTo(answer.IsSuccessStatusCode ? "" : Refusal), $"before question {at}");
            });

            if (!reached) break;
            await using var db = Open(Database);
            Assert.That(db.UserPasskeys.Count(passkey => passkey.UserId == id), Is.Zero, $"before question {at}");
        }

        Assert.That(answers.Take(3), Is.All.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(answers.Last(), Is.EqualTo(HttpStatusCode.OK), "the last had nothing taken away");
    }

    /// <summary>An account that goes while a passkey is added to it leaves a no, and no passkey.</summary>
    [Test]
    public async Task AnAccountThatGoesDuringAnAdd_LeavesNoPasskey()
    {
        var answers = new List<HttpStatusCode>();
        for (int at = 1; at == 1 || answers.Count == at - 1; at++)
        {
            using var authenticator = new SoftwareAuthenticator();
            using var person = Browser();
            await _host.SignUpAsync(person, $"goes-adding-{at}@example.com", Password);
            string id = await IdOfAsync(person);
            string credential = authenticator.Create(await AskAsync(person, ToAdd), Origin);
            bool reached = await RemoveBeforeAsync(at, "DELETE FROM AspNetUsers WHERE Id = {0}", id, async () =>
            {
                using var answer = await person.PostAsJsonAsync("/account/passkeys",
                    new PasskeyBody(credential, "Laptop"), AccountJson.Web);
                answers.Add(answer.StatusCode);
                Assert.That((int)answer.StatusCode, Is.AnyOf(204, 401),
                    $"before question {at}: {await answer.Content.ReadAsStringAsync()}");
            });
            if (!reached) break;
        }

        Assert.That(answers.First(), Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>One passkey that two people add at the same moment is one person's; the other reads a no.</summary>
    [Test]
    public async Task OnePasskeyAddedByTwoAtOnce_IsOnePersons()
    {
        using var authenticator = new SoftwareAuthenticator();
        using var first = Browser();
        using var second = Browser();
        await _host.SignUpAsync(first, "first@example.com", Password);
        await _host.SignUpAsync(second, "second@example.com", Password);
        string firsts = authenticator.Create(await AskAsync(first, ToAdd), Origin);
        string seconds = authenticator.Create(await AskAsync(second, ToAdd), Origin);
        int saves = 0;
        _commands.Before = async command =>
        {
            if (!command.Contains("INSERT INTO [AspNetUserPasskeys]") || Interlocked.Increment(ref saves) != 1) return;
            using var added = await AddAsync(second, seconds);
            Assert.That(added.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        };

        using var refused = await AddAsync(first, firsts);

        string said = await refused.Content.ReadAsStringAsync();
        Assert.That((int)refused.StatusCode, Is.EqualTo(400), said);
        Assert.That(said, Does.Contain("ConcurrencyFailure"), "Identity's own word for it");
        Assert.That(await ListAsync(first), Is.Empty);
        Assert.That(await ListAsync(second), Is.EqualTo(new[] { authenticator.CredentialId }));
    }

    /// <summary>
    /// A database that doesn't answer is the host's trouble, never a wrong passkey, and what the database said stays
    /// with the host: it fails, or has no connection left to give.
    /// </summary>
    [Test, Combinatorial]
    public async Task ADatabaseThatDoesntAnswer_IsNoWrongPasskey([Values] bool signIn, [Values] bool noConnection)
    {
        using var browser = Browser();
        await AccountsTestHost.SignInAsync(browser, Ann, Password);
        using var authenticator = new SoftwareAuthenticator();
        string options = await AskAsync(browser, signIn ? ToSignIn : ToAdd);
        // The one question only the check of a credential asks.
        _commands.Before = command => command.Contains("[AspNetUserPasskeys]")
            ? noConnection ? RunOutOfConnectionsAsync() : FailAsync()
            : Task.CompletedTask;

        using var answer = signIn
            ? await SignInAsync(browser, SignedBy(_anns, options, _annsId))
            : await AddAsync(browser, authenticator.Create(options, Origin));

        Assert.That((int)answer.StatusCode, Is.EqualTo(500), await answer.Content.ReadAsStringAsync());
    }

    /// <summary>Runs this with the removal done right before one of its questions; whether it got that far.</summary>
    private async Task<bool> RemoveBeforeAsync(int question, string removal, string id, Func<Task> run)
    {
        int asked = 0;
        _commands.Before = async _ =>
        {
            if (Interlocked.Increment(ref asked) != question) return;
            await using var db = Open(Database);
            db.Database.SetCommandTimeout(TimeSpan.FromSeconds(1));
            try
            {
                await db.Database.ExecuteSqlRawAsync(removal, id);
            }
            catch (Microsoft.Data.SqlClient.SqlException)
            {
                // The request holds the account's row by now, so it can't go before the request is done.
            }
        };
        await run();
        _commands.Before = null;
        return asked >= question;
    }

    /// <summary>An error of SQL Server's own.</summary>
    private static async Task FailAsync()
    {
        await using var db = Open(Database);
        await db.Database.ExecuteSqlRawAsync("THROW 50000, 'The database is out of order.', 1");
    }

    /// <summary>What the SQL client says when every connection it may open is in use.</summary>
    private static async Task RunOutOfConnectionsAsync()
    {
        var one = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(Url) { MaxPoolSize = 1, ConnectTimeout = 1 };
        await using var used = new Microsoft.Data.SqlClient.SqlConnection(one.ConnectionString);
        await used.OpenAsync();
        await using var none = new Microsoft.Data.SqlClient.SqlConnection(one.ConnectionString);
        await none.OpenAsync();
    }

    /// <summary>The credential with this wrong with it, made for the options where that is what it takes.</summary>
    private string WrongOne(string wrong, string options, bool signIn)
    {
        using var stranger = new SoftwareAuthenticator();
        string real = signIn ? SignedBy(_anns, options, _annsId) : stranger.Create(options, Origin);
        string deep = new string('[', 5000) + new string(']', 5000);
        return wrong switch
        {
            "any text" => "not a credential at all, 100% sure \u0000 \uffff",
            "null" => "null",
            "a number" => "12",
            "a list" => "[1,2,3]",
            "an empty object" => "{}",
            "cut off" => real[..(real.Length / 2)],
            "nested deep" => deep,
            "nested deep inside" => real.Replace("\"clientExtensionResults\":{}",
                $"\"clientExtensionResults\":{{\"a\":{deep}}}"),
            "very long" => real + new string(' ', 200_000),
            "no response" => With(real, "response", null),
            "another type" => With(real, "type", "password"),
            "an id that is no base64" => With(real, "id", "%%%"),
            "a very long id" => With(real, "id", new string('A', 40_000)),
            "half a letter" => real.Replace("public-key", @"\ud800"),
            "client data that is no JSON" => WithResponse(real, "clientDataJSON", "AAAA"),
            "authenticator data cut off" => WithResponse(real, "authenticatorData", "AAAA", "attestationObject"),
            "an attestation cut off" => WithResponse(real, "attestationObject", "o2NmbXRk", "authenticatorData"),
            "a wrong signature" => WithResponse(real, "signature", "MAYCAQECAQE", "attestationObject"),
            "a person who isn't there" => WithResponse(real, "userHandle", "bm9ib2R5AP__", "attestationObject"),
            "of nobody" => signIn ? SignedBy(stranger, options, _annsId) : With(real, "id", "AAAA"),
            _ => signIn ? SignedBy(_anns, MadeUp, _annsId) : stranger.Create(MadeUp, Origin)
        };
    }

    /// <summary>Options no host of ours handed out, enough of them for a credential to answer.</summary>
    private const string MadeUp = """{"challenge":"AAAA","rpId":"localhost","rp":{"id":"localhost"}}""";

    /// <summary>The credential with this field changed, or left out.</summary>
    private static string With(string credential, string field, string? value)
    {
        var changed = JsonNode.Parse(credential)!.AsObject();
        changed.Remove(field);
        if (value is not null) changed[field] = value;
        return changed.ToJsonString();
    }

    /// <summary>The credential with a part of its response changed: this, or what that kind has instead.</summary>
    private static string WithResponse(string credential, string part, string value, string? instead = null)
    {
        var changed = JsonNode.Parse(credential)!.AsObject();
        var response = changed["response"]!.AsObject();
        response[response.ContainsKey(part) ? part : instead!] = value;
        return changed.ToJsonString();
    }

    /// <summary>Asks for what comes before a credential; made-up options where the browser asks for nothing.</summary>
    private static async Task<string> AskAsync(HttpClient browser, string asked)
    {
        if (asked == Nothing) return MadeUp;
        string route = asked == ToAdd ? "options" : "request-options";
        using var options = await browser.PostAsync($"/account/passkeys/{route}", null);
        options.EnsureSuccessStatusCode();
        string given = await options.Content.ReadAsStringAsync();
        // The two kinds name the site in their own place; a credential for the wrong kind still needs it.
        var both = JsonNode.Parse(given)!.AsObject();
        both["rpId"] = "localhost";
        both["rp"] = new JsonObject { ["id"] = "localhost" };
        return both.ToJsonString();
    }

    /// <summary>What the browser sends to sign in with this passkey.</summary>
    private static string SignedBy(SoftwareAuthenticator authenticator, string options, string userId) =>
        authenticator.Get(options, Origin,
            System.Buffers.Text.Base64Url.EncodeToString(System.Text.Encoding.UTF8.GetBytes(userId)));

    private static Task<HttpResponseMessage> SignInAsync(HttpClient browser, string credential) =>
        browser.PostAsJsonAsync("/account/passkeys/login", new PasskeyLoginBody(credential), AccountJson.Web);

    private static Task<HttpResponseMessage> AddAsync(HttpClient browser, string credential, string name = "Laptop") =>
        browser.PostAsJsonAsync("/account/passkeys", new PasskeyBody(credential, name), AccountJson.Web);

    /// <summary>A browser that says where its calls come from, as Identity checks for a passkey.</summary>
    private HttpClient Browser()
    {
        var browser = _host.NewBrowser();
        browser.DefaultRequestHeaders.Add("Origin", Origin);
        return browser;
    }

    /// <summary>A new person with this passkey, signed in here; their id.</summary>
    private async Task<string> SignUpWithPasskeyAsync(HttpClient browser, string email,
        SoftwareAuthenticator authenticator)
    {
        await _host.SignUpAsync(browser, email, Password);
        using var added = await AddAsync(browser, authenticator.Create(await AskAsync(browser, ToAdd), Origin));
        added.EnsureSuccessStatusCode();
        return await IdOfAsync(browser);
    }

    private static async Task<string> IdOfAsync(HttpClient browser) =>
        (await browser.GetFromJsonAsync<AccountInfo>("/account/me", AccountJson.Web))!.UserId;

    /// <summary>The ids of the passkeys the person's own page lists.</summary>
    private static async Task<string[]> ListAsync(HttpClient browser) =>
        [.. (await browser.GetFromJsonAsync<PasskeysReply>("/account/passkeys", AccountJson.Web))!.Passkeys
            .Select(passkey => passkey.Id)];
}
