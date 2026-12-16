using System.Text.Json;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Testing.Sessions;

/// <summary>
/// What every session store keeps: an opening loads back as it was saved, its system prompt too, turns append
/// and load in order with the mark of their tools, an unknown chat loads as none, and a delete forgets a chat and its
/// turns. One contract, run on each store by its own
/// fixture: the in-memory one in the unit tests, MongoDB in the integration tests.
/// </summary>
/// <remarks>
/// A static class of checks, not an abstract fixture: the store's types are internal to the API, and a fixture NUnit
/// runs must be public, so each store's public fixture calls these with its own store.
/// </remarks>
internal static class SessionStoreContract
{
    /// <summary>
    /// When the chats in the checks open: a fixed time, so a read-back can be compared to the second.
    /// </summary>
    private static readonly DateTimeOffset Opened = new(2026, 11, 25, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The system prompt the chats in the checks opened with.</summary>
    private const string Prompt = "You plan dinners.";

    /// <summary>The mark of the tools the turns in the checks were sent with.</summary>
    private static readonly ToolsFingerprint Tools = new("3f9c0a1b");

    /// <summary>
    /// A chat that asked for a toolset, an identity, a depth, a place and a pair, as a real opening does, with its
    /// prompt.
    /// </summary>
    private static StoredSession Opening(string id) =>
        new(id, new SessionRequest(["files"], VisitorsTags, Depth: 1, Identity: "testagent",
            Place: new UserPlace("Cape Town", "Africa/Johannesburg"), Pair: new ModelPair("sonnet", ThinkingEffort.Low),
            Owner: Owner), Opened, Prompt, "testagent", VisitorKey);

    /// <summary>Who the chats in the checks answer to: a visitor's chat, by its secret's hash.</summary>
    private static readonly ChatOwner Owner = new(SecretHash: new string('h', 64));

    /// <summary>The visitor's stable key the door made from their address, never the address.</summary>
    private static readonly string VisitorKey = new('k', 64);

    /// <summary>A visitor's chat's tags: the door's service, and their day's tag.</summary>
    private static readonly UsageTags VisitorsTags = new(null, null, "open-door", Visitor: new string('c', 64));

    /// <summary>
    /// A turn that added a question and its answer, sent one text attachment, and was sent with the checks' tools.
    /// </summary>
    private static StoredTurn Turn(int number, string question) =>
        new(number, Opened.AddMinutes(number),
            [new ChatMessage(ChatRole.User, question), new ChatMessage(ChatRole.Assistant, $"answer {number}")],
            new Dictionary<string, string> { [$"note{number}.txt"] = $"note {number}" }, Tools);

    /// <summary>A saved opening loads back as it was saved, with no turns yet.</summary>
    public static async Task AnOpening_LoadsBackAsItWasSaved(ISessionStore store)
    {
        await store.SaveOpeningAsync(Opening("sess_a"));

        var saved = await store.LoadAsync("sess_a");

        Assert.That(saved, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(saved!.Session.Id, Is.EqualTo("sess_a"));
            Assert.That(saved.Session.Opening.Toolsets, Is.EqualTo(new[] { "files" }));
            Assert.That(saved.Session.Opening.Identity, Is.EqualTo("testagent"));
            Assert.That(saved.Session.Opening.Tags, Is.EqualTo(VisitorsTags), "a visitor's tag survives a restart");
            Assert.That(saved.Session.Opening.Owner, Is.EqualTo(Owner), "who the chat answers to survives a restart");
            Assert.That((saved.Session.AdmittedAs, saved.Session.VisitorKey), Is.EqualTo(("testagent", VisitorKey)),
                "who the door let in survives a restart, so a resumed chat is that visitor's");
            Assert.That(saved.Session.Opening.Depth, Is.EqualTo(1));
            Assert.That(saved.Session.Opening.Place, Is.EqualTo(new UserPlace("Cape Town", "Africa/Johannesburg")));
            Assert.That(saved.Session.OpenedAt, Is.EqualTo(Opened));
            Assert.That(saved.Session.SystemPrompt, Is.EqualTo(Prompt));
            Assert.That(saved.Turns, Is.Empty);
            Assert.That(saved.LastActivity, Is.EqualTo(Opened));
        });
    }

    /// <summary>
    /// Turns append and load in order, each with its messages and attachments; the last is the activity.
    /// </summary>
    public static async Task Turns_AppendAndLoadInOrder(ISessionStore store)
    {
        await store.SaveOpeningAsync(Opening("sess_b"));
        await store.AppendTurnAsync("sess_b", Turn(1, "first"));
        await store.AppendTurnAsync("sess_b", Turn(2, "second"));

        var saved = (await store.LoadAsync("sess_b"))!;

        Assert.Multiple(() =>
        {
            Assert.That(saved.Turns.Select(turn => turn.Number), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(saved.Turns[1].Messages.Select(message => message.Text),
                Is.EqualTo(new[] { "second", "answer 2" }));
            Assert.That(saved.Turns[1].Messages[1].Role, Is.EqualTo(ChatRole.Assistant));
            Assert.That(saved.Turns[0].Attachments["note1.txt"], Is.EqualTo("note 1"));
            Assert.That(saved.Turns[0].Tools, Is.EqualTo(Tools));
            Assert.That(saved.LastActivity, Is.EqualTo(Opened.AddMinutes(2)));
        });
    }

    /// <summary>
    /// A turn whose tools ran: a failed result, a result that is a plain string with line breaks, and a result that
    /// is JSON, as the engine puts each in the history.
    /// </summary>
    private static StoredTurn ToolsRanTurn() =>
        new(1, Opened.AddMinutes(1),
        [
            new ChatMessage(ChatRole.User, "run them"),
            new ChatMessage(ChatRole.Tool,
            [
                new FunctionResultContent("call_failed", "Error: it broke")
                {
                    Exception = new InvalidOperationException("it broke")
                },
                new FunctionResultContent("call_plain", "line one\nline two"),
                new FunctionResultContent("call_json", JsonDocument.Parse("""{"count":2}""").RootElement.Clone()),
            ]),
        ],
        new Dictionary<string, string>(), Tools);

    /// <summary>
    /// A result that failed comes back failed, a result that is a string comes back as a string, and a result that is
    /// JSON comes back as the JSON it was, so what the model was sent is what a resumed chat sends again.
    /// </summary>
    public static async Task ToolResults_ComeBackAsTheyWereSent(ISessionStore store)
    {
        await store.SaveOpeningAsync(Opening("sess_e"));
        await store.AppendTurnAsync("sess_e", ToolsRanTurn());

        var results = (await store.LoadAsync("sess_e"))!.Turns[0].Messages[1].Contents
            .OfType<FunctionResultContent>().ToDictionary(result => result.CallId);

        Assert.Multiple(() =>
        {
            Assert.That(results["call_failed"].Exception, Is.Not.Null, "a failed result stays failed");
            Assert.That(results["call_failed"].Result, Is.EqualTo("Error: it broke"));
            Assert.That(results["call_plain"].Exception, Is.Null, "a result that worked stays one");
            Assert.That(results["call_plain"].Result, Is.EqualTo("line one\nline two"), "a string stays a string");
            Assert.That(results["call_json"].Result, Is.TypeOf<JsonElement>());
            Assert.That(((JsonElement)results["call_json"].Result!).GetProperty("count").GetInt32(), Is.EqualTo(2));
        });
    }

    /// <summary>A chat the store never saw loads as none.</summary>
    public static async Task AnUnknownChat_LoadsAsNone(ISessionStore store) =>
        Assert.That(await store.LoadAsync("sess_unknown"), Is.Null);

    /// <summary>
    /// A turn is written once: a second turn under a number the chat already keeps is refused, and the first stays
    /// (MongoDB refuses it by its id, so every store does).
    /// </summary>
    public static async Task ATurnNumberAlreadyKept_IsRefused(ISessionStore store)
    {
        await store.SaveOpeningAsync(Opening("sess_d"));
        await store.AppendTurnAsync("sess_d", Turn(1, "first"));

        Assert.That(async () => await store.AppendTurnAsync("sess_d", Turn(1, "again")), Throws.Exception);
        var saved = (await store.LoadAsync("sess_d"))!;
        Assert.That(saved.Turns.Select(turn => turn.Messages[0].Text), Is.EqualTo(new[] { "first" }));
    }

    /// <summary>A delete forgets the chat and its turns, and deleting one the store never had is no error.</summary>
    public static async Task ADelete_ForgetsTheChatAndItsTurns(ISessionStore store)
    {
        await store.SaveOpeningAsync(Opening("sess_c"));
        await store.AppendTurnAsync("sess_c", Turn(1, "first"));

        await store.DeleteAsync("sess_c");

        Assert.Multiple(async () =>
        {
            Assert.That(await store.LoadAsync("sess_c"), Is.Null);
            Assert.That(async () => await store.DeleteAsync("sess_never"), Throws.Nothing);
        });
    }
}
