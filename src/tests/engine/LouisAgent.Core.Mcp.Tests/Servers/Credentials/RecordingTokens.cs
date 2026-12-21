using System.Collections.Concurrent;
using LouisAgent.Core.Mcp.Credentials;

namespace LouisAgent.Core.Mcp.Tests.Servers.Credentials;

/// <summary>
/// A product's source of tokens that a test holds: it counts what it is asked for each server and each refusal it is
/// told of, and gives a new token each time until the test has it fail, wait or give something else.
/// </summary>
/// <remarks>
/// A Spy (Meszaros's test doubles): it answers as a real source would and records what the framework asked of it,
/// so a test proves both what reached a server and that nothing asked when it shouldn't.
/// </remarks>
internal sealed class RecordingTokens : IServerTokens
{
    /// <summary>A text no other part of a test holds, in every token given, so finding it anywhere is a leak.</summary>
    public const string Seeded = "seeded-token-7f3a";

    private readonly ConcurrentDictionary<string, int> _asks = new();
    private readonly ConcurrentDictionary<string, int> _refusals = new();

    /// <summary>
    /// What it answers an ask for a server with, the asks for that server counted from 1: a new token each time until
    /// a test changes it.
    /// </summary>
    public Func<string, int, CancellationToken, ValueTask<BearerToken?>> Answers { get; set; } =
        (server, ask, _) => ValueTask.FromResult<BearerToken?>(new BearerToken(TokenFor(server, ask)));

    /// <summary>
    /// Whether it fails when it is told of a refusal, after counting it, as a product's broken store would.
    /// </summary>
    public bool FailsToHearRefusals { get; set; }

    /// <summary>The text of the token it gives at first for this ask for this server.</summary>
    public static string TokenFor(string server, int ask) => $"{Seeded}-{server}-{ask}";

    /// <summary>An answer that fails, as a source that can't reach its own store does.</summary>
    public static ValueTask<BearerToken?> Fails(string server, int ask, CancellationToken cancellationToken) =>
        throw new InvalidOperationException();

    /// <summary>An answer that never comes, from a source that doesn't listen to its stop either.</summary>
    public static async ValueTask<BearerToken?> NeverAnswers(string server, int ask,
        CancellationToken cancellationToken) =>
        await new TaskCompletionSource<BearerToken?>().Task;

    /// <summary>An answer that is always this token, or none.</summary>
    public static Func<string, int, CancellationToken, ValueTask<BearerToken?>> Gives(string? text) =>
        (_, _, _) => ValueTask.FromResult(text is null ? null : new BearerToken(text));

    /// <summary>How many times it was asked for a token for this server.</summary>
    public int AsksFor(string server) => _asks.GetValueOrDefault(server);

    /// <summary>How many times it was told that this server refused a token it gave.</summary>
    public int RefusalsOf(string server) => _refusals.GetValueOrDefault(server);

    /// <summary>Counts the ask, then answers it as the test wants.</summary>
    public ValueTask<BearerToken?> TokenForAsync(string server, CancellationToken cancellationToken)
    {
        int ask = _asks.AddOrUpdate(server, 1, (_, asked) => asked + 1);
        return Answers(server, ask, cancellationToken);
    }

    /// <summary>Counts the refusal, then fails if the test wants it to.</summary>
    public void OnRefused(string server)
    {
        _refusals.AddOrUpdate(server, 1, (_, refused) => refused + 1);
        if (FailsToHearRefusals) throw new InvalidOperationException();
    }
}
