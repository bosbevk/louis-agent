using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Api.Config;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Testing;
using LouisAgent.Choices;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Testing;
using LouisAgent.Testing.Audit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Endpoints.Sessions;

/// <summary>
/// The cause a host gives a message: the turn it opens carries it on its tags and its audit lines, a turn that goes on
/// after the person's answers carries the asking turn's, one the API restarted in between carries none, and a
/// message that is too long, holds a control character or comes from a visitor's chat is refused by the field's name.
/// </summary>
public class MessageCauseTests
{
    private const string Key = "test-key";

    /// <summary>The open identity a visitor talks to.</summary>
    private static readonly FakeIdentity Guide = new("guide", voice: TestAgent.OtherVoice);

    /// <summary>
    /// A message's cause is on the tags of the turn it opens; a message after it that gives none carries none.
    /// </summary>
    [Test]
    public async Task AMessagesCause_IsOnItsTurnsTags_AndTheNextMessageWithNoneHasNone()
    {
        var seen = new List<string?>();
        var model = new FakeChatClient(_ => Seen(seen), _ => Seen(seen));
        await using var app = ApiTestHost.Build(model: model);
        await app.StartAsync();
        var client = app.GetTestClient();
        string id = await OpenAsync(client);

        using var first = await SendAsync(client, id, new SendMessageRequest("hi", null, Cause: "nightly-check"));
        await first.Content.ReadAsStringAsync();
        using var second = await SendAsync(client, id, new SendMessageRequest("and?", null));
        await second.Content.ReadAsStringAsync();

        Assert.That(seen, Is.EqualTo(new string?[] { "nightly-check", null }));
    }

    /// <summary>
    /// The turn that goes on after the person's answers carries the cause of the turn that asked, on its tags and on
    /// the audit line of the call the person approved.
    /// </summary>
    [Test]
    public async Task AGoOnTurn_CarriesTheCauseOfTheTurnThatAsked()
    {
        string workspace = Directory.CreateTempSubdirectory("cause-").FullName;
        var seen = new List<string?>();
        var model = new FakeChatClient(_ => Asks(), _ => Seen(seen));
        await using var app = ApiTestHost.Build(model: model, workspaceRoot: workspace);
        await app.StartAsync();
        var client = app.GetTestClient();
        string id = await OpenAsync(client);
        using var asked = await SendAsync(client, id, new SendMessageRequest("write", null, Cause: "nightly-check"));
        string request = (await EventsOf(asked)).OfType<ApprovalRequested>().Single().RequestId!;

        await AnswerAndGoOnAsync(client, id, request);

        Assert.Multiple(() =>
        {
            Assert.That(seen, Is.EqualTo(new string?[] { "nightly-check" }));
            Assert.That(WriteLinesOf(id).Select(line => line.Attribution.Cause),
                Is.Not.Empty.And.All.EqualTo("nightly-check"));
        });
        Directory.Delete(workspace, recursive: true);
    }

    /// <summary>
    /// A turn that goes on after the API restarted carries no cause: it is never the session id, and never another.
    /// </summary>
    [Test]
    public async Task AGoOnTurnAfterARestart_CarriesNoCause_AndNeverTheSessionId()
    {
        string workspace = Directory.CreateTempSubdirectory("cause-").FullName;
        var store = new InMemorySessionStore();
        var before = await RunAsync(store, workspace, new FakeChatClient(_ => Asks()));
        string id = await OpenAsync(before.Client);
        using var asked = await SendAsync(before.Client, id,
            new SendMessageRequest("write", null, Cause: "nightly-check"));
        string request = (await EventsOf(asked)).OfType<ApprovalRequested>().Single().RequestId!;
        await before.App.DisposeAsync();

        var seen = new List<string?>();
        var after = await RunAsync(store, workspace, new FakeChatClient(_ => Seen(seen)));
        await using var restarted = after.App;
        await AnswerAndGoOnAsync(after.Client, id, request);

        Assert.Multiple(() =>
        {
            Assert.That(seen, Is.EqualTo(new string?[] { null }));
            Assert.That(WriteLinesOf(id), Is.Not.Empty);
            Assert.That(WriteLinesOf(id).Select(line => line.Attribution.Cause), Is.All.Null);
        });
        Directory.Delete(workspace, recursive: true);
    }

    /// <summary>A cause of the tag length goes through; one longer, or with a control character, is a 400 naming it.</summary>
    [TestCase(200, '\0', HttpStatusCode.OK)]
    [TestCase(201, '\0', HttpStatusCode.BadRequest)]
    [TestCase(10, '\n', HttpStatusCode.BadRequest)]
    public async Task ACauseBeyondTheTagRule_IsARefusalNamingTheField(int length, char extra, HttpStatusCode status)
    {
        await using var app = ApiTestHost.Build(model: new FakeChatClient(_ => Seen([])));
        await app.StartAsync();
        var client = app.GetTestClient();
        string id = await OpenAsync(client);
        string cause = extra == '\0' ? new string('x', length) : $"{new string('x', length - 1)}{extra}";

        using var sent = await SendAsync(client, id, new SendMessageRequest("hi", null, Cause: cause));
        string body = await sent.Content.ReadAsStringAsync();

        Assert.That(sent.StatusCode, Is.EqualTo(status));
        if (status == HttpStatusCode.BadRequest) Assert.That(body, Does.Contain("'cause'"));
    }

    /// <summary>A message in a visitor's chat that carries a cause is refused, naming the field.</summary>
    [Test]
    public async Task AVisitorsMessageWithACause_IsARefusalNamingTheField()
    {
        await using var app = ApiTestHost.Build(Key, model: new FakeChatClient(_ => Seen([])),
            moreIdentities: [Guide], openDoor: new OpenDoorOptions
            {
                Identities = ["guide"],
                SessionsPerDay = 2
            });
        await app.StartAsync();
        var client = app.GetTestClient();
        string id = await OpenAsync(client, new CreateSessionRequest(null, null, null, Identity: "guide"));

        using var sent = await SendAsync(client, id, new SendMessageRequest("hi", null, Cause: "nightly-check"));
        string body = await sent.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That(sent.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body, Does.Contain("'cause'"));
        });
    }

    /// <summary>One run of the API over this store, in this workspace: two runs over one store are a restart.</summary>
    private static async Task<(WebApplication App, HttpClient Client)> RunAsync(ISessionStore store,
        string workspace, IChatClient model)
    {
        var app = ApiTestHost.Build(model: model, workspaceRoot: workspace,
            services: (builder, _) => builder.Services.AddSingleton(store));
        await app.StartAsync();
        return (app, app.GetTestClient());
    }

    /// <summary>Opens a chat with the file tools, or the opening given, and gives back its id.</summary>
    private static async Task<string> OpenAsync(HttpClient client, CreateSessionRequest? opening = null)
    {
        opening ??= new CreateSessionRequest(null, null, null, [TestToolset.Files.Wire()]);
        using var opened = await client.PostAsJsonAsync("/v1/sessions", opening, SessionJson.SnakeCase);
        using var body = JsonDocument.Parse(await opened.Content.ReadAsStringAsync());
        // A visitor's chat answers only to its secret, which the browser sends from now on.
        if (body.RootElement.GetProperty("secret").GetString() is { } secret)
            client.DefaultRequestHeaders.Add(ApiHeaders.ChatSecret, secret);
        return body.RootElement.GetProperty("session_id").GetString()!;
    }

    /// <summary>Sends a message to the chat.</summary>
    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string id, SendMessageRequest message) =>
        client.PostAsJsonAsync($"/v1/sessions/{id}/messages", message);

    /// <summary>The person approves the request and the turn goes on, read to its end.</summary>
    private static async Task AnswerAndGoOnAsync(HttpClient client, string id, string request)
    {
        var yes = new ApprovalAnswerRequest(ApprovalChoice.Approved.Wire());
        using var answered = await client.PostAsJsonAsync($"/v1/sessions/{id}/approvals/{request}/answer", yes);
        using var goingOn = await client.PostAsync($"/v1/sessions/{id}/approvals/continue", null);
        await goingOn.Content.ReadAsStringAsync();
    }

    /// <summary>The audit lines of the file the chat wrote.</summary>
    private static List<AuditEvent.ToolCall> WriteLinesOf(string id) =>
        [.. InMemoryAuditSink.Shared.Records.Where(line => line.Session == id && line.Tool == "WriteWorkspaceFile")];

    /// <summary>The model's answer, keeping the cause the turn it runs in carries.</summary>
    private static ChatResponse Seen(List<string?> seen)
    {
        seen.Add(UsageScope.Current?.Tags.Cause);
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, "done"));
    }

    /// <summary>The model asks to write a file, which the policy asks the person about.</summary>
    private static ChatResponse Asks() => new(new ChatMessage(ChatRole.Assistant,
    [
        new FunctionCallContent("c1", "WriteWorkspaceFile",
            new Dictionary<string, object?>
            {
                ["relativePath"] = "caused.txt",
                ["content"] = "written"
            })
    ]));

    /// <summary>The events a streamed answer carried, read as a chat reads them.</summary>
    private static async Task<List<SessionEvent>> EventsOf(HttpResponseMessage response)
    {
        var events = new List<SessionEvent>();
        await using var stream = await response.Content.ReadAsStreamAsync();
        await foreach (var streamEvent in SessionStreamReader.ReadAsync(stream, CancellationToken.None))
            events.Add(streamEvent);
        return events;
    }
}
