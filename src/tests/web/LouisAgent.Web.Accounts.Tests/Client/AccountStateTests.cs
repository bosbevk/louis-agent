using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Tests.Access;
using LouisAgent.Web.Storage;

namespace LouisAgent.Web.Accounts.Tests.Client;

/// <summary>The state is the one truth about who is signed in, and every change is announced once.</summary>
public class AccountStateTests
{
    private static readonly AccountInfo Ann = new("1", "home", "ann@x.test", "Ann", true, [], true);

    /// <summary>A state over this API, in a browser that keeps nothing.</summary>
    private static AccountState StateOver(HttpMessageHandler answers) =>
        new(new AccountApi(new HttpClient(answers) { BaseAddress = new Uri("http://localhost/") }),
            new ChatStore(new TabStorage(), new ChatSettings()));

    /// <summary>A state over an API whose every route answers this.</summary>
    private static AccountState State(HttpStatusCode status, string json = "") =>
        StateOver(new StubHandler(_ => new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        }));

    [Test]
    public async Task Load_ReadsThePerson_AndAnnounces()
    {
        var state = State(HttpStatusCode.OK,
            """{"userId":"1","tenantId":"home","email":"ann@x.test","displayName":"Ann","emailConfirmed":true,"logins":[],"hasPassword":true,"providers":[]}""");
        int announced = 0;
        state.Changed += () => announced++;

        await state.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(state.Enabled, Is.True);
            Assert.That(state.Me?.Email, Is.EqualTo(Ann.Email));
            Assert.That(state.SignedIn, Is.True);
            Assert.That(announced, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Load_OnAnInstanceWithoutAccounts_IsAGuest_WithAccountsOff()
    {
        var state = State(HttpStatusCode.NotFound);

        await state.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(state.Enabled, Is.False);
            Assert.That(state.SignedIn, Is.False);
            Assert.That(state.Loaded, Is.True);
        });
    }

    /// <summary>A page that reads who is here goes on when no answer comes, and nothing is taken for known.</summary>
    [Test]
    public async Task Load_WithoutAnAnswer_IsAGuest_AndNothingIsKnown()
    {
        var state = State(HttpStatusCode.InternalServerError);

        await state.LoadAsync();

        Assert.That((state.SignedIn, state.Loaded), Is.EqualTo((false, false)));
    }

    /// <summary>Somebody who signs out while a read is going stays signed out when its answer comes.</summary>
    [Test]
    public async Task ASignOut_WinsFromAReadThatWasGoing()
    {
        AccountState state = null!;
        state = StateOver(new StubHandler(_ =>
        {
            state.Clear();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Ann) };
        }));
        state.Set(Ann);

        await state.TryRefreshAsync();

        Assert.That((state.SignedIn, state.Loaded), Is.EqualTo((false, true)));
    }

    /// <summary>
    /// Two parts of a page read at once: the first answer serves whoever waits for it, and one that comes after a
    /// newer read's is let go.
    /// </summary>
    [TestCase(new[] { 0, 1 }, "first", "second")]
    [TestCase(new[] { 1, 0 }, "second", "second")]
    public async Task TwoReadsAtOnce_KeepTheNewestAnswerSoFar(int[] arriving, string afterOne, string afterBoth)
    {
        var answers = new WaitingAnswers();
        var state = StateOver(answers);
        state.Set(Ann);
        Task[] reads = [state.TryRefreshAsync(), state.LoadAsync()];
        answers.Give(1, "{}");
        var seen = new List<string?>();

        foreach (int read in arriving)
        {
            answers.Give(read == 0 ? 0 : 2, JsonSerializer.Serialize(
                Ann with { DisplayName = read == 0 ? "first" : "second" }, JsonSerializerOptions.Web));
            await reads[read];
            seen.Add(state.Me?.DisplayName);
        }

        Assert.That(seen, Is.EqualTo(new[] { afterOne, afterBoth }));
    }

    /// <summary>An API whose calls each wait, in the order they were made, until the test answers them.</summary>
    private sealed class WaitingAnswers : HttpMessageHandler
    {
        private readonly List<TaskCompletionSource<HttpResponseMessage>> _calls =
            [.. Enumerable.Range(0, 3).Select(_ => new TaskCompletionSource<HttpResponseMessage>())];

        private int _made;

        /// <summary>Answers this call with this JSON.</summary>
        public void Give(int call, string json) => _calls[call].SetResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken) => _calls[_made++].Task;
    }

    [Test]
    public void Set_AndClear_Announce()
    {
        var state = State(HttpStatusCode.NotFound);
        var seen = new List<bool>();
        state.Changed += () => seen.Add(state.SignedIn);

        state.Set(Ann);
        state.Clear();

        Assert.That(seen, Is.EqualTo(new[] { true, false }));
        Assert.That(state.Enabled, Is.True, "somebody signed in, so there are accounts");
    }

    /// <summary>Blazor's principal says who is signed in, and which tenant they are in now.</summary>
    [Test]
    public void ThePrincipal_SaysWho_AndInWhichTenant()
    {
        var principal = CookieAuthenticationStateProvider.PrincipalOf(Ann);

        Assert.Multiple(() =>
        {
            Assert.That(principal.Identity!.IsAuthenticated, Is.True);
            Assert.That(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, Is.EqualTo("1"));
            Assert.That(principal.FindFirst(ClaimTypes.Name)?.Value, Is.EqualTo("Ann"));
            Assert.That(principal.FindFirst(AccountClaims.Tenant)?.Value, Is.EqualTo("home"));
            Assert.That(CookieAuthenticationStateProvider.PrincipalOf(null).Identity!.IsAuthenticated, Is.False);
        });
    }

    /// <summary>Someone in no tenant is signed in, and has no claim that names one.</summary>
    [Test]
    public void ThePrincipal_OfSomeoneInNoTenant_NamesNone()
    {
        var principal = CookieAuthenticationStateProvider.PrincipalOf(Ann with { TenantId = null });

        Assert.That(principal.Identity!.IsAuthenticated, Is.True);
        Assert.That(principal.FindFirst(AccountClaims.Tenant), Is.Null);
    }
}
