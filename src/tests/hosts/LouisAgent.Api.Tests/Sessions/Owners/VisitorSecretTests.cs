using System.Net;
using System.Net.Http.Json;
using LouisAgent.Api.Config;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Testing;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Sessions.Owners;

/// <summary>
/// A visitor's chat is given a secret as it opens, and answers only to a call that brings it back; a chat the guide's
/// turn asks for from it answers to the same secret, and nobody may hang a chat of their own from another's.
/// </summary>
public class VisitorSecretTests
{
    private const string Key = "test-key";

    /// <summary>An open identity a visitor talks to with no key.</summary>
    private static readonly FakeIdentity Guide = new("guide", voice: TestAgent.OtherVoice);

    /// <summary>A visitor's chat answers to its own secret, not to none, and not to another chat's.</summary>
    [Test]
    public async Task AVisitorsChat_AnswersOnlyWithItsSecret()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();
        var mine = await OpenAsync(client, "203.0.113.5");
        var theirs = await OpenAsync(client, "198.51.100.7");

        var withNone = await ReadAsync(client, mine.SessionId, null);
        var withTheirs = await ReadAsync(client, mine.SessionId, theirs.Secret);
        var withMine = await ReadAsync(client, mine.SessionId, mine.Secret);

        Assert.Multiple(() =>
        {
            Assert.That(mine.Secret, Is.Not.Null.And.Not.Empty);
            Assert.That((withNone, withTheirs), Is.EqualTo((HttpStatusCode.NotFound, HttpStatusCode.NotFound)));
            Assert.That(withMine, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    /// <summary>
    /// The chat the guide's turn opens with the key from a visitor's chat takes that chat's owner, so the visitor's
    /// window reaches it with the secret they hold; its own reply hands back no secret.
    /// </summary>
    [Test]
    public async Task AChatAskedForFromAVisitorsChat_AnswersToTheSameSecret()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();
        var guide = await OpenAsync(client, "203.0.113.5");

        using var asked = new HttpRequestMessage(HttpMethod.Post, "/v1/sessions");
        string parent = $"{guide.SessionId}#1";
        var fromTheGuide = new CreateSessionRequest(null, null, null, Parent: parent, Identity: "guide");
        asked.Content = JsonContent.Create(fromTheGuide, options: SessionJson.SnakeCase);
        asked.Headers.Add("x-api-key", Key);
        using var opened = await client.SendAsync(asked);
        var child = (await opened.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!;

        Assert.Multiple(async () =>
        {
            Assert.That(child.Secret, Is.Null);
            Assert.That(await ReadAsync(client, child.SessionId, guide.Secret), Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await ReadAsync(client, child.SessionId, null), Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    /// <summary>A visitor can't open a chat under another visitor's: the parent is as if it never was.</summary>
    [Test]
    public async Task AParentThatIsntTheCallers_IsRefused()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();
        var theirs = await OpenAsync(client, "198.51.100.7");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/sessions");
        var under = new CreateSessionRequest(null, null, null, Parent: theirs.SessionId, Identity: "guide");
        request.Content = JsonContent.Create(under, options: SessionJson.SnakeCase);
        request.Headers.Add("X-Forwarded-For", "203.0.113.5");
        using var refused = await client.SendAsync(request);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>The API behind the key, with the guide open to visitors.</summary>
    private static async Task<WebApplication> StartAsync()
    {
        var door = new OpenDoorOptions
        {
            Identities = ["guide"],
            SessionsPerDay = 5
        };
        var app = ApiTestHost.Build(Key, moreIdentities: [Guide], openDoor: door);
        await app.StartAsync();
        return app;
    }

    /// <summary>A visitor at this address opens the guide, with no key.</summary>
    private static async Task<SessionCreatedReply> OpenAsync(HttpClient client, string address)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/sessions");
        var guide = new CreateSessionRequest(null, null, null, Identity: "guide");
        request.Content = JsonContent.Create(guide, options: SessionJson.SnakeCase);
        request.Headers.Add("X-Forwarded-For", address);
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!;
    }

    /// <summary>The chat read with this secret, or none.</summary>
    private static async Task<HttpStatusCode> ReadAsync(HttpClient client, string chat, string? secret)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/v1/sessions/{chat}");
        if (secret is not null) request.Headers.Add(ApiHeaders.ChatSecret, secret);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
