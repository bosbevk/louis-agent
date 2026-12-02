using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Testing;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Endpoints.Sessions;

/// <summary>
/// A chat answers only to who opened it: every route that takes a chat's id answers another person 404, as for a
/// chat that never was, and the chat stays its owner's.
/// </summary>
public class StrangerTests
{
    private const string Key = "test-key";

    /// <summary>The header the test's own middleware reads the signed-in person from.</summary>
    private const string PersonHeader = "x-test-person";

    /// <summary>How many routes take a chat's id: five of the chat itself, four of its approvals and skills.</summary>
    private const int ChatRoutes = 9;

    /// <summary>A body every route that takes one can read: a message's text.</summary>
    private const string Body = """{ "text": "hi" }""";

    /// <summary>Every route that takes a chat's id, apart from the admin's, which needs the admin's key.</summary>
    [Test]
    public async Task EveryChatRoute_AnswersAnotherPerson404()
    {
        await using var app = ApiTestHost.Build(apiKey: Key, beforeTheGate: PlayThePerson);
        await app.StartAsync();
        using var client = app.GetTestClient();
        string chat = await OpenAsync(client, "ann");

        // Each route called by the stranger, then by the owner, who must get past the lookup on every one.
        var stranger = new Dictionary<string, HttpStatusCode>();
        var owner = new Dictionary<string, HttpStatusCode>();
        foreach (var route in ApiTestHost.ListRoutes(app).Where(IsAChatRoute))
        {
            foreach (string method in MethodsOf(route).Where(method => method != "DELETE"))
            {
                string name = $"{method} {ApiTestHost.ReadPattern(route)}";
                stranger[name] = await CallAsync(client, method, route, chat, "bob");
                owner[name] = await CallAsync(client, method, route, chat, "ann");
            }
        }

        var strangersDelete = await DeleteAsync(client, chat, "bob");

        Assert.Multiple(async () =>
        {
            Assert.That(stranger, Has.Count.EqualTo(ChatRoutes - 1), "every chat route but the delete was called");
            Assert.That(stranger.Where(answer => answer.Value != HttpStatusCode.NotFound), Is.Empty);
            Assert.That(owner.Where(answer => answer.Value == HttpStatusCode.NotFound), Is.Empty,
                "the owner finds the chat on every route");
            Assert.That(strangersDelete, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await GetAsync(client, chat, "ann"), Is.EqualTo(HttpStatusCode.OK), "still the owner's");
        });
        await app.StopAsync();
    }

    /// <summary>Puts the person the request names in its header on it, as the accounts' cookie would.</summary>
    private static void PlayThePerson(IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            if (context.Request.Headers[PersonHeader].FirstOrDefault() is { } person)
                context.User = new ClaimsPrincipal(
                    new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, person)], "cookie"));
            return next(context);
        });

    /// <summary>Opens a chat as this person, signed in, with no key.</summary>
    private static async Task<string> OpenAsync(HttpClient client, string person)
    {
        using var request = As(person, new HttpRequestMessage(HttpMethod.Post, "/v1/sessions"));
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase);
        return created!.SessionId;
    }

    /// <summary>A route's call as this person, its chat's id in place and any other part a name.</summary>
    private static async Task<HttpStatusCode> CallAsync(HttpClient client, string method, RouteEndpoint route,
        string chat, string person)
    {
        string path = ApiTestHost.ReadPattern(route).Replace("{id}", chat).Replace("{requestId}", "req_1")
            .Replace("{name}", "word-count");
        using var request = As(person, new HttpRequestMessage(new HttpMethod(method), path));
        if (method != "GET") request.Content = new StringContent(Body, Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    /// <summary>The chat read as this person.</summary>
    private static async Task<HttpStatusCode> GetAsync(HttpClient client, string chat, string person)
    {
        using var request = As(person, new HttpRequestMessage(HttpMethod.Get, $"/v1/sessions/{chat}"));
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    /// <summary>The chat ended as this person.</summary>
    private static async Task<HttpStatusCode> DeleteAsync(HttpClient client, string chat, string person)
    {
        using var request = As(person, new HttpRequestMessage(HttpMethod.Delete, $"/v1/sessions/{chat}"));
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    /// <summary>A request as the web app sends it for a signed-in person.</summary>
    private static HttpRequestMessage As(string person, HttpRequestMessage request)
    {
        request.Headers.Add(PersonHeader, person);
        request.Headers.Add(ApiHeaders.RequestedWith, ApiHeaders.RequestedWithWeb);
        return request;
    }

    /// <summary>A route under the chats that takes a chat's id, not the admin's.</summary>
    private static bool IsAChatRoute(RouteEndpoint route) =>
        route.RoutePattern.RawText is { } pattern && pattern.Contains("/sessions/{id}") && !pattern.Contains("admin");

    /// <summary>The methods a route answers.</summary>
    private static IEnumerable<string> MethodsOf(RouteEndpoint route) =>
        route.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"];
}
