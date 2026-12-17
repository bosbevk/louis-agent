namespace LouisAgent.Abstractions.Tools.Outcomes;

/// <summary>
/// How the code that cuts an effect off, such as a script killed at its time limit, says that nobody knows how far it
/// got, while the tool still answers the model with text. Whoever runs the call watches it, as the engine's audit does.
/// </summary>
/// <remarks>
/// Ambient context, held in an <see cref="AsyncLocal{T}"/> as a turn's principal is: the report goes from deep in the
/// call to the watcher above it, so no tool's signature or text carries it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0144-auditable-tool-execution.md">ADR 0144: auditable tool execution</seealso>
/// <seealso href="https://learn.microsoft.com/dotnet/api/system.threading.asynclocal-1">Microsoft: AsyncLocal</seealso>
public sealed class EffectOutcome : IDisposable
{
    private static readonly AsyncLocal<EffectOutcome?> Watching = new();

    private readonly EffectOutcome? _before;

    /// <summary>Set from whichever thread the effect was cut off on.</summary>
    private volatile bool _isUnknown;

    private EffectOutcome(EffectOutcome? before) => _before = before;

    /// <summary>Whether the watched call's outcome was reported unknown.</summary>
    public bool IsUnknown => _isUnknown;

    /// <summary>Watches the call that follows, until it is disposed and the watcher before it hears again.</summary>
    public static EffectOutcome Watch()
    {
        var watcher = new EffectOutcome(Watching.Value);
        Watching.Value = watcher;
        return watcher;
    }

    /// <summary>
    /// Says that the running effect was cut off, so nobody knows how far it got. With nobody watching it does nothing.
    /// </summary>
    public static void ReportUnknown()
    {
        // The watcher itself is changed, since a value set here would never flow back up to the call that watches.
        if (Watching.Value is { } watcher) watcher._isUnknown = true;
    }

    /// <summary>Ends the watch.</summary>
    public void Dispose() => Watching.Value = _before;
}
