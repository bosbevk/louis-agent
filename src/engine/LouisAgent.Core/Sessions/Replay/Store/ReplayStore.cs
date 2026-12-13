using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using LouisAgent.Core.Config;
using LouisAgent.Core.Sessions.SubSessions;

namespace LouisAgent.Core.Sessions.Replay.Store;

/// <summary>
/// The saved web input of eval runs: each answer kept once by its hash, and each trial's index of what it asked, so a
/// replay answers an ask from its first recording. Private: only the seams open it, nothing serves it, and
/// <c>/data/</c> is git-ignored.
/// </summary>
public sealed class ReplayStore(string directory, TimeProvider? clock = null)
{
    /// <summary>snake_case properties; enums as snake_case names, never numbers (ADR 0024).</summary>
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false) },
    };

    /// <summary>One writer of an index at a time, since a parent and its sub-session record at once.</summary>
    private readonly SemaphoreSlim _indexLock = new(1, 1);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <summary>
    /// Every answer, once per hash, as <c>answers/{sha256}.json</c>: its JSON bytes, hashed as they are.
    /// </summary>
    private string Answers => Path.Combine(directory, "answers");

    /// <summary>Each trial's index, <c>trials/{safe name}.jsonl</c>, one line per ask.</summary>
    private string Trials => Path.Combine(directory, "trials");

    /// <summary>
    /// The process's one store: where <c>Agent:ReplayDirectory</c> is set, else null. The only place outside the
    /// setting that names it.
    /// </summary>
    public static ReplayStore? From(AgentOptions options) =>
        options.ReplayDirectory is { } directory ? new ReplayStore(directory) : null;

    /// <summary>
    /// A trial's recording starts afresh: what an earlier attempt of it wrote is removed, since a retried trial
    /// records under the same key.
    /// </summary>
    public async Task StartTrialAsync(string trial, CancellationToken cancellationToken = default)
    {
        string path = IndexOf(trial);
        // A rare gap is left as it is: an earlier attempt still closing could write after this clear, and its ask
        // would sit beside the second attempt's. If it ever shows, key the index by session.
        await _indexLock.WaitAsync(cancellationToken);
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        finally
        {
            _indexLock.Release();
        }
    }

    /// <summary>Keeps an answer to an ask: its bytes once by their hash, and a line in the trial's index.</summary>
    public Task SaveAnswerAsync<T>(string trial, ReplayAsk ask, T answer,
        CancellationToken cancellationToken = default) =>
        SaveAnswerAsync(trial, ask, answer, null, cancellationToken);

    /// <summary>
    /// Keeps an answer to an ask, and beside it the starts of the sessions the asked call opened, so a replay can
    /// show them again.
    /// </summary>
    public async Task SaveAnswerAsync<T>(string trial, ReplayAsk ask, T answer,
        IReadOnlyList<SubSessionEvent>? subSessionStarts, CancellationToken cancellationToken = default)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(answer, Json);
        string hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        await WriteAnswerOnceAsync(hash, bytes, cancellationToken);
        var line = new ReplayIndexLine(trial, ask.Kind, ask.Key, _clock.GetUtcNow(), hash, null)
        {
            SubSessionStarts = subSessionStarts
        };
        await AppendAsync(line, cancellationToken);
    }

    /// <summary>Keeps an ask that failed, with its error, so a replay fails the same way.</summary>
    public Task SaveFailureAsync(string trial, ReplayAsk ask, string error,
        CancellationToken cancellationToken = default) =>
        AppendAsync(new ReplayIndexLine(trial, ask.Kind, ask.Key, _clock.GetUtcNow(), null, error), cancellationToken);

    /// <summary>
    /// The first recording of <paramref name="ask"/> in the trial, or null when there is none (or no such trial).
    /// </summary>
    public async Task<ReplayAnswer<T>?> FindAsync<T>(string trial, ReplayAsk ask,
        CancellationToken cancellationToken = default)
    {
        string index = IndexOf(trial);
        if (!File.Exists(index)) return null;

        foreach (string text in await File.ReadAllLinesAsync(index, cancellationToken))
        {
            if (ParseLine(text) is not { } line || line.Ask != ask) continue;
            if (line.Error is not null) return new ReplayAnswer<T>.Failed(line.Error);
            if (await ReadAnswerAsync<T>(line.Hash, cancellationToken) is { } answered)
                return answered with { SubSessionStarts = line.SubSessionStarts ?? [] };
        }

        return null;
    }

    /// <summary>
    /// Every distinct ask of <paramref name="kind"/> recorded in the trial, in the order recorded, so a miss can say
    /// what changed; empty when there is none.
    /// </summary>
    public async Task<IReadOnlyList<ReplayAsk>> AsksAsync(string trial, ReplayKind kind,
        CancellationToken cancellationToken = default)
    {
        string index = IndexOf(trial);
        if (!File.Exists(index)) return [];

        return (await File.ReadAllLinesAsync(index, cancellationToken))
            .Select(ParseLine).OfType<ReplayIndexLine>().Where(line => line.Kind == kind).Select(line => line.Ask)
            .Distinct().ToList();
    }

    /// <summary>A trial's index file, under its safe name.</summary>
    private string IndexOf(string trial) => TrialFileName.Under(Trials, $"{TrialFileName.Of(trial)}.jsonl");

    /// <summary>One line of an index, or none when it is blank or not a line this store wrote.</summary>
    private static ReplayIndexLine? ParseLine(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            return JsonSerializer.Deserialize<ReplayIndexLine>(text, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// The answer a hash names, wrapped, since for a struct "no file" as a bare value would be a real one. The hash
    /// comes from a file, so it must be 64 lowercase hex digits before it is part of a path (ADR 0004).
    /// </summary>
    private async Task<ReplayAnswer<T>.Answered?> ReadAnswerAsync<T>(string? hash, CancellationToken cancellationToken)
    {
        if (hash is not { Length: 64 } || !hash.All(char.IsAsciiHexDigitLower)) return null;
        string path = Path.Combine(Answers, $"{hash}.json");
        if (!File.Exists(path)) return null;
        return JsonSerializer.Deserialize<T>(await File.ReadAllBytesAsync(path, cancellationToken), Json) is { } value
            ? new ReplayAnswer<T>.Answered(value)
            : null;
    }

    /// <summary>
    /// Writes an answer under its hash once: to a temporary name, then moved into place; a hash already there is
    /// skipped, and a racing writer is no error.
    /// </summary>
    private async Task WriteAnswerOnceAsync(string hash, byte[] bytes, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Answers);
        string path = Path.Combine(Answers, $"{hash}.json");
        if (File.Exists(path)) return;

        string temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllBytesAsync(temporary, bytes, cancellationToken);
        try
        {
            File.Move(temporary, path);
        }
        catch (IOException) when (File.Exists(path))
        {
            File.Delete(temporary);
        }
    }

    /// <summary>Adds a line to a trial's index, one writer at a time.</summary>
    private async Task AppendAsync(ReplayIndexLine line, CancellationToken cancellationToken)
    {
        string path = IndexOf(line.Trial);
        await _indexLock.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(Trials);
            await File.AppendAllTextAsync(path, $"{JsonSerializer.Serialize(line, Json)}\n", cancellationToken);
        }
        finally
        {
            _indexLock.Release();
        }
    }
}
