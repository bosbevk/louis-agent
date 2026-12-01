using LouisAgent.Core.Config.Limits;

namespace LouisAgent.Core.Sessions.SubSessions;

/// <summary>
/// A chat's open sub-sessions, by handle: the host (the API's session) owns one and makes it current for each
/// turn, like <see cref="SessionAttachments"/>; <c>AskAgent</c> then keeps a child open instead of deleting it (never a
/// lookup agent), and finds it again for a follow-up. With none current (an MCP call, the CLI) nothing is kept.
/// </summary>
/// <remarks>
/// At most <paramref name="cap"/> are open per chat, the host's limit (the oldest is closed when another opens), and
/// <see cref="CloseAllAsync"/> runs when the chat ends, so a peer never keeps a sub-session nobody will use; the
/// peer's own idle timeout is the fallback. Handles count up for the chat's life and are never reused.
/// </remarks>
/// <param name="cap">The open sub-sessions one chat may keep.</param>
public sealed class SubSessionRegistry(int cap)
{
    /// <summary>A registry keeping as many as the host's limit does when none is given.</summary>
    public SubSessionRegistry() : this(new DelegationLimits().OpenSubSessions)
    {
    }

    private static readonly AsyncLocal<SubSessionRegistry?> CurrentRegistry = new();

    private readonly Lock _lock = new();
    private readonly List<OpenSubSession> _open = [];
    private int _next;

    /// <summary>Makes <paramref name="registry"/> this flow's registry until the result is disposed.</summary>
    public static IDisposable Use(SubSessionRegistry registry)
    {
        var previous = CurrentRegistry.Value;
        CurrentRegistry.Value = registry;
        return new Restore(previous);
    }

    /// <summary>The chat's registry in this flow; null when no host set one.</summary>
    public static SubSessionRegistry? Current => CurrentRegistry.Value;

    /// <summary>The open sub-sessions, oldest first.</summary>
    public IReadOnlyList<OpenSubSession> Open
    {
        get
        {
            lock (_lock) return [.. _open];
        }
    }

    /// <summary>
    /// Keeps <paramref name="entry"/> under the next handle, closing the oldest past the cap; returns the handle.
    /// </summary>
    public async Task<string> AddAsync(OpenSubSession entry)
    {
        var (handle, evicted) = Keep(entry);
        foreach (var old in evicted) await old.Close();
        return handle;
    }

    /// <summary>
    /// Keeps the entry under the next handle and takes out the oldest past the cap, as one step under the lock; the
    /// ones taken out are closed by the caller, outside it.
    /// </summary>
    private (string Handle, List<OpenSubSession> Evicted) Keep(OpenSubSession entry)
    {
        List<OpenSubSession> evicted = [];
        lock (_lock)
        {
            string handle = $"sub-{++_next}";
            _open.Add(entry with { Handle = handle });
            while (_open.Count > cap)
            {
                evicted.Add(_open[0]);
                _open.RemoveAt(0);
            }

            return (handle, evicted);
        }
    }

    /// <summary>The open sub-session with this handle, or null.</summary>
    public OpenSubSession? Find(string handle)
    {
        lock (_lock)
            return _open.FirstOrDefault(o =>
                string.Equals(o.Handle, handle.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Swaps the entry with this handle for what <paramref name="change"/> makes of it, if it is still kept.
    /// </summary>
    public void Update(string handle, Func<OpenSubSession, OpenSubSession> change)
    {
        lock (_lock)
        {
            int at = _open.FindIndex(o => string.Equals(o.Handle, handle.Trim(), StringComparison.OrdinalIgnoreCase));
            if (at >= 0) _open[at] = change(_open[at]);
        }
    }

    /// <summary>Forgets a sub-session without closing it (the peer already dropped it).</summary>
    public bool Remove(string handle)
    {
        lock (_lock)
            return _open.RemoveAll(o => string.Equals(o.Handle, handle.Trim(), StringComparison.OrdinalIgnoreCase)) > 0;
    }

    /// <summary>Closes every open sub-session on its peer and empties the registry: the chat is over.</summary>
    public async Task CloseAllAsync()
    {
        foreach (var open in TakeAll()) await open.Close();
    }

    /// <summary>
    /// Takes every open sub-session out, in one step under the lock, for the caller to close outside it.
    /// </summary>
    private OpenSubSession[] TakeAll()
    {
        lock (_lock)
        {
            OpenSubSession[] all = [.. _open];
            _open.Clear();
            return all;
        }
    }

    private sealed class Restore(SubSessionRegistry? previous) : IDisposable
    {
        public void Dispose() => CurrentRegistry.Value = previous;
    }
}
