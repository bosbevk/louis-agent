using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LouisAgent.Api.Budgets.Asks;
using LouisAgent.Api.Budgets.Check;
using LouisAgent.Api.Budgets.Store;
using LouisAgent.Api.Config;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Api.Testing;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Budgets.Tests;

/// <summary>
/// The budgets' routes, on the API in memory, behind the admin key: a budget put at its address is listed with what
/// has been spent, changed and removed; every reason to refuse one is said in words; and the store follows the
/// sessions' database.
/// </summary>
public class BudgetRoutesTests
{
    private const string AdminKey = "budgets-admin-key";

    /// <summary>The API's own key, which a visitor doesn't have; the open door lets them in without it.</summary>
    private const string ApiKey = "budgets-api-key";

    /// <summary>A day's budget for each visitor: half a dollar, warned at 80%, then stop.</summary>
    private static readonly Budget VisitorDay =
        new("visitor-day", BudgetFor.EachVisitor, BudgetScope.Day, 0.50m, [0.8m], BudgetAction.Stop);

    /// <summary>The API with the budgets, behind its key, its door open to the test agent, salted or not.</summary>
    private static WebApplication Host(string? salt = "a-secret") =>
        ApiTestHost.Build(ApiKey, adminKey: AdminKey, openDoor: new OpenDoorOptions
        {
            Identities = [TestAgent.Name],
            SessionsPerDay = 2,
            VisitorSalt = salt
        },
            services: (builder, host) => builder.AddLouisAgentBudgets(host),
            routes: api => api.MapLouisAgentBudgets(AdminKey));

    /// <summary>A client of the host that presents the admin key.</summary>
    private static async Task<HttpClient> ClientOf(WebApplication app)
    {
        await app.StartAsync();
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("x-api-key", AdminKey);
        return client;
    }

    /// <summary>Puts a budget at an address, written as the page writes it.</summary>
    private static Task<HttpResponseMessage> PutAsync(HttpClient client, string id, Budget budget) =>
        client.PutAsync($"/v1/admin/budgets/{id}", JsonContent.Create(budget, options: BudgetJson.Options));

    /// <summary>The list, read as the page reads it.</summary>
    private static async Task<BudgetsReply> ListAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<BudgetsReply>("/v1/admin/budgets", BudgetJson.Options))!;

    /// <summary>A budget put at its address is listed with what has been spent, changed, and then removed.</summary>
    [Test]
    public async Task ABudget_IsPutListedChangedAndRemoved()
    {
        await using var app = Host();
        var client = await ClientOf(app);

        using var put = await PutAsync(client, "visitor-day", VisitorDay);
        using var changed = await PutAsync(client, "visitor-day", VisitorDay with { LimitUsd = 2m });
        var listed = await ListAsync(client);
        using var removed = await client.DeleteAsync("/v1/admin/budgets/visitor-day");

        Assert.Multiple(async () =>
        {
            Assert.That(put.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(listed.Budgets.Select(budget => budget.LimitUsd), Is.EqualTo(new[] { 2m }));
            Assert.That(listed.Use.Unpriced, Is.Zero, "the test host keeps no ledger: an empty month");
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((await ListAsync(client)).Budgets, Is.Empty);
        });
    }

    /// <summary>
    /// A budget put or removed is what the check obeys from then on, with no restart; the check the turns ask is the
    /// same one.
    /// </summary>
    [Test]
    public async Task ABudgetPutOrRemoved_IsWhatTheCheckObeys()
    {
        await using var app = Host();
        var client = await ClientOf(app);
        var check = app.Services.GetRequiredService<BudgetCheck>();

        using var put = await PutAsync(client, "visitor-day", VisitorDay);
        var afterPut = check.InForce.Select(budget => budget.Id).ToList();
        using var removed = await client.DeleteAsync("/v1/admin/budgets/visitor-day");

        Assert.Multiple(() =>
        {
            Assert.That(app.Services.GetRequiredService<IBudgetCheck>(), Is.SameAs(check));
            Assert.That(afterPut, Is.EqualTo(new[] { "visitor-day" }));
            Assert.That(check.InForce, Is.Empty);
        });
    }

    /// <summary>Without the admin key, the budgets aren't there to read or change.</summary>
    [Test]
    public async Task WithoutTheAdminKey_TheBudgetsAreRefused()
    {
        await using var app = Host();
        await app.StartAsync();

        using var read = await app.GetTestClient().GetAsync("/v1/admin/budgets");

        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>A budget that can't be kept is refused with every reason, in words, and isn't kept.</summary>
    [Test]
    public async Task ABudgetWithProblems_IsRefusedWithEveryReason()
    {
        await using var app = Host();
        var client = await ClientOf(app);

        using var refused = await PutAsync(client, "visitor-day",
            VisitorDay with
            {
                LimitUsd = 0,
                WarnAt = [1m],
                Scope = BudgetScope.Month
            });

        string reason = await refused.Content.ReadAsStringAsync();
        Assert.Multiple(async () =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(reason, Does.Contain("more than $0").And.Contain("above 0 and below 1").And.Contain("a day"));
            Assert.That((await ListAsync(client)).Budgets, Is.Empty);
        });
    }

    /// <summary>A body that isn't a budget, or one whose id isn't its address's, is refused in words.</summary>
    [Test]
    public async Task ABodyThatIsntThisBudget_IsRefused()
    {
        await using var app = Host();
        var client = await ClientOf(app);

        var notABudget =
            new StringContent("""{"id":"visitor-day","scope":"week"}""", Encoding.UTF8, "application/json");
        using var unread = await client.PutAsync("/v1/admin/budgets/visitor-day", notABudget);
        using var elsewhere = await PutAsync(client, "month", VisitorDay);

        Assert.Multiple(async () =>
        {
            Assert.That(unread.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(await unread.Content.ReadAsStringAsync(), Does.Contain("sent as JSON"));
            Assert.That(elsewhere.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(await elsewhere.Content.ReadAsStringAsync(),
                Does.Contain("'visitor-day'").And.Contain("'month'"));
        });
    }

    /// <summary>A budget for each visitor needs the salt their tag is made with; a host with none refuses it.</summary>
    [Test]
    public async Task EachVisitorsBudget_WithNoSalt_IsRefused()
    {
        await using var app = Host(salt: null);
        var client = await ClientOf(app);

        using var refused = await PutAsync(client, "visitor-day", VisitorDay);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await refused.Content.ReadAsStringAsync(), Does.Contain("Api:Door:VisitorSalt"));
    }

    /// <summary>
    /// A visitor reads their own day by the session the door opened for them, with no key: their day's limit, and
    /// what they spent, nothing yet.
    /// </summary>
    [Test]
    public async Task AVisitor_ReadsTheirOwnDay_ByTheirSession_WithoutTheKey()
    {
        await using var app = Host();
        var admin = await ClientOf(app);
        using var put = await PutAsync(admin, "visitor-day", VisitorDay);
        var visitor = app.GetTestClient();

        string session = await OpenAsync(visitor);
        var day = await visitor.GetFromJsonAsync<VisitorBudgetReply>($"/v1/sessions/{session}/budget",
            BudgetJson.Options);

        Assert.That(day, Is.EqualTo(new VisitorBudgetReply(0.50m, 0m)));
    }

    /// <summary>
    /// A session the door didn't open, one with the key that names no open identity, is no visitor's, so it has no
    /// visitor's day.
    /// </summary>
    [Test]
    public async Task ASessionTheDoorDidntOpen_HasNoVisitorsDay()
    {
        await using var app = Host();
        await app.StartAsync();
        var keyed = app.GetTestClient();
        keyed.DefaultRequestHeaders.Add("x-api-key", ApiKey);

        string session = await OpenAsync(keyed, identity: null);
        using var day = await keyed.GetAsync($"/v1/sessions/{session}/budget");

        Assert.That(day.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>
    /// A chat's ask routes are mapped beside its own: a chat no ask budget stops has nothing to ask and
    /// nothing to go on from, and a chat that is gone isn't found.
    /// </summary>
    [Test]
    public async Task AChatsAskRoutes_AnswerForTheChat()
    {
        await using var app = Host();
        await app.StartAsync();
        var keyed = app.GetTestClient();
        keyed.DefaultRequestHeaders.Add("x-api-key", ApiKey);
        string session = await OpenAsync(keyed, identity: null);

        var state = await keyed.GetFromJsonAsync<BudgetAskReply>($"/v1/sessions/{session}/budget/ask",
            BudgetJson.Options);
        using var goOn = await keyed.PostAsync($"/v1/sessions/{session}/budget/ask/go-on", null);
        using var gone = await keyed.GetAsync("/v1/sessions/sess_gone/budget/ask");

        Assert.Multiple(() =>
        {
            Assert.That(state, Is.EqualTo(new BudgetAskReply(BudgetAskState.None)));
            Assert.That(goOn.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(gone.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    /// <summary>
    /// The admin's ask routes are behind the admin key: with it, the waiting list is read and an ask nobody
    /// made isn't found; without it, nothing is answered.
    /// </summary>
    [Test]
    public async Task TheAdminsAskRoutes_AreBehindTheAdminKey()
    {
        await using var app = Host();
        var admin = await ClientOf(app);
        var nobody = app.GetTestClient();

        var waiting = await admin.GetFromJsonAsync<WaitingBudgetAsksReply>("/v1/admin/budgets/asks",
            BudgetJson.Options);
        using var approve = await admin.PostAsync("/v1/admin/budgets/asks/sess_none/chat-cap/approve", null);
        using var refused = await nobody.GetAsync("/v1/admin/budgets/asks");

        Assert.Multiple(() =>
        {
            Assert.That(waiting?.Asks, Is.Empty);
            Assert.That(approve.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    /// <summary>Opens a session in this identity, the door's open one unless named, and gives its id.</summary>
    private static async Task<string> OpenAsync(HttpClient client, string? identity = TestAgent.Name)
    {
        var asking = new CreateSessionRequest(null, null, null, Identity: identity);
        using var opened = await client.PostAsync("/v1/sessions",
            JsonContent.Create(asking, options: SessionJson.SnakeCase));
        string reply = await opened.Content.ReadAsStringAsync();
        Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Created), reply);
        var body = JsonDocument.Parse(reply).RootElement;
        // A visitor's chat answers only to its secret, so the client sends it from now on, as the browser does.
        if (body.GetProperty("secret").GetString() is { } secret)
            client.DefaultRequestHeaders.Add(ApiHeaders.ChatSecret, secret);
        return body.GetProperty("session_id").GetString()!;
    }

    /// <summary>
    /// A host that keeps its chats in memory registers no database, and its budgets are kept in memory too; the
    /// MongoDB side is in the integration tests, where a MongoDB is.
    /// </summary>
    [Test]
    public void WithNoDatabase_TheBudgetsAreKeptInMemory()
    {
        using var app = ApiTestHost.Build(adminKey: AdminKey,
            services: (builder, host) => builder.AddLouisAgentBudgets(host));

        Assert.Multiple(() =>
        {
            Assert.That(app.Services.GetRequiredService<IBudgetStore>(), Is.TypeOf<InMemoryBudgetStore>());
            Assert.That(app.Services.GetRequiredService<IBudgetAskStore>(), Is.TypeOf<InMemoryBudgetAskStore>(),
                "the chats' asks too");
        });
    }
}
