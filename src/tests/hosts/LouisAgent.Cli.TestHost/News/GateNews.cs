using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Lines;

namespace LouisAgent.Cli.TestHost.News;

/// <summary>
/// A gate that opens again and again by itself, and what the program shows of it in the chat, as one that drives a
/// device does.
/// </summary>
/// <param name="clock">Times how often it opens; the computer's own, unless a test hands its own.</param>
public sealed class GateNews(TimeProvider? clock = null) : IDisposable
{
    /// <summary>How long it stays shut, so half a sentence can stand there before it opens.</summary>
    public static readonly TimeSpan Between = TimeSpan.FromSeconds(3);

    /// <summary>Held for the line and its count, which belong together.</summary>
    private readonly Lock _lock = new();

    /// <summary>Opens the gate; none while it stays shut.</summary>
    private ITimer? _timer;

    /// <summary>The line that counts; none before the first.</summary>
    private ChatLine? _line;

    /// <summary>How often the gate opened since that line was new.</summary>
    private int _times;

    /// <summary>What shows its lines. Without it nothing is shown, as before the program has its host.</summary>
    public ChatLines? Lines { get; set; }

    /// <summary>From now on the gate opens, and each time is a line of its own.</summary>
    public void TellEachTime() => Open(ShowOne);

    /// <summary>From now on the gate opens, and while a line about it still waits, that line counts on.</summary>
    public void TellHowOften() => Open(Count);

    /// <summary>The gate stays shut.</summary>
    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    /// <inheritdoc/>
    public void Dispose() => Stop();

    /// <summary>Opens the gate again and again, and does this each time.</summary>
    private void Open(Action tell)
    {
        Stop();
        _timer = (clock ?? TimeProvider.System).CreateTimer(_ => tell(), state: null, Between, Between);
    }

    /// <summary>Shows that it opened.</summary>
    private void ShowOne() => Lines?.TryShow(MessageText.Format(GateNewsText.GateOpened));

    /// <summary>Counts on in the line that waits, or begins a new one.</summary>
    private void Count()
    {
        lock (_lock)
        {
            _times++;
            var often = new GateOpenedTimesHoles(_times);
            if (_line is not null && _line.TryReplace(MessageText.Format(GateNewsText.GateOpenedTimes, often))) return;

            _times = 1;
            Lines?.TryShow(MessageText.Format(GateNewsText.GateOpened), out _line);
        }
    }
}
