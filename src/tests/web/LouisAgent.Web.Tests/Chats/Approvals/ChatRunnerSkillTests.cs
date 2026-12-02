using System.Net;
using System.Text;
using System.Text.Json;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using LouisAgent.Testing;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Approvals;
using LouisAgent.Web.Chats.Approvals.Skills;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using Microsoft.Extensions.Time.Testing;
using ChatModel = LouisAgent.Web.Chats.Chat;

namespace LouisAgent.Web.Tests.Chats.Approvals;

/// <summary>
/// The chat's side of a skill the agent made: it shows on its turn, waiting for the person's decision, a button sends
/// that decision by its name and plays no turn, and a decision the API refuses says why and leaves the skill waiting.
/// </summary>
public class ChatRunnerSkillTests
{
    /// <summary>The session every request goes to.</summary>
    private const string Session = "sess_skills";

    /// <summary>The hash of the version of the skill the stream announced.</summary>
    private const string Hash = "4c0e81fb65e0f2de515aa9706ed7df77dca91568c32bf5afab5a39bb2bc1eb35";

    /// <summary>A runner on a chat whose turn made a skill, over an API that takes a decision or refuses it.</summary>
    private sealed class Harness
    {
        /// <summary>The calls the API got.</summary>
        public readonly StubHandler Handler;

        /// <summary>The runner under test.</summary>
        public readonly ChatRunner Runner;

        /// <summary>The chat the runner holds.</summary>
        public readonly ChatModel Chat = new() { SessionId = Session };

        /// <summary>The turn that made the skill.</summary>
        public readonly Turn Made = new() { UserText = "make a skill" };

        /// <summary>A runner whose API takes decisions, or refuses them with this status.</summary>
        public Harness(HttpStatusCode? refusal = null)
        {
            Handler = new StubHandler(_ => refusal is { } refused
                ? Json(refused, """{"type":"error","error":{"type":"not_found","message":"No draft by that name."}}""")
                : Json(HttpStatusCode.OK, """{"status":"decided","reply":"Kept line-count for this chat."}"""));
            var settings = new ChatSettings();
            var api = new AgentApi(new HttpClient(Handler) { BaseAddress = new Uri("http://localhost/") }, settings);
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
            Runner = new ChatRunner(api, new ChatStore(new RecordingJSRuntime(), settings), new ChatText(),
                () => Task.FromResult(Session), clock)
            { Chat = Chat };
            TurnStream.Apply(Made, Drafted("line-count"));
            Chat.Turns.Add(Made);
        }
    }

    /// <summary>A skill the turn made shows on it, waiting, with what it does.</summary>
    [Test]
    public void ADraftedSkillInTheStream_ShowsOnTheTurn_Waiting()
    {
        var turn = new Turn();

        TurnStream.Apply(turn, Drafted("word-count"));

        var waiting = turn.DraftedSkills.Single();
        Assert.Multiple(() =>
        {
            Assert.That(waiting.Name, Is.EqualTo("word-count"));
            Assert.That(waiting.Description, Is.EqualTo("Counts lines."));
            Assert.That(waiting.Hash, Is.EqualTo(Hash));
            Assert.That(waiting.Decision, Is.Null);
        });
    }

    /// <summary>
    /// A decision is sent by its name with the hash of the version the stream announced, shown on the skill, and plays
    /// no turn.
    /// </summary>
    [TestCase(SkillDecision.Approved, "approved")]
    [TestCase(SkillDecision.ThisChatOnly, "this_chat_only")]
    [TestCase(SkillDecision.Rejected, "rejected")]
    public async Task ADecision_IsSentByItsName_AndPlaysNoTurn(SkillDecision decision, string named)
    {
        var h = new Harness();

        await h.Runner.DecideSkillAsync(new SkillAnswer(h.Made.DraftedSkills[0], decision));

        Assert.Multiple(() =>
        {
            Assert.That(h.Handler.Requests.Single().Url,
                Does.EndWith($"/v1/sessions/{Session}/skills/line-count/decide"));
            Assert.That(h.Handler.Requests.Single().Body, Does.Contain($"\"decision\":\"{named}\""));
            Assert.That(h.Handler.Requests.Single().Body, Does.Contain($"\"hash\":\"{Hash}\""));
            Assert.That(h.Made.DraftedSkills[0].Decision, Is.EqualTo(decision));
            Assert.That(h.Chat.Turns, Has.Count.EqualTo(1));
        });
    }

    /// <summary>A decision the API refuses says why, and the skill still waits.</summary>
    [Test]
    public async Task ARefusedDecision_SaysWhy_AndTheSkillStillWaits()
    {
        var h = new Harness(HttpStatusCode.NotFound);

        await h.Runner.DecideSkillAsync(new SkillAnswer(h.Made.DraftedSkills[0], SkillDecision.Approved));

        Assert.Multiple(() =>
        {
            Assert.That(h.Runner.Notice, Is.Not.Null.And.Not.Empty);
            Assert.That(h.Made.DraftedSkills[0].Decision, Is.Null);
        });
    }

    /// <summary>A skill the agent made, as the API streams it.</summary>
    private static SessionEvent Drafted(string name)
    {
        var data = new Dictionary<string, string>
        {
            ["type"] = "skill_drafted",
            ["name"] = name,
            ["description"] = "Counts lines.",
            ["hash"] = Hash
        };
        return SessionEvent.From("skill_drafted", JsonSerializer.SerializeToElement(data));
    }

    /// <summary>A JSON answer with this status.</summary>
    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
