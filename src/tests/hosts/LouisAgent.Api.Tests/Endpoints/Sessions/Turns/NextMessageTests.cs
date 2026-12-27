using System.Net;
using System.Net.Http.Json;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Testing;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Endpoints.Sessions.Turns;

/// <summary>
/// A chat takes its next message whatever the one before had attached, and however it ended: attached texts that share
/// a name leave the last one kept, an attachment with no name is refused before a turn starts, and a turn that broke
/// before its first word is over.
/// </summary>
public class NextMessageTests
{
    /// <summary>
    /// Of two attached texts with one name, whatever the case of its letters, the chat and its store keep the last, and
    /// the next message is answered.
    /// </summary>
    [TestCase("notes.txt", "notes.txt")]
    [TestCase("notes.txt", "NOTES.TXT")]
    public async Task OfTwoTextsWithOneName_TheLastIsKept_AndTheNextMessageIsAnswered(string first, string second)
    {
        await using var chat = await OpenAsync();

        var sent = await chat.SendAsync(new AttachmentRequest(first, "old"), new AttachmentRequest(second, "new"));
        var next = await chat.SendAsync();

        Assert.That((sent.Status, next.Status), Is.EqualTo((HttpStatusCode.OK, HttpStatusCode.OK)));
        var saved = (await chat.Store.LoadAsync(chat.Id))!.Turns[0].Attachments;
        Assert.Multiple(() =>
        {
            Assert.That(chat.Held.Attachments.Values, Is.EqualTo(new[] { "new" }), "in the chat");
            Assert.That(saved.Values, Is.EqualTo(new[] { "new" }), "in the store");
        });
    }

    /// <summary>
    /// An attachment with no name, a text or a photo, is refused in plain words, with nothing beside it kept and no
    /// turn begun, and the next message is answered.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AnAttachmentWithNoName_IsRefused_AndTheNextMessageIsAnswered(bool isAPhoto)
    {
        await using var chat = await OpenAsync();
        var named = new AttachmentRequest("photo.png", null, [1], "image/png");
        var nameless = isAPhoto ? named with { Name = null! } : new AttachmentRequest(null!, "some notes");

        var sent = await chat.SendAsync(named, nameless);
        int turns = chat.Held.Turns;
        var next = await chat.SendAsync();

        Assert.Multiple(() =>
        {
            Assert.That(sent, Is.EqualTo(new Said(HttpStatusCode.BadRequest, "Every attachment needs a 'name'.")));
            Assert.That(turns, Is.Zero);
            Assert.That(chat.Held.Files.Find("photo.png"), Is.Null);
            Assert.That(next.Status, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    /// <summary>A turn that breaks after it began and before its answer streams is over, so the next one runs.</summary>
    [Test]
    public async Task ATurnThatBreaksBeforeItStreams_IsOver_AndTheNextMessageIsAnswered()
    {
        await using var chat = await OpenAsync(services => ServerErrors.BreakTurn(services, 1));

        var broken = await chat.SendAsync();
        var next = await chat.SendAsync();

        Assert.That((broken.Status, next.Status),
            Is.EqualTo((HttpStatusCode.InternalServerError, HttpStatusCode.OK)));
    }

    /// <summary>
    /// Whoever has a broken turn's error may send the next message at once: it is answered while the server isn't
    /// finished with the broken one yet.
    /// </summary>
    [Test]
    public async Task ATurnThatBreaksBeforeItStreams_IsOver_BeforeItsErrorGoesOut()
    {
        var finished = new TaskCompletionSource();
        await using var chat = await OpenAsync(services => ServerErrors.BreakTurn(services, 1), finished.Task);

        var broken = await chat.SendAsync();
        var next = await chat.SendAsync();
        finished.SetResult();

        Assert.That((broken.Status, next.Status),
            Is.EqualTo((HttpStatusCode.InternalServerError, HttpStatusCode.OK)));
    }

    /// <summary>A second message is refused while the first one's answer streams, and that answer goes on.</summary>
    [Test]
    public async Task ASecondMessage_WhileTheFirstStreams_IsRefused()
    {
        var budget = new WaitingBudget();
        await using var chat = await OpenAsync(services => services.AddSingleton<IBudgetCheck>(budget));

        var streaming = chat.SendAsync();
        // A first turn that breaks never asks, and the statuses below say so.
        await Task.WhenAny(budget.Asked, streaming);
        var second = await chat.SendAsync();
        budget.LetGo();
        var first = await streaming;

        Assert.That((first.Status, second.Status), Is.EqualTo((HttpStatusCode.OK, HttpStatusCode.Conflict)));
    }

    /// <summary>
    /// Budgets that keep the first turn at its first model request, its answer already streaming, until let go.
    /// </summary>
    private sealed class WaitingBudget : IBudgetCheck
    {
        /// <summary>Done once the first turn asked.</summary>
        private readonly TaskCompletionSource _asked = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Done once the first turn may go on.</summary>
        private readonly TaskCompletionSource _letGo = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>The first turn streams, and waits here.</summary>
        public Task Asked => _asked.Task;

        /// <summary>Lets the first turn go on.</summary>
        public void LetGo() => _letGo.SetResult();

        /// <summary>The request may go, the first one once let go.</summary>
        public async ValueTask<BudgetVerdict> BeforeAsync(UsageScope scope, CancellationToken cancellationToken)
        {
            // Only the first waits, so a second message wrongly let in is answered, and the test sees it.
            if (_asked.TrySetResult()) await _letGo.Task.WaitAsync(cancellationToken);
            return BudgetVerdict.Go;
        }
    }

    /// <summary>What the API said to a message: its status, and a refusal's words.</summary>
    private sealed record Said(HttpStatusCode Status, string? Words = null);

    /// <summary>One open chat on an API of its own, and the store it is kept in.</summary>
    private sealed class Chat(WebApplication app, string id, ISessionStore store) : IAsyncDisposable
    {
        /// <summary>The chat's id.</summary>
        public string Id { get; } = id;

        /// <summary>The store the chat is kept in.</summary>
        public ISessionStore Store { get; } = store;

        /// <summary>The chat as the API holds it.</summary>
        public AgentSession Held => app.Services.GetRequiredService<AgentSessions>().Get(Id)!;

        /// <summary>Sends a message with these attachments, and reads its answer to the end, or its refusal.</summary>
        public async Task<Said> SendAsync(params AttachmentRequest[] attachments)
        {
            var message = new SendMessageRequest("hi", [.. attachments]);
            using var answer = await app.GetTestClient().PostAsJsonAsync($"/v1/sessions/{Id}/messages", message);
            string body = await answer.Content.ReadAsStringAsync();
            if (answer.StatusCode is HttpStatusCode.OK or HttpStatusCode.InternalServerError)
                return new Said(answer.StatusCode);
            Assert.That(body, Is.Not.Empty);
            return new Said(answer.StatusCode, (await answer.Content.ReadFromJsonAsync<ApiError>())!.Error.Message);
        }

        /// <summary>Stops the API.</summary>
        public ValueTask DisposeAsync() => app.DisposeAsync();
    }

    /// <summary>
    /// An API with one open chat, with these services beside its own. With a task, the server isn't finished with a
    /// broken request before it is done, though the caller has the error.
    /// </summary>
    private static async Task<Chat> OpenAsync(Action<IServiceCollection>? services = null, Task? finished = null)
    {
        var store = new InMemorySessionStore();
        var model = new FakeChatClient(_ => Answer(), _ => Answer());
        var app = ApiTestHost.Build(model: model,
            beforeTheGate: server => ServerErrors.AnswerAThrow(server, finished), services: (builder, _) =>
            {
                builder.Services.AddSingleton<ISessionStore>(store);
                services?.Invoke(builder.Services);
            });
        await app.StartAsync();

        using var opened = await app.GetTestClient()
            .PostAsJsonAsync("/v1/sessions", new CreateSessionRequest(null, null, null));
        var chat = (await opened.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase))!;
        return new Chat(app, chat.SessionId, store);
    }

    /// <summary>The model's answer.</summary>
    private static ChatResponse Answer() => new(new ChatMessage(ChatRole.Assistant, "Got it."));
}
