using System.Net;
using System.Text;
using System.Text.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.Tenants;
using LouisAgent.Accounts.Contracts.TwoFactor;
using LouisAgent.Api.Contracts;
using LouisAgent.Web.Accounts.Client;

namespace LouisAgent.Web.Accounts.Tests.Client;

/// <summary>
/// The account client sends the header that makes the cookie count on every call, reads a guest as null, and turns
/// a refusal into an exception with what the route said.
/// </summary>
public class AccountApiTests
{
    /// <summary>A client whose API answers every call with this status and JSON.</summary>
    private static (AccountApi Api, StubHandler Handler) Api(HttpStatusCode status, string json = "")
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });
        return (new AccountApi(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") }), handler);
    }

    [Test]
    public async Task EveryCall_CarriesTheHeader()
    {
        var (api, handler) = Api(HttpStatusCode.OK);
        var sent = new List<string?>();
        var withHeaders = new StubHandler(request =>
        {
            sent.Add(request.Headers.TryGetValues(ApiHeaders.RequestedWith, out var v) ? v.Single() : null);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        api = new AccountApi(new HttpClient(withHeaders) { BaseAddress = new Uri("http://localhost/") });

        await api.LoginAsync(new LoginBody("a@x.test", "pw"));
        await api.LogoutAsync();
        await api.DeleteAccountAsync();

        Assert.That(sent,
            Is.EqualTo(new[]
            {
                ApiHeaders.RequestedWithWeb, ApiHeaders.RequestedWithWeb, ApiHeaders.RequestedWithWeb
            }));
        Assert.That(handler.Requests, Is.Empty);
    }

    [Test]
    public async Task Login_PostsTheBody_AndAsksForTheCookie()
    {
        var (api, handler) = Api(HttpStatusCode.OK);

        await api.LoginAsync(new LoginBody("a@x.test", "pw"));

        var request = handler.Requests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(request.Url, Is.EqualTo("http://localhost/account/login?useCookies=true"));
            Assert.That(request.Body,
                Is.EqualTo(
                    """{"email":"a@x.test","password":"pw","twoFactorCode":null,"twoFactorRecoveryCode":null}"""));
        });
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.NotFound)]
    public async Task Me_IsNull_ForAGuest_OrAnInstanceWithoutAccounts(HttpStatusCode status)
    {
        var (api, _) = Api(status);

        Assert.That(await api.MeAsync(), Is.Null);
    }

    [Test]
    public async Task Me_IsThePerson_WhenSignedIn()
    {
        var (api, _) = Api(HttpStatusCode.OK,
            """{"userId":"1","tenantId":"home","email":"a@x.test","displayName":"Ann","emailConfirmed":true,"logins":[],"hasPassword":true}""");

        var me = await api.MeAsync();

        // A record with a list compares the list by reference, so the fields are read one by one.
        Assert.Multiple(() =>
        {
            Assert.That((me!.UserId, me.TenantId, me.Email, me.DisplayName, me.EmailConfirmed, me.HasPassword),
                Is.EqualTo(("1", "home", "a@x.test", "Ann", true, true)));
            Assert.That(me.Logins, Is.Empty);
        });
    }

    [Test]
    public void ARefusedSignIn_ThrowsWithTheCode()
    {
        var (api, _) = Api(HttpStatusCode.Unauthorized, """{"status":401,"detail":"LockedOut"}""");

        var refused = Assert.ThrowsAsync<AccountApiException>(() => api.LoginAsync(new LoginBody("a@x.test", "pw")));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Status, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(refused.Problem.Detail, Is.EqualTo("LockedOut"));
        });
    }

    /// <summary>The code goes to its own route, as the contract's record.</summary>
    [Test]
    public async Task ACodeAfterAProvider_IsPosted()
    {
        var (api, handler) = Api(HttpStatusCode.OK);

        await api.SignInWithCodeAsync(new ExternalCodeBody(TwoFactorCode: "123456"));

        Assert.That(handler.Requests.Select(r => (r.Url, r.Body)), Is.EqualTo(new[]
        {
            ("http://localhost/account/external/code",
                (string?)"""{"twoFactorCode":"123456","twoFactorRecoveryCode":null}""")
        }));
    }

    /// <summary>The tenants to choose from are read as the route orders them, with the one the person is in.</summary>
    [Test]
    public async Task TheTenants_AreRead_WithTheChosenOne()
    {
        var (api, handler) = Api(HttpStatusCode.OK,
            """{"tenants":[{"id":"acme","name":"Acme","chosen":false},{"id":"home","name":"Home","chosen":true}]}""");

        var reply = await api.ReadTenantsAsync();

        Assert.Multiple(() =>
        {
            Assert.That(handler.Requests.Select(r => (r.Method, r.Url)),
                Is.EqualTo(new[] { (HttpMethod.Get, "http://localhost/account/tenants") }));
            Assert.That(reply.Tenants, Is.EqualTo(new[]
            {
                new TenantChoice("acme", "Acme", false), new TenantChoice("home", "Home", true)
            }));
        });
    }

    /// <summary>The choice goes to its own route, as the contract's record.</summary>
    [Test]
    public async Task ATenant_IsChosen_ByItsId()
    {
        var (api, handler) = Api(HttpStatusCode.NoContent);

        await api.ChooseTenantAsync(new ChooseTenantBody("acme"));

        Assert.That(handler.Requests.Select(r => (r.Method, r.Url, r.Body)), Is.EqualTo(new[]
        {
            (HttpMethod.Put, "http://localhost/account/tenant", (string?)"""{"id":"acme"}""")
        }));
    }

    /// <summary>A tenant that isn't theirs here now is a refusal the page can tell by its status.</summary>
    [Test]
    public void ATenantThatIsntTheirs_IsARefusal()
    {
        var (api, _) = Api(HttpStatusCode.NotFound);

        var refused = Assert.ThrowsAsync<AccountApiException>(() =>
            api.ChooseTenantAsync(new ChooseTenantBody("another")));

        Assert.That(refused!.Status, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Enabled_IsWhetherTheProvidersRouteAnswers()
    {
        var (on, _) = Api(HttpStatusCode.OK, """{"providers":[]}""");
        var (off, _) = Api(HttpStatusCode.NotFound);

        Assert.Multiple(async () =>
        {
            Assert.That(await on.EnabledAsync(), Is.True);
            Assert.That(await off.EnabledAsync(), Is.False);
        });
    }

    /// <summary>
    /// A host with accounts, asked at an address of none of its products, says so with its 404. There are accounts
    /// then, and nobody is signed in here.
    /// </summary>
    [Test]
    public async Task AHostWithNoProductHere_HasAccounts_AndNobodySignedIn()
    {
        var (api, _) = Api(HttpStatusCode.NotFound, """{"status":404,"detail":"NoProductHere"}""");

        Assert.That((await api.MeAsync(), await api.EnabledAsync()), Is.EqualTo(((AccountInfo?)null, true)));
    }

    /// <summary>A new app is asked for with no body, and confirmed with the proposal as it came.</summary>
    [Test]
    public async Task ANewApp_IsProposed_ThenConfirmedWithItsCode()
    {
        var (proposing, asked) = Api(HttpStatusCode.OK, """{"sharedKey":"ABCD","proposal":"sealed"}""");
        var (confirming, sent) = Api(HttpStatusCode.OK,
            """{"sharedKey":"ABCD","recoveryCodesLeft":10,"recoveryCodes":["a-b"],"isTwoFactorEnabled":true,"isMachineRemembered":false}""");

        var proposed = await proposing.ProposeAuthenticatorAsync();
        var now = await confirming.ConfirmAuthenticatorAsync(new ConfirmAuthenticatorBody(proposed.Proposal, "123456"));

        Assert.Multiple(() =>
        {
            Assert.That(proposed, Is.EqualTo(new AuthenticatorProposalReply("ABCD", "sealed")));
            Assert.That((now.IsTwoFactorEnabled, now.RecoveryCodes), Is.EqualTo((true, new[] { "a-b" })));
            Assert.That(asked.Requests.Concat(sent.Requests).Select(r => (r.Method, r.Url, r.Body)), Is.EqualTo(new[]
            {
                (HttpMethod.Post, "http://localhost/account/authenticator", null),
                (HttpMethod.Post, "http://localhost/account/authenticator/confirm",
                    (string?)"""{"proposal":"sealed","code":"123456"}""")
            }));
        });
    }

    /// <summary>
    /// Where a call promises something, an answer that holds nothing can't be read, as one that is no JSON can't.
    /// </summary>
    [TestCaseSource(nameof(CallsThatPromiseSomething))]
    public void AnAnswerThatHoldsNothing_CannotBeRead(Func<AccountApi, Task> call)
    {
        var (api, _) = Api(HttpStatusCode.OK, "null");

        Assert.ThrowsAsync<JsonException>(() => call(api));
    }

    private static IEnumerable<TestCaseData> CallsThatPromiseSomething()
    {
        yield return Case("the profile", api => api.UpdateProfileAsync(new ProfileBody("Ann")));
        yield return Case("the tenants", api => api.ReadTenantsAsync());
        yield return Case("two-factor", api => api.TwoFactorAsync(new TwoFactorBody()));
        yield return Case("the providers", api => api.ProvidersAsync());
        yield return Case("a new app", api => api.ProposeAuthenticatorAsync());
        yield return Case("a new app's code",
            api => api.ConfirmAuthenticatorAsync(new ConfirmAuthenticatorBody("sealed", "123456")));

        static TestCaseData Case(string name, Func<AccountApi, Task> call) =>
            new TestCaseData(call).SetArgDisplayNames(name);
    }

    /// <summary>
    /// A host with no accounts answers its own page to every address it doesn't map: that is nobody signed in, no
    /// accounts and no providers, never a JSON error.
    /// </summary>
    [Test]
    public async Task AHostThatAnswersItsPage_HasNoAccounts_NobodySignedIn_AndNoProviders()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<!DOCTYPE html><html></html>", Encoding.UTF8, "text/html")
        });
        var api = new AccountApi(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

        Assert.That((await api.MeAsync(), await api.EnabledAsync()), Is.EqualTo(((AccountInfo?)null, false)));
        Assert.That((await api.ProvidersAsync()).Providers, Is.Empty);
    }

    /// <summary>
    /// The API's own site answers the account routes with its page and a 404: nobody is signed in, there are no
    /// accounts, and the providers' call is a refusal the components show as none.
    /// </summary>
    [Test]
    public async Task AHostThatAnswersItsPageWithA404_HasNoAccounts_AndRefusesTheProviders()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("<!DOCTYPE html><html></html>", Encoding.UTF8, "text/html")
        });
        var api = new AccountApi(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

        Assert.That((await api.MeAsync(), await api.EnabledAsync()), Is.EqualTo(((AccountInfo?)null, false)));
        Assert.ThrowsAsync<AccountApiException>(() => api.ProvidersAsync());
    }
}
