using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Api.Config.Settings;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Testing;
using LouisAgent.Choices;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// A session keeps the photos and PDFs sent with its messages, by name, for a tool to read. A file of a kind a model
/// can't read, one over the host's file size (10 MB unless it says otherwise), or one that would take the session's
/// files past the host's total (20 MB) is refused with a 400 that says which check, and a text attachment is kept as
/// it always was.
/// </summary>
public class SessionFilesKeptTests
{
    /// <summary>A megabyte, as the limits count one.</summary>
    private const int Megabyte = 1024 * 1024;

    /// <summary>A model that answers in a few words.</summary>
    private static FakeChatClient Answers() =>
        new(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Got it.")));

    /// <summary>A photo or a PDF of this many bytes, as a message carries one.</summary>
    private static AttachmentRequest File(string name, int bytes, string mediaType = "image/jpeg") =>
        new(name, null, new byte[bytes], mediaType);

    /// <summary>An API with one open session, and its id; with the host's settings given, if any.</summary>
    private static async Task<(WebApplication App, HttpClient Client, string Id)> OpenAsync(
        params (string Key, string Value)[] settings)
    {
        var app = ApiTestHost.Build(model: Answers(), services: (builder, _) =>
        {
            foreach (var (key, value) in settings) builder.Configuration[key] = value;
        });
        await app.StartAsync();
        var client = app.GetTestClient();

        var opening = new CreateSessionRequest(null, null, null, [TestToolset.Files.Wire()]);
        using var opened = await client.PostAsJsonAsync("/v1/sessions", opening);
        using var body = JsonDocument.Parse(await opened.Content.ReadAsStringAsync());
        return (app, client, body.RootElement.GetProperty("session_id").GetString()!);
    }

    /// <summary>Sends a message with these attachments, and reads its answer to the end.</summary>
    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string id,
        params AttachmentRequest[] attachments)
    {
        var message = new SendMessageRequest("Check this", [.. attachments]);
        var answer = await client.PostAsJsonAsync($"/v1/sessions/{id}/messages", message);
        await answer.Content.ReadAsStringAsync();
        return answer;
    }

    /// <summary>The session the API holds under this id.</summary>
    private static AgentSession Session(WebApplication app, string id) =>
        app.Services.GetRequiredService<AgentSessions>().Get(id)!;

    /// <summary>A JPEG of 1 MB is kept, by its name, its kind and its size.</summary>
    [Test]
    public async Task AJpegOfOneMegabyte_IsKept_ByItsNameKindAndSize()
    {
        var (app, client, id) = await OpenAsync();
        await using var _ = app;

        using var answer = await SendAsync(client, id, File("account.jpg", Megabyte));
        var kept = Session(app, id).Files.Find("account.jpg");

        Assert.Multiple(() =>
        {
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(kept?.MediaType, Is.EqualTo(FileMediaType.Jpeg));
            Assert.That(kept?.Bytes.Length, Is.EqualTo(Megabyte));
            Assert.That(Session(app, id).Files.Find("ACCOUNT.JPG"), Is.SameAs(kept),
                "whatever the case of its letters");
        });
    }

    /// <summary>The same name again replaces the file it had.</summary>
    [Test]
    public async Task TheSameNameAgain_ReplacesTheFile()
    {
        var (app, client, id) = await OpenAsync();
        await using var _ = app;

        using var first = await SendAsync(client, id, File("account.pdf", Megabyte, "application/pdf"));
        using var second = await SendAsync(client, id, File("account.pdf", 2 * Megabyte, "application/pdf"));

        Assert.That(Session(app, id).Files.Find("account.pdf")?.Bytes.Length, Is.EqualTo(2 * Megabyte));
    }

    /// <summary>A kind a model can't read is refused with a 400 that names it, and nothing is kept.</summary>
    [Test]
    public async Task AKindAModelCantRead_IsRefused_NamingTheKind()
    {
        var (app, client, id) = await OpenAsync();
        await using var _ = app;

        using var answer = await SendAsync(client, id, File("scan.tiff", Megabyte, "image/tiff"));

        Assert.Multiple(async () =>
        {
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(await answer.Content.ReadAsStringAsync(), Does.Contain("image/tiff"));
            Assert.That(Session(app, id).Files.Find("scan.tiff"), Is.Null);
        });
    }

    /// <summary>A file over 10 MB is refused with a 400 that names the limit.</summary>
    [Test]
    public async Task AFileOverTenMegabytes_IsRefused_NamingTheLimit()
    {
        var (app, client, id) = await OpenAsync();
        await using var _ = app;

        using var answer = await SendAsync(client, id, File("big.jpg", 10 * Megabyte + 1));

        Assert.Multiple(async () =>
        {
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(await answer.Content.ReadAsStringAsync(), Does.Contain("10 MB"));
            Assert.That(Session(app, id).Files.Find("big.jpg"), Is.Null);
        });
    }

    /// <summary>
    /// A host that sets a file size of its own, in <c>Api:Limits:FileBytes</c>, refuses a file over it with a 400
    /// that names that size, and a chat's total of its own the same way.
    /// </summary>
    [Test]
    public async Task TheHostsOwnSizes_AreTheOnesKept()
    {
        var (app, client, id) = await OpenAsync(($"{ApiSettingsBinding.LimitsSection}:FileBytes", $"{Megabyte}"),
            ($"{ApiSettingsBinding.LimitsSection}:ChatFileBytes", $"{3 * Megabyte}"));
        await using var _ = app;

        using var tooLarge = await SendAsync(client, id, File("big.jpg", 2 * Megabyte));
        using var first = await SendAsync(client, id, File("one.jpg", Megabyte), File("two.jpg", Megabyte));
        using var tooMany = await SendAsync(client, id, File("three.jpg", Megabyte), File("four.jpg", Megabyte));

        Assert.Multiple(async () =>
        {
            Assert.That(tooLarge.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(await tooLarge.Content.ReadAsStringAsync(), Does.Contain("at most 1 MB"));
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(tooMany.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(await tooMany.Content.ReadAsStringAsync(), Does.Contain("at most 3 MB"));
        });
    }

    /// <summary>
    /// A file that would take the session's files past 20 MB is refused with a 400 that names that limit, and the
    /// files it kept before stay.
    /// </summary>
    [Test]
    public async Task AFileThatWouldTakeTheSessionPastTwentyMegabytes_IsRefused_NamingThatLimit()
    {
        var (app, client, id) = await OpenAsync();
        await using var _ = app;

        using var first = await SendAsync(client, id, File("one.jpg", 9 * Megabyte), File("two.jpg", 9 * Megabyte));
        using var answer = await SendAsync(client, id, File("three.jpg", 3 * Megabyte));

        Assert.Multiple(async () =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(await answer.Content.ReadAsStringAsync(), Does.Contain("20 MB"));
            Assert.That(Session(app, id).Files.Find("three.jpg"), Is.Null);
            Assert.That(Session(app, id).Files.Find("one.jpg"), Is.Not.Null);
        });
    }

    /// <summary>A file of a few bytes, as a tool hands one over.</summary>
    private static SessionFile Handed(string name, int bytes) =>
        new(name, FileMediaType.Jpeg, new byte[bytes]);

    /// <summary>A JPEG a tool hands over is kept, and found by its name afterwards.</summary>
    [Test]
    public async Task AJpegAToolHandsOver_IsKept_AndFound()
    {
        var (app, client, id) = await OpenAsync();
        await using var _ = app;
        var picture = Handed("gate-1", Megabyte);

        var kept = Session(app, id).Files.TryKeep(picture, out var why);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.True);
            Assert.That(why, Is.Null);
            Assert.That(Session(app, id).Files.Find("gate-1"), Is.SameAs(picture));
        });
    }

    /// <summary>A file past the host's file size is refused as too large, with its size and the limit.</summary>
    [Test]
    public async Task AFileAToolHandsOver_PastTheFileSize_IsRefused_TooLarge_WithBothNumbers()
    {
        var (app, client, id) = await OpenAsync();
        await using var _ = app;

        var kept = Session(app, id).Files.TryKeep(Handed("gate-1", 10 * Megabyte + 1), out var why);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.False);
            Assert.That(why, Is.EqualTo(new FileNotKept(FileNotKeptReason.TooLarge, 10 * Megabyte + 1, 10 * Megabyte)));
            Assert.That(Session(app, id).Files.Find("gate-1"), Is.Null);
        });
    }

    /// <summary>A file that would take the chat past its total is refused as chat full, and earlier files stay.</summary>
    [Test]
    public async Task AFileAToolHandsOver_PastTheChatsTotal_IsRefused_ChatFull_AndEarlierFilesStay()
    {
        var (app, client, id) = await OpenAsync();
        await using var _ = app;
        Session(app, id).Files.TryKeep(Handed("one", 9 * Megabyte), out var firstWhy);
        Session(app, id).Files.TryKeep(Handed("two", 9 * Megabyte), out var secondWhy);
        Assert.That((firstWhy, secondWhy), Is.EqualTo(((FileNotKept?)null, (FileNotKept?)null)));

        var kept = Session(app, id).Files.TryKeep(Handed("three", 3 * Megabyte), out var why);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.False);
            Assert.That(why, Is.EqualTo(new FileNotKept(FileNotKeptReason.ChatFull, 21 * Megabyte, 20 * Megabyte)));
            Assert.That(Session(app, id).Files.Find("three"), Is.Null);
            Assert.That(Session(app, id).Files.Find("one"), Is.Not.Null);
            Assert.That(Session(app, id).Files.Find("two"), Is.Not.Null);
        });
    }

    /// <summary>A text attachment is kept as it always was, as text, and is no file.</summary>
    [Test]
    public async Task ATextAttachment_IsKeptAsItAlwaysWas()
    {
        var (app, client, id) = await OpenAsync();
        await using var _ = app;

        using var answer = await SendAsync(client, id, new AttachmentRequest("list.txt", "eggs"));

        Assert.Multiple(() =>
        {
            Assert.That(Session(app, id).Attachments["list.txt"], Is.EqualTo("eggs"));
            Assert.That(Session(app, id).Files.Find("list.txt"), Is.Null);
        });
    }
}
