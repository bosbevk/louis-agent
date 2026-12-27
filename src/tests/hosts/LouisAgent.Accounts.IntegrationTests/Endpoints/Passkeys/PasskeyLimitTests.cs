using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.IntegrationTests.Endpoints.Requests;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.Passkeys;

/// <summary>
/// An account has at most so many passkeys, here three: one more is refused, also when two are added at the same
/// moment, and who has more keeps them all. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class PasskeyLimitTests
{
    private const string Database = "puls_accounts_test_passkey_limit";
    private const string Origin = "http://localhost", Password = "Long-enough-1";
    private const int Limit = 3;

    /// <summary>What a person reads when they can't add another.</summary>
    private const string Refusal =
        "The most passkeys an account can have is 3. Take one off first, then add the new one.";

    /// <summary>How long a request may take to reach the point a test holds it at.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly BeforeACommandInterceptor _commands = new();
    private readonly List<SoftwareAuthenticator> _made = [];
    private AccountsTestHost _host = null!;

    [OneTimeSetUp]
    public async Task Start()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await StartHostAsync();
    }

    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        _made.ForEach(authenticator => authenticator.Dispose());
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    [TearDown]
    public void LetEveryCommandThrough() => _commands.Before = null;

    /// <summary>
    /// The last place can be taken and then no more: the browser isn't even asked to make one. With one taken off
    /// there is room again.
    /// </summary>
    [Test]
    public async Task UpToTheLimit_PasskeysAreAdded_AndOneMoreIsRefused_BeforeTheBrowserIsAsked()
    {
        using var ann = await SignUpAsync("up-to-the-limit@example.com");
        for (int i = 0; i < Limit; i++) Assert.That(await AddAsync(ann), Is.Empty);
        string[] before = await ListAsync(ann);

        using var options = await ann.PostAsync("/account/passkeys/options", null);
        string said = await RefusalOfAsync(options);
        string[] after = await ListAsync(ann);
        using var taken = await ann.DeleteAsync($"/account/passkeys/{before[0]}");
        string again = await AddAsync(ann);

        Assert.Multiple(() =>
        {
            Assert.That(options.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(said, Is.EqualTo(Refusal));
            Assert.That(before, Has.Length.EqualTo(Limit));
            Assert.That(after, Is.EqualTo(before));
            Assert.That(again, Is.Empty, "one was taken off, so there is room");
        });
    }

    /// <summary>
    /// The save asks for itself: options handed out while there was room are no promise. The person reads why, keeps
    /// what they had, and stays signed in.
    /// </summary>
    [Test]
    public async Task OptionsFromWhenThereWasRoom_DontGetOneMoreKept()
    {
        using var ann = await SignUpAsync("options-from-before@example.com");
        string credential = await MakeAsync(ann);
        string id = await IdOfAsync(ann);
        for (int i = 0; i < Limit; i++) await KeepAsync(id);
        string[] before = await ListAsync(ann);

        using var added = await SaveAsync(ann, credential);

        string said = await RefusalOfAsync(added);
        string[] after = await ListAsync(ann);
        Assert.Multiple(() =>
        {
            Assert.That(added.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(said, Is.EqualTo(Refusal));
            Assert.That(after, Is.EqualTo(before));
        });
    }

    /// <summary>Who had more before the limit keeps them all, signs in with each, and can't add another.</summary>
    [Test]
    public async Task WhoHasMoreAlready_KeepsThemAll_AndSignsInWithEach()
    {
        const string email = "has-more@example.com";
        using var ann = await SignUpAsync(email);
        string id = await IdOfAsync(ann);
        var kept = new List<SoftwareAuthenticator>();
        for (int i = 0; i < Limit + 2; i++) kept.Add(await KeepAsync(id));

        using var refused = await ann.PostAsync("/account/passkeys/options", null);
        string said = await RefusalOfAsync(refused);
        foreach (var authenticator in kept)
        {
            using var signedIn = await SignInAsync(authenticator, email, id);
            Assert.That(signedIn.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        Assert.That(said, Is.EqualTo(Refusal));
        Assert.That(await ListAsync(ann), Has.Length.EqualTo(Limit + 2));
    }

    /// <summary>
    /// One place is left and two passkeys come for it at once, at one copy of the host or at two. The first is held
    /// right before its save until the other stands at the same point or waits for it, so the two do overlap. One is
    /// kept, the other is refused in plain words, and both browsers stay signed in.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task TwoAddedAtTheSameMoment_CantBothTakeTheLastPlace(bool twoCopies)
    {
        string email = $"at-once-{twoCopies}@example.com";
        using var here = await SignUpAsync(email);
        await using var copy = twoCopies ? await StartHostAsync() : null;
        using var there = Browser(copy ?? _host);
        await AccountsTestHost.SignInAsync(there, email, Password);
        string id = await IdOfAsync(here);
        for (int i = 0; i < Limit - 1; i++) await KeepAsync(id);
        string[] credentials = [await MakeAsync(here), await MakeAsync(there)];
        var overlap = HoldTheFirstSave();

        var answers = await Task.WhenAll(SaveAsync(here, credentials[0]), SaveAsync(there, credentials[1]));

        string[] said = await Task.WhenAll(answers.Select(RefusalOfAsync));
        string[] fromHere = await ListAsync(here), fromThere = await ListAsync(there);
        Assert.Multiple(() =>
        {
            Assert.That(overlap.IsCompletedSuccessfully, Is.True, "the two were under way at the same moment");
            Assert.That(fromHere, Has.Length.EqualTo(Limit), "what the account has");
            Assert.That(said, Is.EquivalentTo(new[] { "", Refusal }));
            Assert.That(fromThere, Is.EqualTo(fromHere));
        });
    }

    /// <summary>
    /// An add that Identity refuses once the passkey is written, here for a user name it no longer takes, leaves the
    /// account as it was and its person signed in.
    /// </summary>
    [Test]
    public async Task AnAddThatIsRefusedLate_LeavesNothingBehind()
    {
        using var ann = await SignUpAsync("refused-late@example.com");
        string id = await IdOfAsync(ann);
        string credential = await MakeAsync(ann);
        await using (var db = Open(Database))
            await db.Users.Where(user => user.Id == id)
                .ExecuteUpdateAsync(set => set.SetProperty(user => user.UserName, "no longer taken"));

        using var added = await SaveAsync(ann, credential);

        Assert.That(added.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await RefusalOfAsync(added), Does.StartWith("Username"), "Identity's own refusal");
        Assert.That(await ListAsync(ann), Is.Empty);
    }

    /// <summary>With room for both, two added at the same moment are both kept: the second waits its turn.</summary>
    [Test]
    public async Task TwoAddedAtTheSameMoment_AreBothKept_WhileThereIsRoom()
    {
        const string email = "room-for-both@example.com";
        using var here = await SignUpAsync(email);
        using var there = Browser(_host);
        await AccountsTestHost.SignInAsync(there, email, Password);
        string[] credentials = [await MakeAsync(here), await MakeAsync(there)];
        var overlap = HoldTheFirstSave();

        var answers = await Task.WhenAll(SaveAsync(here, credentials[0]), SaveAsync(there, credentials[1]));

        string[] said = await Task.WhenAll(answers.Select(RefusalOfAsync));
        Assert.That(overlap.IsCompletedSuccessfully, Is.True, "the two were under way at the same moment");
        Assert.That(said, Is.EqualTo(new[] { "", "" }));
        Assert.That(await ListAsync(here), Has.Length.EqualTo(2));
    }

    /// <summary>
    /// A passkey taken off while a sign-in with it is under way stays off, and doesn't sign in: a sign-in never adds
    /// one.
    /// </summary>
    [Test]
    public async Task APasskeyTakenOffDuringItsSignIn_DoesntComeBack()
    {
        const string email = "taken-off@example.com";
        using var ann = await SignUpAsync(email);
        string id = await IdOfAsync(ann);
        var authenticator = await KeepAsync(id);
        int asked = 0;

        using var signedIn = await SignInAsync(authenticator, email, id, beforeTheSignIn: () =>
            _commands.Before = async command =>
            {
                // Identity reads the passkey once to check the signature, and once more to save its use.
                if (!command.Contains("[AspNetUserPasskeys]") || Interlocked.Increment(ref asked) != 2) return;
                await using var db = Open(Database);
                await db.UserPasskeys.Where(passkey => passkey.UserId == id).ExecuteDeleteAsync();
            });

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.GreaterThanOrEqualTo(2), "it was taken off in the middle of the sign-in");
            Assert.That(signedIn.IsSuccessStatusCode, Is.False);
        });
        Assert.That(await ListAsync(ann), Is.Empty);
    }

    /// <summary>A host with the limit, whose commands a test can hold.</summary>
    private Task<AccountsTestHost> StartHostAsync() =>
        AccountsTestHost.StartAsync(Database, map: ServerAnswers.Map, maxPasskeys: Limit, between: _commands);

    /// <summary>
    /// Holds the first passkey's save until a second is about to be saved too, or stands behind the first one's lock.
    /// The task is done once one of them happened.
    /// </summary>
    private Task HoldTheFirstSave()
    {
        int saves = 0;
        var overlap = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _commands.Before = async command =>
        {
            if (!command.Contains("INSERT INTO [AspNetUserPasskeys]")) return;
            if (Interlocked.Increment(ref saves) == 1) await Task.WhenAny(overlap.Task, SomeoneWaitsAsync(overlap));
            else overlap.TrySetResult();
        };
        return overlap.Task;
    }

    /// <summary>Marks the overlap once SQL Server says a request waits for another one's lock.</summary>
    private static async Task SomeoneWaitsAsync(TaskCompletionSource overlap)
    {
        await using var db = Open(Database);
        using var patience = new CancellationTokenSource(Patience);
        while (!overlap.Task.IsCompleted)
        {
            int waiting = await db.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS Value FROM sys.dm_exec_requests
                WHERE blocking_session_id <> 0 AND database_id = DB_ID()
                """).SingleAsync(patience.Token);
            if (waiting > 0) overlap.TrySetResult();
            else await Task.Delay(TimeSpan.FromMilliseconds(20), patience.Token);
        }
    }

    /// <summary>A browser at this host that says where its calls come from, as Identity checks for a passkey.</summary>
    private static HttpClient Browser(AccountsTestHost host)
    {
        var browser = host.NewBrowser();
        browser.DefaultRequestHeaders.Add("Origin", Origin);
        return browser;
    }

    /// <summary>A browser in which a new person is signed in.</summary>
    private async Task<HttpClient> SignUpAsync(string email)
    {
        var browser = Browser(_host);
        await _host.SignUpAsync(browser, email, Password);
        return browser;
    }

    /// <summary>The id of who is signed in here.</summary>
    private static async Task<string> IdOfAsync(HttpClient browser) =>
        (await browser.GetFromJsonAsync<AccountInfo>("/account/me", AccountJson.Web))!.UserId;

    /// <summary>The ids of the passkeys the person's own page lists, which also shows they are signed in.</summary>
    private static async Task<string[]> ListAsync(HttpClient browser)
    {
        var reply = await browser.GetFromJsonAsync<PasskeysReply>("/account/passkeys", AccountJson.Web);
        return [.. reply!.Passkeys.Select(passkey => passkey.Id).Order(StringComparer.Ordinal)];
    }

    /// <summary>Asks for the options and makes a passkey from them, as the browser does before it is saved.</summary>
    private async Task<string> MakeAsync(HttpClient browser)
    {
        using var options = await browser.PostAsync("/account/passkeys/options", null);
        options.EnsureSuccessStatusCode();
        return NewAuthenticator().Create(await options.Content.ReadAsStringAsync(), Origin);
    }

    /// <summary>Sends a passkey the browser made to be kept.</summary>
    private static Task<HttpResponseMessage> SaveAsync(HttpClient browser, string credential) =>
        browser.PostAsJsonAsync("/account/passkeys", new PasskeyBody(credential, "Laptop"), AccountJson.Web);

    /// <summary>Makes a passkey and has it kept, by the routes; what was said against it, or nothing.</summary>
    private async Task<string> AddAsync(HttpClient browser)
    {
        using var added = await SaveAsync(browser, await MakeAsync(browser));
        return await RefusalOfAsync(added);
    }

    /// <summary>Puts a passkey on the account in the database, as one that was there before the limit.</summary>
    private async Task<SoftwareAuthenticator> KeepAsync(string userId)
    {
        var authenticator = NewAuthenticator();
        var made = authenticator.Kept("localhost", Now);
        await using var db = Open(Database);
        db.UserPasskeys.Add(new IdentityUserPasskey<string>
        {
            UserId = userId,
            CredentialId = made.CredentialId,
            Data = new IdentityPasskeyData
            {
                PublicKey = made.PublicKey,
                Name = made.Name,
                CreatedAt = made.CreatedAt,
                SignCount = made.SignCount,
                Transports = made.Transports,
                IsUserVerified = made.IsUserVerified,
                IsBackupEligible = made.IsBackupEligible,
                IsBackedUp = made.IsBackedUp,
                AttestationObject = made.AttestationObject,
                ClientDataJson = made.ClientDataJson
            }
        });
        await db.SaveChangesAsync();
        return authenticator;
    }

    /// <summary>Signs in with a passkey, in a browser of its own.</summary>
    private async Task<HttpResponseMessage> SignInAsync(SoftwareAuthenticator authenticator, string email,
        string userId, Action? beforeTheSignIn = null)
    {
        using var browser = Browser(_host);
        using var options = await browser.PostAsync(
            $"/account/passkeys/request-options?email={Uri.EscapeDataString(email)}", null);
        string handle = System.Buffers.Text.Base64Url.EncodeToString(System.Text.Encoding.UTF8.GetBytes(userId));
        string credential = authenticator.Get(await options.Content.ReadAsStringAsync(), Origin, handle);
        beforeTheSignIn?.Invoke();
        return await browser.PostAsJsonAsync("/account/passkeys/login", new PasskeyLoginBody(credential),
            AccountJson.Web);
    }

    /// <summary>The one sentence a refusal says, its whole body when it says none, or nothing for a yes.</summary>
    private static async Task<string> RefusalOfAsync(HttpResponseMessage answer)
    {
        string body = await answer.Content.ReadAsStringAsync();
        if (answer.IsSuccessStatusCode) return "";
        using var problem = JsonDocument.Parse(body);
        return problem.RootElement.TryGetProperty("errors", out var errors)
            ? errors.EnumerateObject().Single().Value[0].GetString()!
            : body;
    }

    /// <summary>An authenticator that is let go when the fixture ends.</summary>
    private SoftwareAuthenticator NewAuthenticator()
    {
        var authenticator = new SoftwareAuthenticator();
        _made.Add(authenticator);
        return authenticator;
    }
}
