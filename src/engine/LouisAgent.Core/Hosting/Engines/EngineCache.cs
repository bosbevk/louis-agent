using System.Collections.Concurrent;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting.Messages;
using LouisAgent.Core.Hosting.Messages.Holes;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Hosting.Engines;

/// <summary>
/// The factory's engines, one per <see cref="ProfileKey"/>: built once on first use, outside the lock, and past the
/// host's limit of engines the least recently used is dropped (a session keeps its own engine, so a drop never breaks
/// a chat; the next session with that key builds it again).
/// </summary>
/// <param name="limits">The host's limits, among them how many engines it keeps built.</param>
public sealed class EngineCache(HostLimits limits)
{
    private static readonly ILogger Log = AgentLogging.For<EngineCache>();

    private readonly ConcurrentDictionary<ProfileKey, Lazy<AgentEngine>> _engines = new();
    private readonly ConcurrentDictionary<ProfileKey, long> _lastUsed = new();
    private readonly Lock _evicting = new();
    private long _ticks;

    /// <summary>The keys' <see cref="ProfileKey.Text"/>, for the factory's <c>Profiles</c>.</summary>
    public IReadOnlyCollection<string> Keys => _engines.Keys.Select(k => k.Text).ToList();

    /// <summary>
    /// The engine for this key, built with <paramref name="build"/> the first time it is asked for, dropping the least
    /// recently used first when the cache is full.
    /// </summary>
    public AgentEngine GetOrAdd(ProfileKey key, Func<AgentEngine> build)
    {
        _lastUsed[key] = Interlocked.Increment(ref _ticks);
        if (_engines.TryGetValue(key, out var existing)) return existing.Value;

        Lazy<AgentEngine> engine;
        lock (_evicting)
        {
            while (_engines.Count >= limits.Engines && !_engines.ContainsKey(key))
            {
                var oldest = _engines.Keys.Where(k => k != key).MinBy(k => _lastUsed.GetValueOrDefault(k))!;
                _engines.TryRemove(oldest, out _);
                _lastUsed.TryRemove(oldest, out _);
                var dropped = new ToolsetProfileDroppedHoles(oldest.Text.Length == 0 ? "(none)" : oldest.Text,
                    limits.Engines);
                Log.Log(LogLevel.Information, HostingLogMessage.ToolsetProfileDropped, dropped);
            }

            engine = _engines.GetOrAdd(key, _ => new Lazy<AgentEngine>(build));
        }

        // Built outside the lock: building one profile doesn't hold up another.
        return engine.Value;
    }
}
