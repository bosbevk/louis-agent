using LouisAgent.Cli.Screens.Rich.Typing;

namespace LouisAgent.Cli.Tests.Terminal.Keys;

/// <summary>
/// The keys of a terminal as the chat takes them itself: one at a time, and whoever takes one waits until it is
/// pressed. A test presses them, and knows when the chat has had them all and waits for more.
/// </summary>
/// <remarks>
/// Fake: a test run has no keyboard. Nothing in it is timed, so a test waits for what happens and never for a while.
/// </remarks>
internal sealed class FakeKeys : IDisposable
{
    /// <summary>Longer than anything here takes.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    /// <summary>Held for all below it, and waited on for a change in it.</summary>
    private readonly object _gate = new();

    /// <summary>The keys nothing has taken yet.</summary>
    private readonly Queue<ConsoleKeyInfo> _keys = new();

    /// <summary>Someone waits for a key.</summary>
    private bool _isAsked;

    /// <summary>The terminal is gone.</summary>
    private bool _isGone;

    /// <summary>The terminal hung up, and goes on answering.</summary>
    private bool _isHungUp;

    /// <summary>
    /// Happens once, between a key being taken and the chat having it, where a real thread can be held up too.
    /// </summary>
    public Action? BeforeHandingOver { private get; set; }

    /// <summary>How many keys were thrown away as they waited.</summary>
    public int ThrownAway { get; private set; }

    /// <summary>How many times a key was asked for.</summary>
    public int Asked { get; private set; }

    /// <summary>How many keys wait that nothing has taken yet.</summary>
    public int Waiting
    {
        get
        {
            lock (_gate) return _keys.Count;
        }
    }

    /// <summary>The keyboard that takes these.</summary>
    public Keyboard OpenKeyboard() => new(new EarlyKeys(() => Waiting > 0, ThrowOneAway), TakeKey);

    /// <summary>Presses a key for each character, as a terminal hands them over; Enter is a carriage return.</summary>
    public void Press(string text) => Add(text.Select(KeyOf));

    /// <summary>Presses a key that types no letter.</summary>
    public void Press(ConsoleKey key) =>
        Add([new ConsoleKeyInfo('\0', key, shift: false, alt: false, control: false)]);

    /// <summary>
    /// The terminal hangs up as one on Linux does: from now on it hands over the same character without a key, however
    /// often it is asked.
    /// </summary>
    public void HangUp()
    {
        lock (_gate)
        {
            _isHungUp = true;
            Monitor.PulseAll(_gate);
        }
    }

    /// <summary>The terminal goes away, and whoever waits for a key finds out.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _isGone = true;
            Monitor.PulseAll(_gate);
        }
    }

    /// <summary>
    /// Waits until every key was taken and the next one is asked for, so all that came of them has happened. It fails
    /// the test when that doesn't come.
    /// </summary>
    public void WaitUntilAsked()
    {
        lock (_gate)
        {
            while (!_isAsked || _keys.Count > 0)
                Assert.That(Monitor.Wait(_gate, Patience), Is.True, "nobody asks for a key");
        }
    }

    /// <summary>Puts the keys where they wait.</summary>
    private void Add(IEnumerable<ConsoleKeyInfo> keys)
    {
        lock (_gate)
        {
            foreach (var key in keys) _keys.Enqueue(key);
            Monitor.PulseAll(_gate);
        }
    }

    /// <summary>Takes the next key, and waits for it when there is none.</summary>
    private ConsoleKeyInfo TakeKey()
    {
        ConsoleKeyInfo key;
        Action? happens;
        lock (_gate)
        {
            Asked++;
            _isAsked = true;
            Monitor.PulseAll(_gate);
            while (_keys.Count == 0 && !_isGone && !_isHungUp) Monitor.Wait(_gate);
            _isAsked = false;
            if (_isGone) throw new InvalidOperationException("the terminal is gone");
            if (_isHungUp) return new ConsoleKeyInfo('\u0004', default, shift: false, alt: false, control: false);

            key = _keys.Dequeue();
            (happens, BeforeHandingOver) = (BeforeHandingOver, null);
        }

        happens?.Invoke();
        return key;
    }

    /// <summary>Takes a key that waits, and shows it nowhere.</summary>
    private void ThrowOneAway()
    {
        lock (_gate)
        {
            _keys.Dequeue();
            ThrownAway++;
        }
    }

    /// <summary>The key that types this character, with Ctrl held for the ones that need it.</summary>
    private static ConsoleKeyInfo KeyOf(char character)
    {
        var (key, isCtrlHeld) = character switch
        {
            '\r' => (ConsoleKey.Enter, false),
            '\n' => (ConsoleKey.Enter, true),
            '\u0004' => (ConsoleKey.D, true),
            '\u001A' => (ConsoleKey.Z, true),
            _ => (default(ConsoleKey), false)
        };
        return new ConsoleKeyInfo(character, key, shift: false, alt: false, isCtrlHeld);
    }
}
