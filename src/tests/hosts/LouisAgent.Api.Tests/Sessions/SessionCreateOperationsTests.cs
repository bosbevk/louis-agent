using LouisAgent.Api.Sessions.Opening;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>A caller can retry or cancel its create without ever receiving the child's reply.</summary>
public class SessionCreateOperationsTests
{
    /// <summary>Concurrent cancellations share one removal attempt, and failure permits another attempt.</summary>
    [Test]
    public async Task TwoCancellers_ClaimCleanupOnce_AndCanRetryFailure()
    {
        var operations = new SessionCreateOperations<string>(TimeSpan.FromMinutes(1), TimeProvider.System);
        Guid id = Guid.NewGuid();
        var firstRemoval = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int removals = 0;
        Task Remove(string child)
        {
            Assert.That(child, Is.EqualTo("child"));
            return ++removals == 1 ? firstRemoval.Task : Task.CompletedTask;
        }

        string created = await operations.CreateAsync("caller", id, "body", () => Task.FromResult("child"),
            child => child, Remove, () => "cancelled", () => "conflict", () => "full", CancellationToken.None);
        Assert.That(created, Is.EqualTo("child"));

        Task<bool> first = operations.CancelAsync("caller", id, Remove);
        Assert.That(await operations.CancelAsync("caller", id, Remove), Is.True);
        Assert.That(removals, Is.EqualTo(1));
        firstRemoval.SetException(new IOException("The session store did not respond."));
        Assert.ThrowsAsync<IOException>(async () =>
        {
            await first;
        });

        Assert.That(await operations.CancelAsync("caller", id, Remove), Is.True);
        Assert.That(await operations.CancelAsync("caller", id, Remove), Is.True);
        Assert.That(removals, Is.EqualTo(2));
    }

    /// <summary>Concurrent retries share one create and cancellation removes the child when it is ready.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task CancellationDuringDuplicateCreate_RemovesTheChild(bool firstRemovalFails)
    {
        var operations = new SessionCreateOperations<string>(TimeSpan.FromMinutes(1), TimeProvider.System);
        var creation = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var removed = new List<string>();
        Guid id = Guid.NewGuid();
        int calls = 0;
        Task<string> first = Create();
        Task<string> retry = Create();
        bool cancelled = await operations.CancelAsync("caller", id, Remove);
        creation.SetResult("child");

        Assert.Multiple(() =>
        {
            Assert.That(cancelled, Is.True);
            Assert.That(calls, Is.EqualTo(1));
        });
        Assert.That(await Task.WhenAll(first, retry), Is.EqualTo(new[] { "cancelled", "cancelled" }));
        Assert.That(await operations.CancelAsync("caller", id, Remove), Is.True);
        Assert.That(removed, Is.EqualTo(firstRemovalFails ? new[] { "child", "child" } : new[] { "child" }));

        Task<string> Create() => operations.CreateAsync("caller", id, "body", () =>
        {
            calls++;
            return creation.Task;
        }, child => child, Remove, () => "cancelled", () => "conflict", () => "full", CancellationToken.None);

        Task Remove(string child)
        {
            removed.Add(child);
            if (firstRemovalFails && removed.Count == 1)
                return Task.FromException(new IOException("The session store did not respond."));
            return Task.CompletedTask;
        }
    }

    /// <summary>A cancellation before creation stops that caller only, and a sent reply can be replayed.</summary>
    [Test]
    public async Task CancellationIsScopedAndACompletedCreateCanBeRetried()
    {
        var operations = new SessionCreateOperations<string>(TimeSpan.FromMinutes(1), TimeProvider.System);
        Guid id = Guid.NewGuid();
        var deleted = new List<string>();
        await operations.CancelAsync("one", id, Remove);
        Assert.That(await Create("one", "a"), Is.EqualTo("cancelled"));
        Assert.That(await Create("two", "a"), Is.EqualTo("child"));
        Assert.That(await Create("two", "a"), Is.EqualTo("child"));
        Assert.That(await Create("two", "b"), Is.EqualTo("conflict"));
        await operations.CancelAsync("two", id, Remove);
        Assert.That(deleted, Is.EqualTo(new[] { "child" }));

        Task<string> Create(string caller, string body) => operations.CreateAsync(caller, id, body,
            () => Task.FromResult("child"), child => child, Remove,
            () => "cancelled", () => "conflict", () => "full", CancellationToken.None);

        Task Remove(string child)
        {
            deleted.Add(child);
            return Task.CompletedTask;
        }
    }
}
