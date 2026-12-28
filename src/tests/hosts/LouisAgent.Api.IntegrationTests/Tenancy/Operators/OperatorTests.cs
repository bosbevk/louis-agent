using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.IntegrationTests;
using LouisAgent.Accounts.IntegrationTests.Endpoints.TwoFactor;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Testing.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static LouisAgent.Api.IntegrationTests.Tenancy.Operators.SecondSteps;
using static LouisAgent.Api.IntegrationTests.Tenancy.TenancyHost;

namespace LouisAgent.Api.IntegrationTests.Tenancy.Operators;

/// <summary>
/// Who runs the host: a person its settings name, with a second step done a short while ago, at the address of the
/// operator's product. Everywhere else, and for everybody else, the admin routes aren't there. Runs when
/// <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class OperatorTests
{
    private const string Database = "louis_agent_test_operator";

    /// <summary>An id in the settings that no account has.</summary>
    private const string Unknown = "nobody-has-this-id";

    /// <summary>Who the settings name: with the app's code, a password alone or a passkey, and nobody.</summary>
    private static readonly string[] Named = ["olive", "peter", Unknown, "", "kate"];

    private readonly KeptLog _log = new();
    private TenancyHost _host = null!;
    private string _olivesKey = "", _katesHandle = "";
    private SoftwareAuthenticator _katesPasskey = null!;

    /// <summary>
    /// Two starts, as on a new database: the first makes it and names nobody, the accounts are made and Olive and Kate
    /// set up a second step, and the second start finds the people the settings name. Ann is a customer; Mia and Moira
    /// are in the operator's tenant without being named.
    /// </summary>
    [OneTimeSetUp]
    public async Task StartTwice()
    {
        Needed();
        await DropAsync(Database);
        _katesPasskey = new SoftwareAuthenticator();
        await using (var first = await StartAsync(Database, operators: []))
        {
            await first.AddTenantAsync("acme", One);
            await first.AddPersonAsync("olive", "acme");
            await first.AddPersonAsync("ann", "acme");
            await first.AddPersonAsync("peter");
            await first.AddPersonAsync("kate");
            await first.AddPersonAsync("mia", "operator");
            await first.AddPersonAsync("moira", "operator");
            _olivesKey = await TurnCodeOnAsync(first, "olive");
            using var kate = first.OpenBrowser(WorkshopAddress);
            await kate.SignInAsync("kate");
            _katesHandle = await kate.AddPasskeyAsync(_katesPasskey, WorkshopAddress);
        }

        _host = await StartAsync(Database, operators: Named, log: _log);
    }

    /// <summary>Stops the host and drops the database.</summary>
    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        _katesPasskey?.Dispose();
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>At a customers' product the operator, second step and all, is answered as any member is.</summary>
    [Test]
    public async Task AtACustomersAddress_TheOperatorIsAnyMember()
    {
        using var olive = await SignInWithCodeAsync(OneAddress);
        using var ann = _host.OpenBrowser();
        await ann.SignInAsync("ann");

        string operators = await olive.ReadAnswerAsync(AdminPath);
        string members = await ann.ReadAnswerAsync(AdminPath);
        string unknown = await ann.ReadAnswerAsync("/v1/admin/no-such-route");

        Assert.Multiple(() =>
        {
            Assert.That(operators, Does.StartWith(NotThere));
            Assert.That(operators, Is.EqualTo(members));
            Assert.That(members, Is.EqualTo(unknown.Replace("no-such-route", "prompts")), "as a route nobody has");
        });
    }

    /// <summary>With the app's code, at the operator's address, the admin routes answer.</summary>
    [Test]
    public async Task WithACode_AtTheOperatorsAddress_TheAdminRoutesAnswer()
    {
        using var olive = await SignInWithCodeAsync(WorkshopAddress);

        Assert.That(await olive.AskAdminAsync(), Is.EqualTo(LetIn));
    }

    /// <summary>
    /// A key stands for no person, so neither the API's nor the admin portal's opens an admin route, at any address.
    /// </summary>
    [TestCase(ApiKey, WorkshopAddress)]
    [TestCase(AdminKey, WorkshopAddress)]
    [TestCase(ApiKey, OneAddress)]
    [TestCase(AdminKey, OneAddress)]
    [TestCase(ApiKey, UnlistedAddress)]
    public async Task TheKeyAlone_OpensNoAdminRoute(string key, string address)
    {
        using var program = _host.OpenBrowser(address);
        program.Headers["x-api-key"] = key;

        Assert.That(await program.AskAdminAsync(), Is.EqualTo(Nobody));
    }

    /// <summary>
    /// A key beside a person changes nothing for them: it opens nothing to a member or to an operator without a second
    /// step, and closes nothing to one with it.
    /// </summary>
    [TestCase(ApiKey)]
    [TestCase(AdminKey)]
    public async Task AKeyBesideAPerson_ChangesNothing(string key)
    {
        using var mia = _host.OpenBrowser(WorkshopAddress);
        await mia.SignInAsync("mia");
        using var peter = _host.OpenBrowser(WorkshopAddress);
        await peter.SignInAsync("peter");
        using var olive = await SignInWithCodeAsync(WorkshopAddress);
        foreach (var browser in new[] { mia, peter, olive }) browser.Headers["Authorization"] = $"Bearer {key}";

        string[] answers = [await mia.AskAdminAsync(), await peter.AskAdminAsync(), await olive.AskAdminAsync()];

        Assert.That(answers, Is.EqualTo(new[] { NotThere, NotThere, LetIn }));
    }

    /// <summary>A password alone is one step, so whoever the settings name is told of no such route.</summary>
    [Test]
    public async Task WithoutASecondStep_IsNotFound()
    {
        using var peter = _host.OpenBrowser(WorkshopAddress);
        await peter.SignInAsync("peter");

        Assert.That(await peter.AskAdminAsync(), Is.EqualTo(NotThere));
    }

    /// <summary>
    /// A second step opens the operator's doors for twelve hours, to the end of the twelfth, and signing in again opens
    /// them again.
    /// </summary>
    [Test]
    public async Task AnOldSecondStep_IsNotFound()
    {
        using var olive = await SignInWithCodeAsync(WorkshopAddress);

        _host.Clock.Advance(TimeSpan.FromHours(12));
        string atTheEnd = await olive.AskAdminAsync();
        _host.Clock.Advance(TimeSpan.FromSeconds(1));
        string afterIt = await olive.AskAdminAsync();
        await olive.SignInAsync("olive", Totp.Now(_olivesKey));
        string again = await olive.AskAdminAsync();

        Assert.That(new[] { atTheEnd, afterIt, again }, Is.EqualTo(new[] { LetIn, NotThere, LetIn }));
    }

    /// <summary>A passkey that checked the person is both steps in one; having it is not signing in with it.</summary>
    [Test]
    public async Task APasskey_Counts()
    {
        using var kate = _host.OpenBrowser(WorkshopAddress);
        await kate.SignInAsync("kate");
        string before = await kate.AskAdminAsync();

        await kate.SignInWithPasskeyAsync(_katesPasskey, _katesHandle, WorkshopAddress);

        Assert.That((before, await kate.AskAdminAsync()), Is.EqualTo((NotThere, LetIn)));
    }

    /// <summary>
    /// Being in the operator's tenant, with a second step, makes nobody the operator: only the settings do.
    /// </summary>
    [Test]
    public async Task AMemberOfTheOperatorsTenant_WhoIsntNamed_IsNotFound()
    {
        string key = await TurnCodeOnAsync(_host, "moira");
        using var moira = _host.OpenBrowser(WorkshopAddress);
        await moira.SignInAsync("moira", Totp.Now(key));

        Assert.That(await moira.AskAdminAsync(), Is.EqualTo(NotThere));
    }

    /// <summary>
    /// Nobody signed in is told to sign in, in the words of any other route, there or not, and so is a call that isn't
    /// the web app's own.
    /// </summary>
    [TestCase(WorkshopAddress)]
    [TestCase(OneAddress)]
    public async Task NobodySignedIn_IsToldToSignIn(string address)
    {
        using var nobody = _host.OpenBrowser(address);

        string admin = await nobody.ReadAnswerAsync(AdminPath);

        Assert.That(admin, Does.StartWith(Nobody));
        Assert.That(admin, Is.EqualTo(await nobody.ReadAnswerAsync("/v1/no-such-route")));
    }

    /// <summary>A sign-in that comes without the web app's own header counts for nobody.</summary>
    [Test]
    public async Task ASignInOnACallTheWebDidntMake_IsNobody()
    {
        using var olive = await SignInWithCodeAsync(WorkshopAddress);

        Assert.That(await olive.AskAdminAsync(asTheWeb: false), Is.EqualTo(Nobody));
    }

    /// <summary>
    /// Whoever may not call a route isn't told that it couldn't read their body: the door is asked first.
    /// </summary>
    [Test]
    public async Task ABodyThatCantBeRead_IsLookedAtOnlyBehindTheDoor()
    {
        using var ann = _host.OpenBrowser(WorkshopAddress);
        await ann.SignInAsync("ann");
        using var olive = await SignInWithCodeAsync(WorkshopAddress);

        using var membersAnswer = await SendUnreadableAsync(ann);
        using var operatorsAnswer = await SendUnreadableAsync(olive);

        Assert.Multiple(() =>
        {
            Assert.That(membersAnswer.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(operatorsAnswer.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        });
    }

    /// <summary>
    /// The reply about oneself says which of the two it is, at the operator's address, and says the same after the
    /// profile was changed.
    /// </summary>
    [Test]
    public async Task Me_NamesTheOperatorAtTheirAddress()
    {
        using var olive = await SignInWithCodeAsync(WorkshopAddress);
        using var peter = _host.OpenBrowser(WorkshopAddress);
        await peter.SignInAsync("peter");

        Assert.Multiple(async () =>
        {
            Assert.That(OperatorIn(await olive.ReadMeAsync()), Is.EqualTo("ready"));
            Assert.That(OperatorIn(await RenameAsync(olive)), Is.EqualTo("ready"));
            Assert.That(OperatorIn(await peter.ReadMeAsync()), Is.EqualTo("second-step-needed"));
            Assert.That(OperatorIn(await RenameAsync(peter)), Is.EqualTo("second-step-needed"));
        });

        _host.Clock.Advance(TimeSpan.FromHours(13));
        Assert.That(OperatorIn(await olive.ReadMeAsync()), Is.EqualTo("second-step-needed"), "an old one");
    }

    /// <summary>
    /// At a customers' address the operator's reply has the fields a member's has and no other, and so has the reply of
    /// somebody the settings don't name at the operator's address, after a change of the profile too.
    /// </summary>
    [Test]
    public async Task Me_SaysNothingThere()
    {
        using var ann = _host.OpenBrowser();
        await ann.SignInAsync("ann");
        using var olive = await SignInWithCodeAsync(OneAddress);
        using var mia = _host.OpenBrowser(WorkshopAddress);
        await mia.SignInAsync("mia");

        var members = NamesIn(await ann.ReadMeAsync());

        Assert.Multiple(async () =>
        {
            Assert.That(members, Has.None.EqualTo("operator"));
            Assert.That(NamesIn(await olive.ReadMeAsync()), Is.EqualTo(members));
            Assert.That(NamesIn(await RenameAsync(olive)), Is.EqualTo(members));
            Assert.That(NamesIn(await mia.ReadMeAsync()), Is.EqualTo(members));
        });
    }

    /// <summary>
    /// The start puts each person the settings name in the operator's tenant, as its owner, and leaves everybody else
    /// as they were.
    /// </summary>
    [Test]
    public async Task NamedInTheSettings_IsInTheProductsTenant()
    {
        List<Membership> rows = [];
        await _host.ChangeAsync(async db => rows = await db.Memberships.AsNoTracking()
            .OrderBy(row => row.TenantId).ThenBy(row => row.AccountId).ToListAsync());

        Assert.That(rows.Select(row => (row.TenantId, row.AccountId, row.Role)), Is.EqualTo(new[]
        {
            ("acme", "ann", MembershipRole.Member),
            ("acme", "olive", MembershipRole.Member),
            ("operator", "kate", MembershipRole.Owner),
            ("operator", "mia", MembershipRole.Member),
            ("operator", "moira", MembershipRole.Member),
            ("operator", "olive", MembershipRole.Owner),
            ("operator", "peter", MembershipRole.Owner)
        }));
    }

    /// <summary>
    /// An id no account has makes no row and no account, and the log says which entry of the settings it is; a blank
    /// entry names nobody, and nothing is said of it.
    /// </summary>
    [Test]
    public async Task AnIdWithNoAccount_MakesNothing_AndIsLogged()
    {
        int accounts = 0, memberships = 0;
        await _host.ChangeAsync(async db =>
        {
            accounts = await db.Users.CountAsync(user => user.Id == Unknown || user.Id == "");
            memberships = await db.Memberships.CountAsync(row => row.AccountId == Unknown || row.AccountId == "");
        });

        var said = _log.LinesFrom(LogLevel.Warning).Where(line => line.StartsWith("Accounts:Operators:")).ToList();
        Assert.Multiple(() =>
        {
            Assert.That((accounts, memberships), Is.EqualTo((0, 0)));
            Assert.That(said, Has.Count.EqualTo(1));
            Assert.That(said, Has.One.StartsWith("Accounts:Operators:2 is the id of no account here"));
        });
    }

    /// <summary>Turns the app's code on for this person, and gives back its key.</summary>
    private static async Task<string> TurnCodeOnAsync(TenancyHost host, string person)
    {
        using var browser = host.OpenBrowser();
        await browser.SignInAsync(person);
        return (await browser.TurnCodeOnAsync()).SharedKey;
    }

    /// <summary>Olive's browser at this address, signed in with her password and the app's code.</summary>
    private async Task<TenancyBrowser> SignInWithCodeAsync(string address)
    {
        var browser = _host.OpenBrowser(address);
        await browser.SignInAsync("olive", Totp.Now(_olivesKey));
        return browser;
    }

    /// <summary>Saves the profile with a name, and gives back the reply word for word.</summary>
    private static async Task<JsonElement> RenameAsync(TenancyBrowser browser)
    {
        using var saved = await browser.SendAsync(HttpMethod.Put, "/account/profile", new ProfileBody("A name"));
        saved.EnsureSuccessStatusCode();
        return JsonElement.Parse(await saved.Content.ReadAsStringAsync());
    }

    /// <summary>The names of a reply's fields, in their order.</summary>
    private static List<string> NamesIn(JsonElement reply) => [.. reply.EnumerateObject().Select(field => field.Name)];

    /// <summary>Saves a row of the admin's screens with a body that isn't JSON.</summary>
    private static Task<HttpResponseMessage> SendUnreadableAsync(TenancyBrowser browser)
    {
        var body = new StringContent("{ not json", Encoding.UTF8, new MediaTypeHeaderValue("application/json"));
        return browser.SendAsync(HttpMethod.Put, "/v1/admin/screens/none/rows/1", body);
    }
}
