using System.Net;
using System.Text;
using static LouisAgent.Accounts.IntegrationTests.ScriptedProvider;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.Requests;

/// <summary>
/// A request without something its route needs is refused, with the same answer on every route and for every address,
/// and a route that needs no address goes on without one. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class MissingFieldTests
{
    private const string Database = "puls_accounts_test_missing";
    private const string Password = "Long-enough-1";

    /// <summary>The account that is there, signed in in the host's own browser.</summary>
    private const string Ann = "ann@example.com";

    /// <summary>The whole refusal, with FIELD where the missing one is named.</summary>
    private const string Refusal =
        """{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or """ +
        """more validation errors occurred.","status":400,"errors":{"FIELD":["FIELD must be given."]}}""";

    private AccountsTestHost _host = null!;

    [OneTimeSetUp]
    public async Task StartWithSomebodySignedIn()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await AccountsTestHost.StartAsync(Database, map: app =>
        {
            ServerAnswers.Map(app);
            ScriptedProvider.Map(app);
        });
        await _host.SignUpAsync(Ann, Password);
    }

    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>No address, an empty one or only spaces: one answer on the five routes that need one.</summary>
    [Test]
    public async Task ARouteThatNeedsAnAddress_RefusesNone_WithTheSameAnswer(
        [Values("register", "login?useCookies=true", "forgotPassword", "resetPassword", "resendConfirmationEmail")]
        string route, [Values("null", "\"\"", "\"   \"")] string email)
    {
        string body = $$"""
            {"email":{{email}},"password":"{{Password}}","resetCode":"Y29kZQ","newPassword":"{{Password}}"}
            """;

        await AssertRefusedAsync(_host.PlainClient(), route, body, "Email");
    }

    /// <summary>A body that leaves the address out isn't one Identity can read, and gets its bare 400.</summary>
    [TestCase("register")]
    [TestCase("login?useCookies=true")]
    [TestCase("forgotPassword")]
    [TestCase("resetPassword")]
    [TestCase("resendConfirmationEmail")]
    public async Task ABodyThatLeavesTheAddressOut_GetsABare400(string route)
    {
        using var answer = await PostAsync(_host.PlainClient(), route,
            """{"password":"p","resetCode":"c","newPassword":"p"}""");

        Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await answer.Content.ReadAsStringAsync(), Is.Empty);
    }

    /// <summary>A missing password or code gets the same answer whether the address has an account or not.</summary>
    [Test, Combinatorial]
    public async Task AMissingPasswordOrCode_GetsTheSameAnswer_WhoeverItIsFor(
        [Values("register password", "login?useCookies=true password", "resetPassword resetCode")] string missing,
        [Values(Ann, "nobody@example.com")] string email)
    {
        string[] parts = missing.Split(' ');
        var texts = new Dictionary<string, string?>
        {
            ["email"] = email,
            ["password"] = Password,
            ["resetCode"] = "Y29kZQ",
            ["newPassword"] = Password,
            [parts[1]] = null
        };

        await AssertRefusedAsync(_host.PlainClient(), parts[0], System.Text.Json.JsonSerializer.Serialize(texts),
            char.ToUpperInvariant(parts[1][0]) + parts[1][1..]);
    }

    /// <summary>A passkey without its credential is refused, signing in with one and adding one alike.</summary>
    [TestCase("passkeys/login", "null")]
    [TestCase("passkeys/login", "\"\"")]
    [TestCase("passkeys", "null")]
    [TestCase("passkeys", "\"\"")]
    public Task APasskeyWithoutItsCredential_IsRefused(string route, string credential) =>
        AssertRefusedAsync(_host.Client, route, $$"""{"credentialJson":{{credential}}}""", "CredentialJson");

    /// <summary>A new app without its proposal, or without its first code, is refused.</summary>
    [TestCase("""{"proposal":null,"code":"123456"}""", "Proposal")]
    [TestCase("""{"proposal":"","code":"123456"}""", "Proposal")]
    [TestCase("""{"proposal":"a","code":null}""", "Code")]
    [TestCase("""{"proposal":"a","code":""}""", "Code")]
    public Task ANewAppWithoutItsProposalOrCode_IsRefused(string body, string field) =>
        AssertRefusedAsync(_host.Client, "authenticator/confirm", body, field);

    /// <summary>
    /// A new password that is missing gets Identity's own rules as its answer, where the route reaches them: with a
    /// code that was sent, and for an account that has no password yet.
    /// </summary>
    [Test]
    public async Task AMissingNewPassword_IsAnsweredByThePasswordRules()
    {
        using var stranger = _host.PlainClient();
        using var asked = await PostAsync(stranger, "forgotPassword", $$"""{"email":"{{Ann}}"}""");
        using var reset = await PostAsync(stranger, "resetPassword",
            $$"""{"email":"{{Ann}}","resetCode":"{{_host.Mail.Codes.Last()}}","newPassword":null}""");

        using var theirs = _host.NewBrowser();
        using var back = await ComeBackAsync(theirs, ScriptedAnswer.Proving("google", "missing-1", "ben@example.com"));
        using var first = await PostAsync(theirs, "password", """{"newPassword":null}""");

        foreach (var answer in new[] { reset, first })
        {
            string said = await answer.Content.ReadAsStringAsync();
            Assert.That((int)answer.StatusCode, Is.EqualTo(400), said);
            Assert.That(said, Does.Contain("PasswordTooShort"));
        }
    }

    /// <summary>The profile's own route needs no new address, and says who the person is.</summary>
    [TestCase("{}")]
    [TestCase("""{"newEmail":null}""")]
    [TestCase("""{"newEmail":""}""")]
    public async Task TheProfilesRoute_NeedsNoNewAddress(string body)
    {
        using var answer = await PostAsync(_host.Client, "manage/info", body);

        Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await answer.Content.ReadAsStringAsync(), Does.Contain(Ann));
    }

    /// <summary>A passkey's options need no address: the browser then offers any passkey it has for the site.</summary>
    [TestCase("")]
    [TestCase("?email=")]
    [TestCase("?email=%20%20")]
    public async Task APasskeysOptions_NeedNoAddress(string query)
    {
        using var answer = await _host.PlainClient().PostAsync("/account/passkeys/request-options" + query, null);

        Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await answer.Content.ReadAsStringAsync(), Does.Contain("\"allowCredentials\":[]"));
    }

    /// <summary>Sends the body and asserts the one refusal, whole, under this field's name.</summary>
    private static async Task AssertRefusedAsync(HttpClient browser, string route, string body, string field)
    {
        using var answer = await PostAsync(browser, route, body);

        string said = await answer.Content.ReadAsStringAsync();
        Assert.That((int)answer.StatusCode, Is.EqualTo(400), said);
        Assert.That(said, Is.EqualTo(Refusal.Replace("FIELD", field)));
    }

    /// <summary>Posts this JSON as it stands, so a field can be null, empty or not there.</summary>
    private static Task<HttpResponseMessage> PostAsync(HttpClient browser, string route, string body) =>
        browser.PostAsync($"/account/{route}", new StringContent(body, Encoding.UTF8, "application/json"));
}
