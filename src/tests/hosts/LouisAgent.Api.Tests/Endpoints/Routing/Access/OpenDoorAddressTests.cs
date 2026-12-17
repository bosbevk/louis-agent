using System.Net;
using LouisAgent.Api.Config;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Endpoints.Routing.Access;

/// <summary>
/// The day's cap counts the address the proxy saw, the last one forwarded. The ones before it are the caller's own
/// words, so they get nobody past the cap and spend nobody else's chats.
/// </summary>
public class OpenDoorAddressTests
{
    private const string Key = "test-key";

    /// <summary>The address of whoever tries to get round the cap.</summary>
    private const string Caller = "203.0.113.5";

    /// <summary>The address of a visitor who did nothing.</summary>
    private const string Visitor = "198.51.100.7";

    /// <summary>An open identity a visitor talks to with no key.</summary>
    private static readonly FakeIdentity Guide = new("guide", voice: TestAgent.OtherVoice);

    /// <summary>A new made-up address in front of the real one each time still reaches the cap.</summary>
    [Test]
    public async Task AMadeUpAddress_GetsNobodyPastTheCap()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        var first = await OpenAsync(client, $"192.0.2.1, {Caller}");
        var second = await OpenAsync(client, $"192.0.2.2, {Caller}");
        var third = await OpenAsync(client, $"192.0.2.3, {Caller}");

        Assert.That((first, second, third),
            Is.EqualTo((HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.TooManyRequests)));
    }

    /// <summary>Naming another visitor's address leaves that visitor their whole day.</summary>
    [Test]
    public async Task NamingAnotherVisitorsAddress_SpendsNoneOfTheirs()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        await OpenAsync(client, $"{Visitor}, {Caller}");
        await OpenAsync(client, $"{Visitor}, {Caller}");
        var theirFirst = await OpenAsync(client, Visitor);
        var theirSecond = await OpenAsync(client, Visitor);

        Assert.That((theirFirst, theirSecond), Is.EqualTo((HttpStatusCode.Created, HttpStatusCode.Created)));
    }

    /// <summary>
    /// A host with no proxy in front believes no forwarded address: whoever wrote the header wrote all of it.
    /// </summary>
    [Test]
    public async Task WithNoProxyInFront_AForwardedAddressCountsForNothing()
    {
        await using var app = await StartAsync(behindAProxy: false);
        using var client = app.GetTestClient();

        var first = await OpenAsync(client, "192.0.2.1");
        var second = await OpenAsync(client, "192.0.2.2");
        var third = await OpenAsync(client, "192.0.2.3");

        Assert.That((first, second, third),
            Is.EqualTo((HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.TooManyRequests)));
    }

    /// <summary>The API behind the key, with the guide open twice a day to one visitor.</summary>
    private static async Task<WebApplication> StartAsync(bool behindAProxy = true)
    {
        var door = new OpenDoorOptions
        {
            Identities = ["guide"],
            SessionsPerDay = 2
        };
        var app = ApiTestHost.Build(Key, moreIdentities: [Guide], openDoor: door, behindAProxy: behindAProxy);
        await app.StartAsync();
        return app;
    }

    /// <summary>What a visitor is answered who opens the guide with these forwarded addresses.</summary>
    private static async Task<HttpStatusCode> OpenAsync(HttpClient client, string forwarded)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/sessions");
        var guide = new CreateSessionRequest(null, null, null, Identity: "guide");
        request.Content = JsonContent.Create(guide, options: SessionJson.SnakeCase);
        request.Headers.Add("X-Forwarded-For", forwarded);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
