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
        return app.Services.GetRequiredService<AgentSessions>().Get(id)!;
    }

    /// <summary>The person decides about this skill in this session.</summary>
    private static Task<HttpResponseMessage> DecideAsync(HttpClient client, AgentSession session, string name,
        SkillDecision? decision) =>
        client.PostAsJsonAsync($"/v1/sessions/{session.Id}/skills/{name}/decide",
            new SkillDecisionRequest(decision?.Wire()), SessionJson.SnakeCase);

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
