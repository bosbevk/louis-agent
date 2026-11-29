using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Web.Chats.Asks;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Web.Tests.Chats.Asks;

/// <summary>
/// A chat stopped at an ask budget checks quietly where its ask stands (F7.3, Louis's "chat checks quietly"): at
/// once, then every 15 seconds while it waits for the site's owner, for up to 15 minutes; any other answer ends it.
/// </summary>
public class BudgetAskWatchTests
{
    /// <summary>
    /// A watch on a clock the test holds, reading the answers given in turn, the last one ever after.
    /// </summary>
    private sealed class Harness(params BudgetAskState?[] answers)
    {
        public readonly FakeTimeProvider Clock = new(new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero));
        public readonly List<BudgetAskState> Seen = [];
        public int Reads;

        /// <summary>Starts watching, as the runner does when a turn stops at an ask budget.</summary>
        public Task StartAsync(CancellationToken cancellationToken = default) =>
            new BudgetAskWatch(Clock).WatchAsync(_ => Task.FromResult(answers[Math.Min(Reads++, answers.Length - 1)]),
                Seen.Add, cancellationToken);

        /// <summary>Moves the clock on, and gives the watch's next read its turn.</summary>
        public async Task WaitAsync(TimeSpan time)
        {
            Clock.Advance(time);
            for (int tries = 0; tries < 100; tries++) await Task.Yield();
        }
    }

    /// <summary>
    /// A waiting ask is read again every 15 seconds until the owner answers, and then the watch ends.
    /// </summary>
    [Test]
    public async Task AWaitingAsk_IsReadEvery15Seconds_UntilTheOwnerAnswers()
    {
        var h = new Harness(BudgetAskState.Waiting, BudgetAskState.Waiting, BudgetAskState.GoOn);

        var watch = h.StartAsync();
        await h.WaitAsync(TimeSpan.FromSeconds(14));
        int beforeFifteen = h.Reads;
        await h.WaitAsync(TimeSpan.FromSeconds(1));
        await h.WaitAsync(TimeSpan.FromSeconds(15));

        Assert.Multiple(() =>
        {
            Assert.That(beforeFifteen, Is.EqualTo(1), "only the first read before 15 seconds");
            Assert.That(h.Seen,
                Is.EqualTo(new[] { BudgetAskState.Waiting, BudgetAskState.Waiting, BudgetAskState.GoOn }));
            Assert.That(watch.IsCompleted, Is.True);
        });
    }

    /// <summary>An answer at the first read ends the watch at once.</summary>
    [Test]
    public async Task AnAnswerAtOnce_EndsTheWatch()
    {
        var h = new Harness(BudgetAskState.GoOn);

        await h.StartAsync();

        Assert.Multiple(() =>
        {
            Assert.That(h.Seen, Is.EqualTo(new[] { BudgetAskState.GoOn }));
            Assert.That(h.Reads, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// After 15 minutes with no answer the chat stops checking: the first read and one every 15 seconds after it.
    /// </summary>
    [Test]
    public async Task NoAnswerIn15Minutes_StopsChecking()
    {
        var h = new Harness(BudgetAskState.Waiting);

        var watch = h.StartAsync();
        for (int step = 0; step < 70; step++) await h.WaitAsync(TimeSpan.FromSeconds(15));

        Assert.Multiple(() =>
        {
            Assert.That(h.Reads, Is.EqualTo(61));
            Assert.That(watch.IsCompleted, Is.True);
        });
    }

    /// <summary>A read the API couldn't answer changes nothing shown, and the watch reads again next time.</summary>
    [Test]
    public async Task AnUnreadAnswer_ShowsNothing_AndIsReadAgain()
    {
        var h = new Harness(null, BudgetAskState.Refused);

        var watch = h.StartAsync();
        await h.WaitAsync(TimeSpan.FromSeconds(15));

        Assert.Multiple(() =>
        {
            Assert.That(h.Seen, Is.EqualTo(new[] { BudgetAskState.Refused }));
            Assert.That(watch.IsCompleted, Is.True);
        });
    }
}
