using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Playing;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using ChatModel = LouisAgent.Web.Chats.Chat;

namespace LouisAgent.Web.Tests.Chats.Playing;

/// <summary>
/// A message the API refuses is given back whole: its words and its files, before what the visitor wrote since, and the
/// page told to draw them.
/// </summary>
public class RefusedMessageTests
{
    /// <summary>A runner in a chat of one answer, whose next message is refused as given.</summary>
    private static ChatRunner Runner(Func<HttpResponseMessage> refusal)
    {
        var settings = new ChatSettings();
        var handler = new StubHandler(_ => refusal());
        var api = new AgentApi(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") }, settings);
        var chat = new ChatModel
        {
            SessionId = "sess_play",
            Turns = [new Turn { UserText = "Hello", StopReason = "end_turn" }]
        };
        return new ChatRunner(api, new ChatStore(new RecordingJSRuntime(), settings), new ChatText(),
            () => api.CreateSessionAsync([]))
        {
            Chat = chat
        };
    }

    /// <summary>
    /// The day's cap refuses the opening of a chat, not a message in one: no chat stands there refused, which a new one
    /// would not solve, the notice says why, and the words are back before what was written since.
    /// </summary>
    [Test]
    public async Task TheDaysCap_LeavesNoRefusedChat()
    {
        ChatRunner? runner = null;
        runner = Runner(() =>
        {
            runner!.Draft = "and breakfast?";
            return VisitorRefusals.DaysCap();
        });
        runner.Chat = null;
        runner.Draft = "A room for Friday";

        await runner.SendAsync();

        Assert.Multiple(() =>
        {
            Assert.That(runner.Chat?.Refused?.Refusal, Is.Null);
            Assert.That(runner.Chat, Is.Null);
            Assert.That(runner.Notice, Is.EqualTo(VisitorRefusals.DaysCapWords));
            Assert.That(runner.Draft, Is.EqualTo("A room for Friday\nand breakfast?"));
        });
    }

    /// <summary>
    /// A 429 from something in front of the API is a failure like any other: the turn says so, and stays.
    /// </summary>
    [Test]
    public async Task AProxys429_IsAnErrorAndNoRefusal()
    {
        var runner = Runner(VisitorRefusals.FromAProxy);
        runner.Draft = "A room for Friday";

        await runner.SendAsync();

        var last = runner.Chat!.Turns[^1];
        Assert.Multiple(() =>
        {
            Assert.That((last.UserText, last.Refusal), Is.EqualTo(("A room for Friday", (MessageRefusal?)null)));
            Assert.That(last.Error, Is.Not.Null.And.Not.Empty);
            Assert.That(runner.Chat.Refused, Is.Null);
            Assert.That(runner.Draft, Is.Empty);
        });
    }

    /// <summary>A file attached while the message was on its way stays, after the ones given back.</summary>
    [Test]
    public async Task AFileAttachedSince_ComesAfterTheOnesGivenBack()
    {
        var first = new Attachment("first.md", "# First");
        var since = new Attachment("since.md", "# Since");
        ChatRunner? runner = null;
        runner = Runner(() =>
        {
            runner!.Attachments.Add(since);
            return VisitorRefusals.TooLong();
        });
        runner.Attachments.Add(first);

        await runner.SendAsync();

        Assert.That(runner.Attachments, Is.EqualTo(new[] { first, since }));
    }

    /// <summary>
    /// The turn an approval's answer starts takes a refused message's place too, so the refusal is not left standing
    /// inside the talk.
    /// </summary>
    [Test]
    public void AnyNewTurn_TakesTheRefusedOnesPlace()
    {
        var refused = new Turn
        {
            UserText = "Too long",
            Refusal = MessageRefusal.TooLong
        };
        var chat = new ChatModel
        {
            SessionId = "sess_play",
            Turns = [new Turn { UserText = "Hello" }, refused]
        };
        var now = new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

        chat.Add(new Turn { UserText = "Short" }, now);

        Assert.Multiple(() =>
        {
            Assert.That(chat.Turns.Select(turn => turn.UserText), Is.EqualTo(new[] { "Hello", "Short" }));
            Assert.That(chat.UpdatedAt, Is.EqualTo(now));
        });
    }

    /// <summary>A refused message's files go back with its words, and the page draws them.</summary>
    [Test]
    public async Task ItsFiles_GoBackWithItsWords()
    {
        var runner = Runner(VisitorRefusals.TooLong);
        runner.Draft = "Read this";
        runner.Attachments.Add(new Attachment("notes.md", "# Notes"));
        string drawn = "";
        runner.Changed += () => drawn = runner.Draft;

        await runner.SendAsync();

        Assert.Multiple(() =>
        {
            Assert.That(runner.Attachments, Is.EqualTo(new[] { new Attachment("notes.md", "# Notes") }));
            Assert.That(drawn, Is.EqualTo("Read this"));
        });
    }

    /// <summary>What the visitor wrote while the message was on its way stays, after the words given back.</summary>
    [Test]
    public async Task WhatWasWrittenSince_IsKept()
    {
        ChatRunner? runner = null;
        runner = Runner(() =>
        {
            runner!.Draft = "and breakfast?";
            return VisitorRefusals.ChatIsFull();
        });
        runner.Draft = "A room for Friday";

        await runner.SendAsync();

        Assert.That(runner.Draft, Is.EqualTo("A room for Friday\nand breakfast?"));
    }

    /// <summary>
    /// Asked again in a chat that is still full, one refused message stands in it, never a row of them.
    /// </summary>
    [Test]
    public async Task RefusedAgain_OnlyTheLastStandsInTheChat()
    {
        var runner = Runner(VisitorRefusals.ChatIsFull);
        runner.Draft = "First try";
        await runner.SendAsync();
        runner.Draft = "Second try";

        await runner.SendAsync();

        Assert.That(runner.Chat!.Turns.Select(turn => turn.UserText), Is.EqualTo(new[] { "Hello", "Second try" }));
    }
}
