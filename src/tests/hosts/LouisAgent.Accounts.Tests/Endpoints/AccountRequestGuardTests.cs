using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Endpoints;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Accounts.Tests.Endpoints;

/// <summary>
/// What a request must carry before its route runs. A route whose request is refused never runs, so nothing it does or
/// takes time over can tell whether an account exists.
/// </summary>
public class AccountRequestGuardTests
{
    /// <summary>What the route behind the guard answers.</summary>
    private const string RoutesAnswer = "the route's own answer";

    /// <summary>The refusal of an address for one of its characters.</summary>
    private const string NotAllowed = "Email: This email address has a character that can't be used.";

    /// <summary>Every request of Identity's that carries an address, with one over the limit in it.</summary>
    private static IEnumerable<TestCaseData> OverTheLimit()
    {
        string over = new('a', 257);
        return Cases(Bodies(over).Append(new InfoRequest { NewEmail = over }));
    }

    /// <summary>Every request of Identity's that needs an address, with none, in each way there can be none.</summary>
    private static IEnumerable<TestCaseData> WithoutAnAddress()
    {
        (string Email, string Name)[] none =
            [(null!, "null"), ("", "empty"), (" ", "a space"), ("\t \u00a0", "blanks")];
        return none.SelectMany(way => Cases(Bodies(way.Email), way.Name));
    }

    /// <summary>Every other text a route can't do without, left out, with the field the refusal is under.</summary>
    private static IEnumerable<TestCaseData> WithoutAField()
    {
        const string email = "ann@example.com";
        (object Body, string Field)[] missing =
        [
            (new RegisterRequest { Email = email, Password = null! }, "Password"),
            (new LoginRequest { Email = email, Password = null! }, "Password"),
            (new ResetPasswordRequest { Email = email, ResetCode = null!, NewPassword = "p" }, "ResetCode"),
            (new PasskeyLoginBody(null!), "CredentialJson"), (new PasskeyLoginBody(""), "CredentialJson"),
            (new PasskeyBody(null!, "Laptop"), "CredentialJson"), (new PasskeyBody("", "Laptop"), "CredentialJson")
        ];
        return missing.Select((m, i) =>
            new TestCaseData(m.Body, m.Field).SetArgDisplayNames($"{i} {m.Body.GetType().Name}", m.Field));
    }

    /// <summary>
    /// What a route does take: an address at its limit, an empty password, no address where none is needed, and no new
    /// password, which the password's own rules answer.
    /// </summary>
    private static IEnumerable<TestCaseData> Taken()
    {
        string atTheLimit = new('a', 256);
        return Cases([
            .. Bodies(atTheLimit), new RegisterRequest { Email = "a@b", Password = new string('p', 300) },
            new InfoRequest(), new InfoRequest { NewEmail = "" }, new InfoRequest { NewPassword = "p" },
            new ResetPasswordRequest { Email = "a@b", ResetCode = "c", NewPassword = null! },
            new SetPasswordBody(null!), new ExternalCodeBody(), new ProfileBody(null), new PasskeyLoginBody("{}")
        ]);
    }

    /// <summary>A body with an address over the limit is answered without its route running.</summary>
    [TestCaseSource(nameof(OverTheLimit))]
    public async Task ABodyOverTheLimit_NeverReachesItsRoute(object body)
    {
        object? answer = await SendAsync("", body);

        Assert.That(MessagesOf(answer), Is.EqualTo("Email: An email address is at most 256 characters."));
    }

    /// <summary>So is one in the address of the request: a changed email's link, and the passkeys' options.</summary>
    [TestCase("changedEmail")]
    [TestCase("email")]
    public async Task AQueryOverTheLimit_NeverReachesItsRoute(string name)
    {
        object? answer = await SendAsync($"?{name}={new string('a', 257)}");

        Assert.That(MessagesOf(answer), Is.EqualTo("Email: An email address is at most 256 characters."));
    }

    /// <summary>
    /// An address with a character .NET can't normalize is answered without its route running, in a body and in the
    /// address of the request.
    /// </summary>
    [TestCase("no character at all")]
    [TestCase("the first half of a letter")]
    [TestCase("the second half of a letter")]
    public async Task AnAddressThatCantBeRead_NeverReachesItsRoute(string character)
    {
        // Named, since an attribute can't hold them.
        string email = "a@example.com" + character switch
        {
            "no character at all" => "\ufffe",
            "the first half of a letter" => "\ud800",
            _ => "\udc00"
        };
        var bodies = Bodies(email).Append(new InfoRequest { NewEmail = email });
        foreach (object body in bodies) Assert.That(MessagesOf(await SendAsync("", body)), Is.EqualTo(NotAllowed));

        // Half a letter can't be written in an address, so only the other one comes that way.
        if (email.Any(char.IsSurrogate)) return;
        string query = Uri.EscapeDataString(email);
        Assert.That(MessagesOf(await SendAsync($"?changedEmail={query}")), Is.EqualTo(NotAllowed));
        Assert.That(MessagesOf(await SendAsync($"?email={query}")), Is.EqualTo(NotAllowed));
    }

    /// <summary>
    /// An address becomes its account's user name, so one with a character Identity allows in no user name never
    /// reaches a route that gives an account its address: registering, a change of address, and the link that makes it.
    /// </summary>
    [Test]
    public async Task AnAddressNoAccountCanHave_IsGivenToNone()
    {
        const string email = "o'neil@example.com";
        string link = $"?changedEmail={Uri.EscapeDataString(email)}";
        var register = new RegisterRequest { Email = email, Password = "p" };
        var change = new InfoRequest { NewEmail = email };

        Assert.That(MessagesOf(await SendAsync("", register)), Is.EqualTo(NotAllowed));
        Assert.That(MessagesOf(await SendAsync("", change)), Is.EqualTo(NotAllowed));
        Assert.That(MessagesOf(await SendAsync(link)), Is.EqualTo(NotAllowed));
    }

    /// <summary>
    /// Which characters are allowed is Identity's own setting, and every other route takes such an address, so
    /// whoever has one can still sign in and ask for a new password.
    /// </summary>
    [Test]
    public async Task AnAddressWithARareCharacter_ReachesEveryOtherRoute()
    {
        const string email = "o'neil@example.com";
        var others = Bodies(email).Where(body => body is not RegisterRequest);
        foreach (object body in others) Assert.That(await SendAsync("", body), Is.EqualTo(RoutesAnswer));

        var register = new RegisterRequest { Email = email, Password = "p" };
        Assert.That(await SendAsync("", register, allowed: "o'neil@xamp.c"), Is.EqualTo(RoutesAnswer));
        Assert.That(await SendAsync("", register, allowed: ""), Is.EqualTo(RoutesAnswer), "none named allows all");
    }

    /// <summary>A body that needs an address and has none is answered alike whichever route it is for.</summary>
    [TestCaseSource(nameof(WithoutAnAddress))]
    public async Task ABodyWithoutAnAddress_NeverReachesItsRoute(object body) =>
        Assert.That(MessagesOf(await SendAsync("", body)), Is.EqualTo("Email: Email must be given."));

    /// <summary>A body without another text its route needs says which.</summary>
    [TestCaseSource(nameof(WithoutAField))]
    public async Task ABodyWithoutAField_NeverReachesItsRoute(object body, string field) =>
        Assert.That(MessagesOf(await SendAsync("", body)), Is.EqualTo($"{field}: {field} must be given."));

    /// <summary>Everything a route can take reaches it.</summary>
    [TestCaseSource(nameof(Taken))]
    public async Task ABodyItsRouteCanTake_ReachesIt(object body) =>
        Assert.That(await SendAsync("?code=" + new string('c', 300), body), Is.EqualTo(RoutesAnswer));

    /// <summary>A call with no body and no address in its query reaches its route, as a passkey's options.</summary>
    [TestCase("")]
    [TestCase("?email=")]
    [TestCase("?email=%20%20")]
    [TestCase("?changedEmail=")]
    public async Task ACallWithNoAddress_ReachesItsRoute(string query) =>
        Assert.That(await SendAsync(query), Is.EqualTo(RoutesAnswer));

    /// <summary>A sign-in that asks for neither of Identity's two cookies is told how to ask for one.</summary>
    [TestCase(null, null)]
    [TestCase(false, null)]
    [TestCase(null, false)]
    [TestCase(false, false)]
    public async Task ASignInThatAsksForNoCookie_NeverReachesItsRoute(bool? lasting, bool? session)
    {
        object? answer = await SendAsync("", ASignIn, lasting, session);

        Assert.That(MessagesOf(answer), Is.EqualTo("useCookies: Signing in gives a cookie: ask for one with " +
            "useCookies=true, or useSessionCookies=true for one that ends with the browser."));
    }

    /// <summary>A sign-in that asks for either cookie reaches its route.</summary>
    [TestCase(true, null)]
    [TestCase(null, true)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public async Task ASignInThatAsksForACookie_ReachesItsRoute(bool? lasting, bool? session) =>
        Assert.That(await SendAsync("", ASignIn, lasting, session), Is.EqualTo(RoutesAnswer));

    /// <summary>Only signing in asks for a cookie, so every other route runs without one asked for.</summary>
    [Test]
    public async Task AnotherRoute_AsksForNoCookie()
    {
        var register = new RegisterRequest { Email = "a@b", Password = "p" };

        Assert.That(await SendAsync("", register, lasting: null), Is.EqualTo(RoutesAnswer));
    }

    /// <summary>A sign-in with all it needs.</summary>
    private static LoginRequest ASignIn => new() { Email = "a@b", Password = "p" };

    /// <summary>Identity's requests that need an address, each with this one.</summary>
    private static IEnumerable<object> Bodies(string email) =>
    [
        new RegisterRequest { Email = email, Password = "" }, new LoginRequest { Email = email, Password = "" },
        new ForgotPasswordRequest { Email = email },
        new ResetPasswordRequest { Email = email, ResetCode = "", NewPassword = "" },
        new ResendConfirmationEmailRequest { Email = email }
    ];

    /// <summary>A case for each body, named for its type and what else tells it apart.</summary>
    private static IEnumerable<TestCaseData> Cases(IEnumerable<object> bodies, string? detail = null) => bodies.Select(
        (body, i) => new TestCaseData(body).SetArgDisplayNames($"{i} {body.GetType().Name}", detail ?? ""));

    /// <summary>A refusal's messages, each after its field; the answer itself when it is no refusal.</summary>
    private static string? MessagesOf(object? answer) => answer is ValidationProblem refusal
        ? string.Join("; ", refusal.ProblemDetails.Errors.Select(error => $"{error.Key}: {error.Value.Single()}"))
        : answer?.ToString();

    /// <summary>
    /// One call through the guard, with the route behind it: what the browser is answered. It asks for the lasting
    /// cookie unless told otherwise, as a sign-in does, and a user name has the characters Identity allows by itself.
    /// </summary>
    private static async Task<object?> SendAsync(string query, object? body = null, bool? lasting = true,
        bool? session = null, string? allowed = null)
    {
        await using var services = new ServiceCollection()
            .Configure<IdentityOptions>(identity => identity.User.AllowedUserNameCharacters =
                allowed ?? identity.User.AllowedUserNameCharacters)
            .AddSingleton<ILookupNormalizer, UpperInvariantLookupNormalizer>().BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services, Request = { QueryString = new(query) } };
        var call = new DefaultEndpointFilterInvocationContext(http, body, lasting, session);
        return await AccountRequestGuard.Filter(call, _ => ValueTask.FromResult<object?>(RoutesAnswer));
    }
}
