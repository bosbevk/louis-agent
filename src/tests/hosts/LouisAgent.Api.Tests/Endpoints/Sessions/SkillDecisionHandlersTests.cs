using LouisAgent.Api.Contracts;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Api.Config;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Testing;
using LouisAgent.Choices;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using LouisAgent.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Endpoints.Sessions;

/// <summary>
/// The route for the person's decision about a skill the agent made: approved, this chat only or rejected, the same
/// operation as the typed /approve and /reject, with the same refusals; a visitor may decide nothing, about a skill or
/// a tool call.
/// </summary>
public class SkillDecisionHandlersTests
{
    /// <summary>The API's key, so a session opened without it is a visitor's.</summary>
    private const string Key = "test-key";

    /// <summary>The open identity a visitor talks to.</summary>
    private static readonly FakeIdentity Guide = new("guide", voice: TestAgent.OtherVoice);

    /// <summary>A draft with a name of its own in the engine's skills folder, waiting in the session's chat.</summary>
    private static string DraftIn(AgentSession session)
    {
        string name = $"count-{Guid.NewGuid():N}"[..20];
        string folder = Path.Combine(session.Engine.SkillsDirectory!, "drafts", name);
        Directory.CreateDirectory(folder);
        string skillFile = $"""
                            ---
                            name: {name}
                            description: Counts lines.
                            metadata:
                              script: scripts/run.py
                            ---
                            Give it a text.

                            """;
        File.WriteAllText(Path.Combine(folder, "SKILL.md"), skillFile);
        session.Conversation.AwaitDecision(name);
        return name;
    }

    /// <summary>The API, started, with a session opened by the key holder.</summary>
    private static async Task<(WebApplication App, HttpClient Client, AgentSession Session)> OpenAsync()
    {
        var app = ApiTestHost.Build();
        await app.StartAsync();
        var client = app.GetTestClient();
        return (app, client, await SessionAsync(app, client, new CreateSessionRequest(null, null, null)));
    }

    /// <summary>A session opened with this body, as the API holds it.</summary>
    private static async Task<AgentSession> SessionAsync(WebApplication app, HttpClient client,
        CreateSessionRequest opening)
    {
        using var opened = await client.PostAsJsonAsync("/v1/sessions", opening, SessionJson.SnakeCase);
        using var body = JsonDocument.Parse(await opened.Content.ReadAsStringAsync());
        string id = body.RootElement.GetProperty("session_id").GetString()!;
        // A visitor's chat answers only to its secret, so the client sends it from now on, as the browser does.
        if (body.RootElement.GetProperty("secret").GetString() is { } secret)
            client.DefaultRequestHeaders.Add(ApiHeaders.ChatSecret, secret);
        return app.Services.GetRequiredService<AgentSessions>().Get(id)!;
    }

    /// <summary>The person decides about this skill in this session, on the version waiting now.</summary>
    private static async Task<HttpResponseMessage> DecideAsync(HttpClient client, AgentSession session, string name,
        SkillDecision? decision) =>
        await DecideAsync(client, session, name, decision, await session.Engine.DraftHashAsync(name));

    /// <summary>The person decides about this skill in this session, on the version this hash names.</summary>
    private static Task<HttpResponseMessage> DecideAsync(HttpClient client, AgentSession session, string name,
        SkillDecision? decision, string? hash)
    {
        var decided = new SkillDecisionRequest(decision?.Wire()) { Hash = hash };
        return client.PostAsJsonAsync($"/v1/sessions/{session.Id}/skills/{name}/decide", decided,
            SessionJson.SnakeCase);
    }

    /// <summary>
    /// An approval or a keep on a version that isn't the one waiting is a conflict, and the draft still waits; with no
    /// hash, or one too short to name a version, it is a 400, since the decision would bind to nothing the person read;
    /// a rejection needs none.
    /// </summary>
    [Test]
    public async Task ADecisionOnAnotherVersion_IsAConflict_AndOneWithNoHash_ABadRequest()
    {
        var (app, client, session) = await OpenAsync();
        await using var _ = app;
        string name = DraftIn(session);
        string shown = (await session.Engine.DraftHashAsync(name))!;
        File.AppendAllText(Path.Combine(session.Engine.SkillsDirectory!, "drafts", name, "SKILL.md"), "More.");

        using var changed = await DecideAsync(client, session, name, SkillDecision.Approved, shown);
        using var noHashApproved = await DecideAsync(client, session, name, SkillDecision.Approved, hash: null);
        using var noHashKept = await DecideAsync(client, session, name, SkillDecision.ThisChatOnly, hash: null);
        using var tooShort = await DecideAsync(client, session, name, SkillDecision.Approved, shown[..7]);
        using var rejected = await DecideAsync(client, session, name, SkillDecision.Rejected, hash: null);

        Assert.Multiple(() =>
        {
            Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(noHashApproved.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(noHashKept.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(tooShort.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(rejected.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    /// <summary>Only this chat keeps the draft for the chat, and says it was decided.</summary>
    [Test]
    public async Task OnlyThisChat_KeepsItForTheChat()
    {
        var (app, client, session) = await OpenAsync();
        await using var _ = app;
        string name = DraftIn(session);

        using var decided = await DecideAsync(client, session, name, SkillDecision.ThisChatOnly);
        var receipt = await decided.Content.ReadFromJsonAsync<SkillDecisionReceipt>(SessionJson.SnakeCase);

        Assert.Multiple(() =>
        {
            Assert.That(decided.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(receipt?.Status, Is.EqualTo(SkillDecisionStatus.Decided));
            Assert.That(session.Conversation.Drafts.Keys, Does.Contain(name));
        });
    }

    /// <summary>A decision repeated after the draft was approved finds no draft.</summary>
    [Test]
    public async Task ARepeatedDecision_FindsNoDraft()
    {
        var (app, client, session) = await OpenAsync();
        await using var _ = app;
        string name = DraftIn(session);

        using var first = await DecideAsync(client, session, name, SkillDecision.Approved);
        using var again = await DecideAsync(client, session, name, SkillDecision.Rejected);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    /// <summary>
    /// Only this chat, from a chat that didn't make the skill, is a conflict; a body with no decision, a 400.
    /// </summary>
    [Test]
    public async Task AnotherChatsDraft_OrNoDecision_AreRefused()
    {
        var (app, client, session) = await OpenAsync();
        await using var _ = app;
        string name = DraftIn(session);
        var other = await SessionAsync(app, client, new CreateSessionRequest(null, null, null));

        using var elsewhere = await DecideAsync(client, other, name, SkillDecision.ThisChatOnly);
        using var none = await DecideAsync(client, session, name, decision: null);

        Assert.Multiple(() =>
        {
            Assert.That(elsewhere.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(none.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        });
    }

    /// <summary>
    /// A visitor's chat may decide nothing: not about a skill, and not about a tool call, answered or gone on with.
    /// </summary>
    [Test]
    public async Task AVisitor_MayDecideNothing()
    {
        await using var app = ApiTestHost.Build(Key, moreIdentities: [Guide],
            openDoor: new OpenDoorOptions
            {
                Identities = ["guide"],
                SessionsPerDay = 2
            });
        await app.StartAsync();
        var client = app.GetTestClient();
        var visitor = await SessionAsync(app, client, new CreateSessionRequest(null, null, null, Identity: "guide"));
        string name = DraftIn(visitor);

        using var skill = await DecideAsync(client, visitor, name, SkillDecision.Approved);
        using var answer = await client.PostAsJsonAsync($"/v1/sessions/{visitor.Id}/approvals/r1/answer",
            new SessionStream.Wire.Requests.Approvals.ApprovalAnswerRequest(
                SessionStream.Wire.Requests.Approvals.ApprovalChoice.Approved.Wire()));
        using var goOn = await client.PostAsync($"/v1/sessions/{visitor.Id}/approvals/continue", null);

        Assert.Multiple(() =>
        {
            Assert.That(visitor.FromAVisitor, Is.True);
            Assert.That(skill.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(goOn.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        });
    }
}
