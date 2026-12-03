using System.Net;
using System.Net.Http.Json;
using LouisAgent.Api.Config;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Testing;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Budgets.Tests;

/// <summary>
/// A chat's budget routes answer only to who opened it, as its other routes do: another visitor gets 404 on each, and
/// the chat's own visitor doesn't.
/// </summary>
public class BudgetStrangerTests
{
    private const string ApiKey = "budgets-api-key";
    private const string AdminKey = "budgets-admin-key";

    /// <summary>The three budget routes under a chat: its visitor's day, its ask, and going on past it.</summary>
    private static readonly (HttpMethod Method, string Path)[] Routes =
    [
        (HttpMethod.Get, "budget"),
        (HttpMethod.Get, "budget/ask"),
        (HttpMethod.Post, "budget/ask/go-on")
    ];

    /// <summary>Each budget route of one visitor's chat, called by another visitor and by its own.</summary>
    [Test]
    public async Task EveryBudgetRoute_AnswersAnotherVisitor404()
    {
        await using var app = ApiTestHost.Build(ApiKey, adminKey: AdminKey, openDoor: new OpenDoorOptions
        {
            Identities = [TestAgent.Name],
            SessionsPerDay = 2,
            VisitorSalt = "a-secret"
        },
            services: (builder, host) => builder.AddLouisAgentBudgets(host),
            routes: api => api.MapLouisAgentBudgets(AdminKey));
        await app.StartAsync();
        using var client = app.GetTestClient();
        var mine = await OpenAsync(client, "203.0.113.5");
        var theirs = await OpenAsync(client, "198.51.100.7");

        var stranger = new List<HttpStatusCode>();
        var owner = new List<HttpStatusCode>();
        foreach (var (method, path) in Routes)
        {
            stranger.Add(await CallAsync(client, method, $"/v1/sessions/{mine.SessionId}/{path}", theirs.Secret));
            owner.Add(await CallAsync(client, method, $"/v1/sessions/{mine.SessionId}/{path}", mine.Secret));
        }

        Assert.Multiple(() =>
        {
            Assert.That(stranger, Is.All.EqualTo(HttpStatusCode.NotFound));
            Assert.That(owner, Has.None.EqualTo(HttpStatusCode.NotFound));
        });
    }

    /// <summary>A visitor at this address opens a chat with the test agent, with no key.</summary>
    private static async Task<SessionCreatedReply> OpenAsync(HttpClient client, string address)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/sessions");
        var opening = new CreateSessionRequest(null, null, null, Identity: TestAgent.Name);
        request.Content = JsonContent.Create(opening, options: SessionJson.SnakeCase);
        request.Headers.Add("X-Forwarded-For", address);
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!;
    }

    /// <summary>One call with this chat's secret.</summary>
    private static async Task<HttpStatusCode> CallAsync(HttpClient client, HttpMethod method, string path,
        string? secret)
    {
        using var request = new HttpRequestMessage(method, path);
        if (secret is not null) request.Headers.Add(ApiHeaders.ChatSecret, secret);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
