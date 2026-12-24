using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Keys;

namespace LouisAgent.Cli.Tests.Lines;

/// <summary>
/// A line is replaced on one thread while another writes what waits. What the program is told is what the person sees,
/// whichever of the two comes first.
/// </summary>
/// <remarks>Both start at one gate, many times over, so nothing here waits for a while.</remarks>
public class LineRaceTests
{
    /// <summary>How often the two meet.</summary>
    private const int Times = 2_000;

    /// <summary>What the line says at first.</summary>
    private const string Old = "old";

    /// <summary>
    /// Told yes, only the new text is ever shown, and told no, only the old one. It is never both and never neither.
    /// </summary>
    [Test]
    public void ReplacedAsItIsWritten_TheAnswerIsTrue([Values] bool isRich)
    {
        List<string> wrong = [];
        for (int time = 0; time < Times; time++)
        {
            var place = new Place(isRich);
            var line = place.Show(Old);
            bool isReplaced = false;

            Together(() => isReplaced = line.TryReplace("new"), place.WriteAll);
            place.WriteAll();

            string expected = isReplaced ? "new" : Old;
            if (place.Written != expected) wrong.Add($"{expected}, and it wrote {place.Written}");
        }

        Assert.That(wrong, Is.Empty);
    }

    /// <summary>Two threads that replace one line are both told yes, and one of their texts is shown.</summary>
    [Test]
    public void ReplacedTwiceAtOnce_BothAreTrue_AndOneTextIsShown([Values] bool isRich)
    {
        List<string> wrong = [];
        for (int time = 0; time < Times; time++)
        {
            var place = new Place(isRich);
            var line = place.Show(Old);
            bool isFirst = false, isSecond = false;

            Together(() => isFirst = line.TryReplace("first"), () => isSecond = line.TryReplace("second"));
            place.WriteAll();

            if (!isFirst || !isSecond || place.Written is not ("first" or "second"))
                wrong.Add($"{isFirst}, {isSecond}, and it wrote {place.Written}");
        }

        Assert.That(wrong, Is.Empty);
    }

    /// <summary>Does both, each on a thread of its own, started at one moment.</summary>
    private static void Together(Action one, Action other)
    {
        using var gate = new Barrier(2);
        var beside = new Thread(() =>
        {
            gate.SignalAndWait();
            one();
        })
        { IsBackground = true };
        beside.Start();
        gate.SignalAndWait();
        other();
        Assert.That(beside.Join(FakeKeys.Patience), Is.True, "it never ends");
    }

    /// <summary>An open chat in which every line waits until the test has them written.</summary>
    private sealed class Place
    {
        /// <summary>What was written, on a terminal that takes the codes apart from the text.</summary>
        private readonly FakeTerminal _written = new(80);

        /// <summary>The program's way to it.</summary>
        private readonly ChatLines _lines = new();

        /// <summary>Opens the one or the other screen's.</summary>
        public Place(bool isRich)
        {
            if (isRich)
            {
                var console = new RichConsole(_written, 80);
                console.HoldLog();
                WriteAll = console.LetLogGo;
                _lines.Open(console);
                return;
            }

            var plain = new PlainLines();
            WriteAll = () => _written.Write(plain.TakeRows());
            _lines.Open(plain);
        }

        /// <summary>Writes all that waits, as the chat's own thread does.</summary>
        public Action WriteAll { get; }

        /// <summary>All that was written, without the mark and the line break of the first line.</summary>
        public string Written => string.Join('\n', _written.ReadRows()).TrimEnd('\n')["* ".Length..];

        /// <summary>Has a line wait here.</summary>
        public ChatLine Show(string text)
        {
            Assert.That(_lines.TryShow(text, out var line), Is.True);
            return line!;
        }
    }
}
