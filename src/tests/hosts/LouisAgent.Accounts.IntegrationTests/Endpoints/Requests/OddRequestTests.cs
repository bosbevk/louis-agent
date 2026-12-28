using System.Text;
using System.Text.Json;
using LouisAgent.Accounts.Contracts;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.Requests;

/// <summary>
/// No text and no shape of a body ends an account route in an unhandled error: each is answered, and the person who
/// is signed in stays who they are. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class OddRequestTests
{
    private const string Database = "puls_accounts_test_odd";
    private const string Password = "Long-enough-1", Ann = "ann@example.com";

    /// <summary>
    /// Every route that reads a body, with one to change: ODD stands where the odd text goes. A route's name comes
    /// first, then who asks, as a stranger or as Ann.
    /// </summary>
    private static readonly string[] Bodies =
    [
        """POST register {"email":ODD,"password":"Long-enough-1"}""",
        """POST register {"email":"new@example.com","password":ODD}""",
        """POST login?useCookies=true {"email":ODD,"password":"Long-enough-1"}""",
        """POST login?useCookies=true {"email":"nobody@example.com","password":ODD}""",
        """POST login?useCookies=true {"email":"ben@example.com","password":"Long-enough-1","twoFactorCode":ODD}""",
        """POST login?useCookies=true {"email":"ben@example.com","password":"Long-enough-1","twoFactor""" +
        """RecoveryCode":ODD}""",
        """POST forgotPassword {"email":ODD}""",
        """POST resendConfirmationEmail {"email":ODD}""",
        """POST resetPassword {"email":ODD,"resetCode":"Y29kZQ","newPassword":"Long-enough-1"}""",
        """POST resetPassword {"email":"ann@example.com","resetCode":ODD,"newPassword":"Long-enough-1"}""",
        """POST resetPassword {"email":"ann@example.com","resetCode":"Y29kZQ","newPassword":ODD}""",
        """POST external/code {"twoFactorCode":ODD}""",
        """POST external/code {"twoFactorRecoveryCode":ODD}""",
        """POST passkeys/login {"credentialJson":ODD}""",
        """ANN POST passkeys {"credentialJson":ODD}""",
        """ANN POST passkeys {"credentialJson":"{}","name":ODD}""",
        """ANN POST manage/2fa {"enable":true,"twoFactorCode":ODD}""",
        """ANN POST authenticator/confirm {"proposal":ODD,"code":"123456"}""",
        """ANN POST authenticator/confirm {"proposal":"a","code":ODD}""",
        """ANN POST manage/info {"newEmail":ODD}""",
        """ANN POST manage/info {"newPassword":ODD,"oldPassword":"Not-this-1"}""",
        """ANN POST manage/info {"newPassword":"Long-enough-2","oldPassword":ODD}""",
        """ANN POST password {"newPassword":ODD}""",
        """ANN PUT profile {"displayName":ODD}""",
        """ANN PUT tenant {"id":ODD}"""
    ];

    /// <summary>The same for what a route reads from its address.</summary>
    private static readonly string[] Addresses =
    [
        "GET confirmEmail?userId=ODD&code=Y29kZQ",
        "GET confirmEmail?userId=ANNSID&code=ODD",
        "GET confirmEmail?userId=ANNSID&code=Y29kZQ&changedEmail=ODD",
        "GET external/ODD",
        "GET external/callback?returnUrl=ODD",
        "GET external/callback?link=ODD",
        "GET external/callback?remoteError=ODD",
        "POST passkeys/request-options?email=ODD",
        "POST login?useCookies=ODD",
        "ANN GET external/callback?link=true&returnUrl=ODD",
        "ANN DELETE external/ODD",
        "ANN DELETE passkeys/ODD"
    ];

    /// <summary>The odd texts, by name, as JSON writes them.</summary>
    private static readonly Dictionary<string, string> Texts = new()
    {
        ["empty"] = "\"\"",
        ["a null character"] = "\"a\\u0000b@example.com\"",
        ["no character at all"] = "\"a\\uffff\\ufffe\\ufdd0@example.com\"",
        ["half a letter"] = "\"\\ud800@example.com\"",
        ["a letter outside the first plane"] = "\"\U0001F600@example.com\"",
        ["marks piled on a letter"] = $"\"a{new string('\u0301', 300)}@example.com\"",
        ["line ends"] = "\"a\\r\\nb: c@example.com\"",
        ["quotes and brackets"] = "\"'];--{0}%s<b>@example.com\"",
        ["long"] = $"\"{new string('a', 3000)}@example.com\"",
        ["very long"] = $"\"{new string('a', 1_000_000)}@example.com\"",
        ["a number"] = "12",
        ["a yes"] = "true",
        ["a list"] = "[\"a\"]",
        ["an object"] = "{\"a\":1}",
        ["nested deep"] = new string('[', 500) + new string(']', 500)
    };

    /// <summary>Bodies that are no such object at all.</summary>
    private static readonly string[] Shapes =
        ["", "null", "[]", "12", "\"text\"", "{", "{\"email\":\"a", "{}", "\ufeff{}", "\0"];

    private AccountsTestHost _host = null!;
    private string _annsId = "";

    private static IEnumerable<string> TextNames => Texts.Keys;

    /// <summary>
    /// Every address with every text it can hold, none longer than a server takes. A null character in a path is left
    /// out: Kestrel refuses it before any route, and the test server can't send it.
    /// </summary>
    private static IEnumerable<TestCaseData> AddressCases() =>
        from route in Addresses
        from text in Texts
        where text.Value.StartsWith('"') && text.Value.Length < 5000
        where text.Key != "a null character" || !route.EndsWith("/ODD", StringComparison.Ordinal)
        select new TestCaseData(route, text.Key);

    [OneTimeSetUp]
    public async Task StartWithTwoPeople()
    {
        Needed();
        await using (var db = Open(Database))
            await db.Database.EnsureDeletedAsync();
        _host = await AccountsTestHost.StartAsync(Database, map: ServerAnswers.Map);
        using var bens = _host.NewBrowser();
        await _host.SignUpAsync(bens, "ben@example.com", Password);
        await using (var db = Open(Database))
        {
            db.Users.Single().TwoFactorEnabled = true;
            await db.SaveChangesAsync();
        }

        await _host.SignUpAsync(Ann, Password);
        await using var read = Open(Database);
        _annsId = read.Users.Single(user => user.Email == Ann).Id;
    }

    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>An odd text in a body.</summary>
    [Test, Combinatorial]
    public Task AnOddTextInABody_IsAnswered([ValueSource(nameof(Bodies))] string route,
        [ValueSource(nameof(TextNames))] string text) => AssertAnsweredAsync(route.Replace("ODD", Texts[text]));

    /// <summary>A body of another shape than the route's.</summary>
    [Test, Combinatorial]
    public Task ABodyOfAnotherShape_IsAnswered([ValueSource(nameof(Bodies))] string route,
        [ValueSource(nameof(Shapes))] string body) =>
        AssertAnsweredAsync(route[..(route.IndexOf('{') - 1)] + " " + body);

    /// <summary>An odd text in an address; half a letter has no way to be written there but as its bytes.</summary>
    [TestCaseSource(nameof(AddressCases))]
    public Task AnOddTextInAnAddress_IsAnswered(string route, string text)
    {
        string odd = text == "half a letter"
            ? "%ED%A0%80%ff%fe"
            : Uri.EscapeDataString(JsonDocument.Parse(Texts[text]).RootElement.GetString()!);
        return AssertAnsweredAsync(route.Replace("ODD", odd).Replace("ANNSID", _annsId));
    }

    /// <summary>Sends "[ANN] method route [body]", and asserts an answer that is no error of the host's.</summary>
    private async Task AssertAnsweredAsync(string asked)
    {
        bool isAnn = asked.StartsWith("ANN ", StringComparison.Ordinal);
        string[] parts = (isAnn ? asked[4..] : asked).Split(' ', 3);
        using var stranger = _host.NewBrowser();
        var browser = isAnn ? _host.Client : stranger;
        using var request = new HttpRequestMessage(new HttpMethod(parts[0]), "/account/" + parts[1]);
        if (parts.Length > 2) request.Content = new StringContent(parts[2], Encoding.UTF8, "application/json");

        using var answer = await browser.SendAsync(request);

        string said = await answer.Content.ReadAsStringAsync();
        Assert.That((int)answer.StatusCode, Is.LessThan(500), said);
        using var me = await _host.Client.GetAsync("/account/me");
        Assert.That(await me.Content.ReadAsStringAsync(), Does.Contain(Ann));
    }
}
