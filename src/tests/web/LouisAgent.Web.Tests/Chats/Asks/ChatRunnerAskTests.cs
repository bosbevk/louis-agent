using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Testing;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Testing;
using LouisAgent.Web.Text;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Web.Tests.Chats.Asks;

/// <summary>
/// A chat that stops at a budget that asks to go on (F7.3): the runner learns where its ask stands, and going on is
/// two calls, the permission first and then a message that carries the answer on (Louis's pick).
/// </summary>
public class ChatRunnerAskTests
{
    /// <summary>A runner over the stub API whose first message stops at an ask budget the chat may go past.</summary>
    private sealed class Harness
    {
        public readonly ChatRunner Runner;
        public readonly StubHandler Handler;
        public readonly ChatStore Store;

        /// <summary>Builds it, on a clock that never moves by itself.</summary>
        public Harness()
        {
            var settings = new ChatSettings();
            var api = FixtureApi.Client(settings, out Handler, asksToGoOn: true);
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero));
            Store = new ChatStore(new RecordingJSRuntime(), settings);
            Runner = new ChatRunner(api, Store, new ChatText(),
                () => api.CreateSessionAsync([SampleToolset.Alpha]), clock)
            { Draft = "Hallo?" };
        }

        /// <summary>Sends the draft, and gives the ask's first read its turn.</summary>
        public async Task<Turn> SendAsync()
        {
            await Runner.SendAsync();
            for (int tries = 0; tries < 100; tries++) await Task.Yield();
            return Runner.Chat!.Turns[^1];
        }
    }

    /// <summary>A turn stopped at an ask budget learns at once that the chat may go on.</summary>
    [Test]
    public async Task ATurnStoppedAtAnAskBudget_LearnsItMayGoOn()
    {
        var h = new Harness();

        var stopped = await h.SendAsync();

        Assert.Multiple(() =>
        {
            Assert.That(stopped.AsksToGoOn, Is.True);
            Assert.That(stopped.Ask, Is.EqualTo(BudgetAskState.GoOn));
        });
    }

    /// <summary>
    /// A chat a reload takes up, whose last turn stopped at an ask budget, reads its ask again (FX272): the state
    /// isn't saved, so the check starts again from the server's answer.
    /// </summary>
    [Test]
    public async Task AReloadedChatThatAsks_ReadsItsAskAgain()
    {
        var h = new Harness();
        var stopped = new Turn { AsksToGoOn = true };
        var saved = new Chat
        {
            SessionId = FixtureApi.SessionId,
            UpdatedAt = DateTimeOffset.UtcNow,
            Turns = [stopped]
        };
        await h.Store.LoadAsync();
        h.Store.Chats.Add(saved);

        await h.Runner.ResumeAsync();
        for (int tries = 0; tries < 100; tries++) await Task.Yield();

        Assert.That(stopped.Ask, Is.EqualTo(BudgetAskState.GoOn));
    }

    /// <summary>
    /// Going on asks for the permission, then sends a message that carries the answer on, with no words of the
    /// person's own; the stopped turn no longer offers to go on.
    /// </summary>
    [Test]
    public async Task GoingOn_AsksFirst_ThenCarriesTheAnswerOn()
    {
        var h = new Harness();
        var stopped = await h.SendAsync();

        await h.Runner.CarryOnAsync(stopped);
        var asked = h.Handler.Requests.Select(request => new Uri(request.Url).AbsolutePath).ToList();
        var carried = h.Runner.Chat!.Turns[^1];

        Assert.Multiple(() =>
        {
            Assert.That(asked[^2..],
                Is.EqualTo(new[]
                {
                    $"/v1/sessions/{FixtureApi.SessionId}/budget/ask/go-on",
                    $"/v1/sessions/{FixtureApi.SessionId}/messages"
                }));
            Assert.That(h.Handler.Requests[^1].Body, Does.Contain("\"carryOn\":true"));
            Assert.That(carried, Is.Not.SameAs(stopped));
            Assert.That(carried.UserText, Is.Empty);
            Assert.That(stopped.Ask, Is.Null);
        });
    }
}
