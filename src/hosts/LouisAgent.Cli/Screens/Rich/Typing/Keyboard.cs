namespace LouisAgent.Cli.Screens.Rich.Typing;

/// <summary>
/// The keys of the terminal, taken one at a time and only when one is asked for, so what a person types during a reply
/// waits where it always did. A key from before a question stood there never comes out while that question waits.
/// </summary>
/// <remarks>
/// Producer and consumer: nothing can end a wait for a key, so a thread of its own does the waiting, and whoever asked
/// can stop asking. The key it then still brings is for whoever asks next.
/// </remarks>
/// <param name="early">The keys that wait in the terminal, to throw away.</param>
/// <param name="takeKey">Waits for the next key and takes it, and shows it nowhere.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed class Keyboard(EarlyKeys early, Func<ConsoleKeyInfo> takeKey)
{
    /// <summary>
    /// Held for all below it, and waited on for a change in it, which .NET's own Lock can't do.
    /// </summary>
    private readonly object _gate = new();

    /// <summary>Waits for the keys; none until the first is asked for.</summary>
    private Thread? _thread;

    /// <summary>The key that was taken and that nobody has had yet.</summary>
    private ConsoleKeyInfo? _taken;

    /// <summary>Someone asks for a key.</summary>
    private bool _isWanted;

    /// <summary>The thread waits for a key, or has one it hasn't handed over.</summary>
    private bool _isTaking;

    /// <summary>The terminal is gone, so no key comes any more.</summary>
    private bool _isGone;

    /// <summary>How many questions there have been.</summary>
    private long _questions;

    /// <summary>The number of the question that waits, or zero while a message is awaited.</summary>
    private long _question;

    /// <summary>Keys from before the question may still wait in the terminal.</summary>
    private bool _hasEarly;

    /// <summary>The keyboard of this program's own terminal, whatever reader a program put in front of it.</summary>
    public static Keyboard OfTerminal() => new(FindEarlyKeys(), () => Console.ReadKey(intercept: true));

    /// <summary>What waits in this program's own terminal, for a chat that takes no keys itself.</summary>
    public static EarlyKeys FindEarlyKeys() =>
        new(() => Console.KeyAvailable, () => _ = Console.ReadKey(intercept: true));

    /// <summary>
    /// Waits for the next key. None comes once the wait is ended or the terminal is gone.
    /// </summary>
    /// <param name="ended">Ends the wait, also when it was cancelled before it began.</param>
    public ConsoleKeyInfo? Take(CancellationToken ended)
    {
        using var waking = ended.Register(Wake);
        lock (_gate)
        {
            _thread ??= Start();
            while (!ended.IsCancellationRequested)
            {
                if (_taken is { } key)
                {
                    _taken = null;
                    return key;
                }

                if (_isGone) return null;

                _isWanted = true;
                Monitor.PulseAll(_gate);
                Monitor.Wait(_gate);
            }

            _isWanted = false;
            return null;
        }
    }

    /// <summary>
    /// A question stands there now. Whatever was typed until this moment is thrown away, wherever it had got to.
    /// </summary>
    public void ThrowAway()
    {
        lock (_gate)
        {
            _question = ++_questions;
            _taken = null;
            _hasEarly = _isTaking;
            // While the thread waits for a key, asking the terminal for another would wait with it. It throws them away
            // itself, once it has the one it waits for.
            if (!_isTaking) early.ThrowAway();
        }
    }

    /// <summary>The person's next message is awaited, and what they typed ahead of it is part of it.</summary>
    public void LetThrough()
    {
        lock (_gate) (_question, _hasEarly) = (0, false);
    }

    /// <summary>Has whoever waits look again.</summary>
    private void Wake()
    {
        lock (_gate) Monitor.PulseAll(_gate);
    }

    /// <summary>Starts the thread, which doesn't keep the program alive.</summary>
    private Thread Start()
    {
        var thread = new Thread(TakeKeys)
        {
            IsBackground = true,
            Name = nameof(Keyboard)
        };
        thread.Start();
        return thread;
    }

    /// <summary>Takes a key each time one is asked for, for as long as there is a terminal.</summary>
    private void TakeKeys()
    {
        try
        {
            while (true) TakeOne();
        }
        catch (Exception)
        {
            // Whatever is wrong with the terminal, on this thread it would end the program. To the chat it is the end
            // of what a person types.
            lock (_gate)
            {
                _isGone = true;
                Monitor.PulseAll(_gate);
            }
        }
    }

    /// <summary>Waits until a key is asked for, takes it, and hands it over unless a question came up since.</summary>
    private void TakeOne()
    {
        long question;
        bool hasEarly;
        lock (_gate)
        {
            while (!_isWanted) Monitor.Wait(_gate);
            (_isTaking, question, hasEarly) = (true, _question, _hasEarly);
            _hasEarly = false;
        }

        if (hasEarly) early.ThrowAway();
        var key = takeKey();
        if (IsHungUp(key)) throw new EndOfStreamException();

        lock (_gate)
        {
            _isTaking = false;
            // It may have been pressed before the question that waits now, and nobody can tell.
            if (_question > question) return;

            _taken = key;
            _isWanted = false;
            Monitor.PulseAll(_gate);
        }
    }

    /// <summary>
    /// The terminal hung up. On Linux .NET then gives this character without a key, again and again, and never fails; a
    /// Ctrl+D that a person presses comes with its key.
    /// </summary>
    private static bool IsHungUp(ConsoleKeyInfo key) => key is { KeyChar: '\u0004', Key: default(ConsoleKey) };
}
