using System.Net;
using LouisAgent.Api.Config;
using LouisAgent.Api.Contracts;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Sessions.Opening;

/// <summary>
/// A new chat this host can't open is a 400 for everyone who asks for it. Who may know how the host is set up reads
/// why, and a visitor reads a plain sentence while the log has the reason.
/// </summary>
/// <remarks>Not run beside other tests: the warning is read from the console, which every test shares.</remarks>
[NonParallelizable]
public class NewChatNotOpenedTests
{
    private const string Key = "test-key";

    /// <summary>The identity the door lets a visitor in as, whose one pack is switched off.</summary>
    private const string Guide = "guide";

    /// <summary>Why a chat with the guide can't open.</summary>
    private const string Reason =
        $"Toolset '{SwitchedPack.Name}' needs {SwitchedPack.Setting} to be set on this instance.";

    /// <summary>What a visitor reads instead; no chat was opened, so nothing is said to be kept.</summary>
    private const string PlainWords = "This chat can't be opened right now. Please try again later.";

    /// <summary>A visitor's refusal holds neither the reason nor the setting's name, and the log has both.</summary>
    [Test]
    public async Task AVisitor_ReadsAPlainSentence_AndTheLogHasTheReason()
    {
        var ((status, message), lines) = await TestConsole.ReadWhileAsync(() => OpenAsync(key: null));

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(message, Is.EqualTo(PlainWords));
            Assert.That(lines, Does.Contain($"A visitor's new chat couldn't be opened: {Reason}"));
        });
    }

    /// <summary>The key reads the reason itself, as it can act on it, and the log warns of no visitor.</summary>
    [Test]
    public async Task TheKey_StillReadsTheReason()
    {
        var (answer, lines) = await TestConsole.ReadWhileAsync(() => OpenAsync(Key));

        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.EqualTo((HttpStatusCode.BadRequest, Reason)));
            Assert.That(lines, Does.Not.Contain("new chat couldn't be opened"));
        });
    }

    /// <summary>
    /// Asks for a chat with the guide on a host whose door is open to it and whose pack it needs is off, with the key
    /// or, without one, as a visitor: the refusal's status and its words.
    /// </summary>
    private static async Task<(HttpStatusCode Status, string Message)> OpenAsync(string? key)
    {
        var lantern = new SwitchedPack { IsOff = true };
        var door = new OpenDoorOptions
        {
            Identities = [Guide],
            SessionsPerDay = 5
        };
        var guide = new FakeIdentity(Guide, packs: [SwitchedPack.Name], voice: TestAgent.OtherVoice);
        await using var app = ApiTestHost.Build(Key, morePacks: [lantern.Pack], moreIdentities: [guide],
            openDoor: door);
        await app.StartAsync();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/sessions");
        var opening = new CreateSessionRequest(null, null, null, [SwitchedPack.Name], Identity: Guide);
        request.Content = JsonContent.Create(opening, options: SessionJson.SnakeCase);
        if (key is not null) request.Headers.Add("x-api-key", key);
        using var refused = await app.GetTestClient().SendAsync(request);
        var error = await refused.Content.ReadFromJsonAsync<ApiError>();
        return (refused.StatusCode, error!.Error.Message);
    }
}
