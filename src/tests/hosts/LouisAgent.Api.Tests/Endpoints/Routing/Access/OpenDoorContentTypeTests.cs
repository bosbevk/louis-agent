using System.Net;
using System.Net.Http.Headers;
using LouisAgent.Api.Config;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Endpoints.Routing.Access;

/// <summary>
/// Only a post that says it is JSON opens a chat at the door. A browser lets another site's page send a plain text,
/// a form or an unnamed one without asking first, so those are the key's business and spend none of a visitor's chats.
/// </summary>
public class OpenDoorContentTypeTests
{
    private const string Key = "test-key";

    /// <summary>The body that opens the guide, when it is sent as JSON.</summary>
    private const string OpensTheGuide = """{"identity":"guide"}""";

    /// <summary>An open identity a visitor talks to with no key.</summary>
    private static readonly FakeIdentity Guide = new("guide", voice: TestAgent.OtherVoice);

    /// <summary>
    /// Posts another site's page can send are refused for the key they lack, and the visitor's day stays whole.
    /// </summary>
    [TestCase("text/plain")]
    [TestCase("application/x-www-form-urlencoded")]
    [TestCase("multipart/form-data; boundary=part")]
    [TestCase(null)]
    public async Task APostThatIsNotJson_IsRefused_AndSpendsNoChat(string? contentType)
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        var foreign = new[]
        {
            await PostAsync(client, OpensTheGuide, contentType), await PostAsync(client, OpensTheGuide, contentType)
        };
        var visitors = new[]
        {
            await PostAsync(client, OpensTheGuide, "application/json"),
            await PostAsync(client, OpensTheGuide, "application/json; charset=utf-8")
        };

        Assert.Multiple(() =>
        {
            Assert.That(foreign, Is.All.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(visitors, Is.All.EqualTo(HttpStatusCode.Created));
        });
    }

    /// <summary>A JSON opening the handler refuses still counts, so asking wrongly is no way to ask for ever.</summary>
    [Test]
    public async Task AJsonOpeningWithAnUnknownTimeZone_IsRefused_AndCounted()
    {
        const string noSuchZone = """{"identity":"guide","time_zone":"Nowhere/Atall"}""";
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        var first = await PostAsync(client, noSuchZone, "application/json");
        var second = await PostAsync(client, noSuchZone, "application/json");
        var third = await PostAsync(client, OpensTheGuide, "application/json");

        Assert.That((first, second, third),
            Is.EqualTo((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.TooManyRequests)));
    }

    /// <summary>The API behind the key, with the guide open twice a day to one visitor.</summary>
    private static async Task<WebApplication> StartAsync()
    {
        var door = new OpenDoorOptions
        {
            Identities = ["guide"],
            SessionsPerDay = 2
        };
        var app = ApiTestHost.Build(Key, moreIdentities: [Guide], openDoor: door);
        await app.StartAsync();
        return app;
    }

    /// <summary>What a post of this body is answered, sent as this type or as none, with no key.</summary>
    private static async Task<HttpStatusCode> PostAsync(HttpClient client, string body, string? contentType)
    {
        using var content = new StringContent(body);
        content.Headers.ContentType = contentType is null ? null : MediaTypeHeaderValue.Parse(contentType);
        using var response = await client.PostAsync("/v1/sessions", content);
        return response.StatusCode;
    }
}
