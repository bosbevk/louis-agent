using System.Net;
using LouisAgent.Api.Budgets.Asks;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Testing;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Budgets.Tests.Asks;

/// <summary>
/// The ask of a chat the API reads back from its store, through the API itself: it stays, and can be answered, while
/// its chat is there, though the chat can't open now.
/// </summary>
public class StoredChatAskTests
{
    private const string AdminKey = "budgets-admin-key";

    /// <summary>The budget the chat asked to go past.</summary>
    private const string BudgetId = "each-chat";

    private static readonly DateTimeOffset AskedAt = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// A chat whose toolset was switched off since it opened is listed with the waiting asks, its ask is kept, and
    /// the owner can approve it.
    /// </summary>
    [Test]
    public async Task AChatThatCantOpenNow_KeepsItsWaitingAsk()
    {
        var chats = new KeptChats();
        var asks = new InMemoryBudgetAskStore();
        var lantern = new SwitchedPack();
        string id = await OpenAndAskAsync(chats, asks, lantern);

        lantern.IsOff = true;
        await using var app = await StartAsync(chats, asks, lantern);
        using var admin = app.GetTestClient();
        admin.DefaultRequestHeaders.Add("x-api-key", AdminKey);
        var listed = await admin.GetFromJsonAsync<WaitingBudgetAsksReply>("/v1/admin/budgets/asks",
            BudgetJson.Options);
        var kept = await asks.FindAsync(id, BudgetId);
        using var approved = await admin.PostAsync($"/v1/admin/budgets/asks/{id}/{BudgetId}/approve", null);

        Assert.Multiple(() =>
        {
            Assert.That(listed!.Asks.Select(ask => ask.Session), Is.EqualTo(new[] { id }));
            Assert.That(kept?.Answer, Is.EqualTo(BudgetAskAnswer.Waiting));
            Assert.That(approved.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        });
    }

    /// <summary>A chat opened on the switched pack, whose ask waits for the owner, on a host that then stops.</summary>
    private static async Task<string> OpenAndAskAsync(KeptChats chats, IBudgetAskStore asks, SwitchedPack lantern)
    {
        await using var app = await StartAsync(chats, asks, lantern);
        var opening = new CreateSessionRequest(null, null, null, [SwitchedPack.Name]);
        using var opened = await app.GetTestClient().PostAsJsonAsync("/v1/sessions", opening, SessionJson.SnakeCase);
        opened.EnsureSuccessStatusCode();
        var created = (await opened.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!;

        var ask = new BudgetAsk(created.SessionId, BudgetId, BudgetAskAnswer.Waiting, 0, AskedAt);
        await asks.SaveAsync(ask);
        return created.SessionId;
    }

    /// <summary>The API with the budgets, its chats and their asks kept in these stores.</summary>
    private static async Task<WebApplication> StartAsync(KeptChats chats, IBudgetAskStore asks, SwitchedPack lantern)
    {
        var app = ApiTestHost.Build(adminKey: AdminKey, morePacks: [lantern.Pack],
            services: (builder, host) =>
            {
                chats.AddTo(builder.Services);
                builder.AddLouisAgentBudgets(host);
                // Added after the budgets' own, so it wins: the asks outlive the host, as a database's do.
                builder.Services.AddSingleton(asks);
            },
            routes: api => api.MapLouisAgentBudgets(AdminKey));
        await app.StartAsync();
        return app;
    }
}
