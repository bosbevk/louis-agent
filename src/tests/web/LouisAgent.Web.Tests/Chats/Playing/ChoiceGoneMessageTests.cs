using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Tests.Access;
using LouisAgent.Web.Text;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Tests.Chats.Playing;

/// <summary>
/// Somebody writes in a chat of a home or company that is no longer theirs: their words are sent once and refused, and
/// neither go again, nor wait in the box, nor stay in the browser, nor come back with the next page.
/// </summary>
public class ChoiceGoneMessageTests
{
    private const string Words = "The key is under the blue pot";

    private const string Queued = "And the gate code";

    /// <summary>A chat with one answered message, as the browser kept it.</summary>
    private const string OpenChat =
        """
        [{"sessionId":"sess_old","title":"Rooms","updatedAt":"2026-12-02T09:00:00+00:00",
          "turns":[{"userText":"Hello","stopReason":"end_turn"},{"userText":"And then?","stopReason":"end_turn"}]}]
        """;

    /// <summary>The chats this browser keeps, over the loads of a page.</summary>
    private sealed class KeptChats(string chats) : IJSRuntime
    {
        public string Chats { get; private set; } = chats;

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            bool isChats = args is ["louis-agent.chats", ..];
            if (isChats && args is [_, string written]) Chats = written;
            object? read = isChats && args!.Length == 1 ? Chats : null;
            return ValueTask.FromResult((TValue)read!);
        }

        /// <summary>The store never sets a limit on a call of its own.</summary>
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args) => throw new NotSupportedException();
    }

    /// <summary>
    /// One load of a page: its runner over an API that finds nothing, with the person's next words written while the
    /// first are on their way.
    /// </summary>
    private sealed class Page : IDisposable
    {
        public readonly StubHandler Handler;
        public readonly ChatRunner Runner;

        public Page(KeptChats browser)
        {
            Handler = new StubHandler(_ =>
            {
                Runner!.Draft = Queued;
                return new HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
            });
            var settings = new ChatSettings();
            var api = new AgentApi(new HttpClient(Handler) { BaseAddress = new Uri("http://localhost/") }, settings,
                new ScriptedAccess(isGone: true));
            Runner = new ChatRunner(api, new ChatStore(browser, settings), new ChatText(),
                () => api.CreateSessionAsync([]));
        }

        public async Task WriteAsync()
        {
            await Runner.ResumeAsync();
            Runner.Draft = Words;
            await Runner.SendAsync();
        }

        public void Dispose() => Handler.Dispose();
    }

    [TestCase(OpenChat, "in the open chat")]
    [TestCase("[]", "as the first message of a new one")]
    public async Task TheWords_AreSentOnce_AndStayNowhere(string kept, string where)
    {
        var browser = new KeptChats(kept);
        using var page = new Page(browser);

        await page.WriteAsync();
        await page.Runner.SendAsync();
        await page.Runner.StartTurnAsync(Queued, []);

        Assert.Multiple(() =>
        {
            Assert.That(page.Handler.Requests, Has.Count.EqualTo(1), where);
            Assert.That(page.Runner.CanSend, Is.False);
            Assert.That(page.Runner.Draft, Does.Not.Contain(Words));
            Assert.That(browser.Chats, Does.Not.Contain(Words));
        });
    }

    /// <summary>The guide asks a question again when its talk is gone, never one that was for another home.</summary>
    [Test]
    public async Task TheGuide_AsksNothingAgain()
    {
        using var page = new Page(new KeptChats(OpenChat));
        var guide = new KeptGuide { Runner = page.Runner };

        await page.WriteAsync();

        Assert.That(guide.QuestionToAskAgain(), Is.Null);
    }

    /// <summary>The chat they wrote in isn't taken up by the next page, where the next words would go to it.</summary>
    [Test]
    public async Task TheNextPage_DoesNotOpenTheOldChat()
    {
        var browser = new KeptChats(OpenChat);
        using var page = new Page(browser);
        await page.WriteAsync();

        using var next = new Page(browser);
        await next.Runner.ResumeAsync();

        Assert.That(next.Runner.Chat, Is.Null);
    }
}
