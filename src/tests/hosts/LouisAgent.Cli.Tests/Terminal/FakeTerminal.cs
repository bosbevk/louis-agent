using System.Globalization;
using System.Text;

namespace LouisAgent.Cli.Tests.Terminal;

/// <summary>
/// A terminal that knows the few codes the chat may send it and no other, so a test that draws on it also proves that
/// nothing else came through. It wraps at its width, as a real one does.
/// </summary>
/// <remarks>
/// Fake: a real terminal can't be read back in a test, and a plain text writer would take a hostile code for text. The
/// codes are written out here and never asked of the chat, or a wrong one in the chat would allow itself.
/// </remarks>
/// <param name="width">How many cells fit on one row.</param>
/// <param name="showsTrueColour">It knows the opening's own colours too, and not only the sixteen.</param>
/// <param name="erasesRows">
/// It knows the one code that blanks the row it writes on, for a test in which the person waits. Without it nothing on
/// the screen can go away again.
/// </param>
/// <param name="movesCursor">
/// It knows how to go to the left edge, up over its rows and blank all from there on, for a test in which the person
/// types. What is written then goes over what stands there.
/// </param>
internal sealed class FakeTerminal(
    int width,
    bool showsTrueColour = false,
    bool erasesRows = false,
    bool movesCursor = false) : TextWriter
{
    /// <summary>Starts every code.</summary>
    private const char Escape = '\u001B';

    /// <summary>How far apart a terminal's tab stops stand.</summary>
    private const int TabStop = 8;

    /// <summary>Back to normal.</summary>
    private const string Normal = "\u001B[0m";

    /// <summary>All from the cursor on blank, the rows under it too.</summary>
    private const string EraseBelow = "\u001B[0J";

    /// <summary>
    /// Back to the left edge and the whole row blank, which is the last one. The two come as one: a carriage return
    /// alone would write over what stands there, and a blank row with the cursor in the middle would leave a gap.
    /// </summary>
    private const string EraseRow = $"\r{EraseBelow}";

    /// <summary>What every terminal knows: back to normal, reversed, red, green, yellow, cyan and grey.</summary>
    private static readonly string[] Sixteen =
        [Normal, "\u001B[7m", "\u001B[31m", "\u001B[32m", "\u001B[33m", "\u001B[36m", "\u001B[90m"];

    /// <summary>
    /// What one with more colours knows beside those: a violet letter, a violet ground, a white ground, white on
    /// violet, violet on white, and the terminal's own cyan by its number.
    /// </summary>
    private static readonly string[] TrueColours =
    [
        "\u001B[38;2;107;77;255m", "\u001B[48;2;107;77;255m", "\u001B[48;2;255;255;255m",
        "\u001B[38;2;255;255;255;48;2;107;77;255m", "\u001B[38;2;107;77;255;48;2;255;255;255m", "\u001B[38;5;6m"
    ];

    /// <summary>One row up, two rows up and so on, each in its place.</summary>
    private static readonly string[] RowsUp =
        [.. Enumerable.Range(1, 99).Select(rows => string.Create(CultureInfo.InvariantCulture, $"\u001B[{rows}A"))];

    /// <summary>Every code it knows.</summary>
    private readonly string[] _known =
    [
        .. Sixteen, .. showsTrueColour ? TrueColours : [], .. erasesRows ? [EraseRow] : Array.Empty<string>(),
        .. movesCursor ? [EraseBelow, .. RowsUp] : Array.Empty<string>()
    ];

    /// <summary>The rows: each letter, and the colour it was written in.</summary>
    private readonly List<List<(string Letter, string Colour)>> _rows = [[]];

    /// <summary>The rows it broke itself, because they were full, and which go on in the next.</summary>
    private readonly HashSet<List<(string Letter, string Colour)>> _broken = [];

    /// <summary>The row it writes on, and how many of that row's letters stand before the cursor.</summary>
    private (int Row, int Letters) _cursor;

    /// <summary>The code of the colour it writes in now; none when it is back to normal.</summary>
    private string _colour = "";

    /// <summary>What it was sent and doesn't know, written so it shows.</summary>
    private readonly List<string> _unknown = [];

    /// <summary>What was noted, and the rows as they were then.</summary>
    private readonly List<Moment> _moments = [];

    /// <summary>What came in and isn't whole yet: a code, a picture's first half or a carriage return.</summary>
    private string _unfinished = "";

    /// <summary>It writes in a colour now, so what a person types would show in it too.</summary>
    public bool IsColoured => _colour.Length > 0;

    /// <summary>Raised as each character comes in.</summary>
    public event Action? Writing;

    /// <inheritdoc/>
    public override Encoding Encoding => Encoding.UTF8;

    /// <summary>What it was sent and doesn't know, and what never became whole.</summary>
    public IReadOnlyList<string> UnknownCodes => _unfinished.Length > 0 ? [.. _unknown, Name(_unfinished)] : _unknown;

    /// <summary>The rows on the screen, which nobody can read once it was sent a code it doesn't know.</summary>
    public IReadOnlyList<string> ReadRows() => [.. ReadLetters().Select(TextOf)];

    /// <summary>The same rows, with a bar where the cursor stands.</summary>
    public IReadOnlyList<string> ReadRowsWithCursor()
    {
        string[] rows = [.. ReadRows()];
        int before = TextOf(Current.Take(_cursor.Letters)).Length;
        rows[_cursor.Row] = rows[_cursor.Row].Insert(before, "|");
        return rows;
    }

    /// <summary>The same rows letter by letter, each with its colour's code, or none in the terminal's own.</summary>
    public IReadOnlyList<IReadOnlyList<(string Letter, string Colour)>> ReadLetters() => UnknownCodes.Count > 0
        ? throw new InvalidOperationException($"The terminal was sent {string.Join(", ", UnknownCodes)}")
        : [.. _rows.Select(row => row.ToArray())];

    /// <summary>Everything noted, in order, each with what stood on the screen by then.</summary>
    public IReadOnlyList<Moment> Moments => _moments;

    /// <summary>The row it writes on.</summary>
    private List<(string Letter, string Colour)> Current => _rows[_cursor.Row];

    /// <summary>Notes that something else happens now, such as a line being read.</summary>
    public void Note(string what) => _moments.Add(new Moment(what, ReadRows()));

    /// <summary>Shows a key a person typed, where the chat stopped writing. Their Enter ends the row.</summary>
    public void Echo(char key) => Read(key);

    /// <summary>
    /// A person makes the window this wide. The rows it broke itself are put together and broken anew, with the cursor
    /// behind the same letter, as terminals do that keep a line whole.
    /// </summary>
    public void Resize(int cells)
    {
        List<List<(string Letter, string Colour)>> lines = [[]];
        (int Line, int Letters) cursor = (0, 0);
        for (int at = 0; at < _rows.Count; at++)
        {
            if (at == _cursor.Row) cursor = (lines.Count - 1, lines[^1].Count + _cursor.Letters);
            lines[^1].AddRange(_rows[at]);
            if (!_broken.Contains(_rows[at]) && at < _rows.Count - 1) lines.Add([]);
        }

        width = cells;
        _rows.Clear();
        _broken.Clear();
        for (int line = 0; line < lines.Count; line++) Break(lines[line], line == cursor.Line ? cursor.Letters : null);
    }

    /// <summary>Puts a line in rows of its own, and the cursor in it when it stands before this letter.</summary>
    private void Break(List<(string Letter, string Colour)> line, int? cursor)
    {
        _rows.Add([]);
        for (int at = 0; at < line.Count; at++)
        {
            if (CountCells(TextOf(_rows[^1])) + CountCells(line[at].Letter) > width)
            {
                _broken.Add(_rows[^1]);
                _rows.Add([]);
            }

            if (at == cursor) _cursor = (_rows.Count - 1, _rows[^1].Count);
            _rows[^1].Add(line[at]);
        }

        if (line.Count == cursor) _cursor = (_rows.Count - 1, _rows[^1].Count);
    }

    /// <summary>How many cells wide a text is.</summary>
    public static int CountCells(string text) => text.EnumerateRunes().Sum(CountCells);

    /// <inheritdoc/>
    public override void Write(char value)
    {
        Writing?.Invoke();
        string held = _unfinished;
        _unfinished = "";
        switch (held)
        {
            case "":
                Read(value);
                break;
            case "\r" when value is '\n':
                StartRow();
                break;
            case "\r" when value is Escape && erasesRows:
            case [Escape, ..] or ['\r', Escape, ..]:
                ReadCode($"{held}{value}");
                break;
            case [var first] when char.IsSurrogatePair(first, value):
                Put(new Rune(first, value));
                break;
            default:
                // Half of something, and this isn't its other half.
                _unknown.Add(Name(held));
                Read(value);
                break;
        }
    }

    /// <summary>Takes the first character of something: a letter, a line break, or what needs more after it.</summary>
    private void Read(char value)
    {
        switch (value)
        {
            case '\r' when movesCursor:
                _cursor.Letters = 0;
                break;
            case Escape or '\r' or (>= '\uD800' and <= '\uDBFF'):
                _unfinished = value.ToString();
                break;
            case '\n':
                StartRow();
                break;
            case '\t':
                Tab();
                break;
            case var letter when Drives(letter) || char.IsLowSurrogate(letter):
                _unknown.Add(Name(letter.ToString()));
                break;
            default:
                Put(new Rune(value));
                break;
        }
    }

    /// <summary>A known code is done, the start of one waits for the rest, and anything else is unknown.</summary>
    private void ReadCode(string code)
    {
        if (_known.Contains(code)) Obey(code);
        else if (_known.Any(known => known.StartsWith(code, StringComparison.Ordinal))) _unfinished = code;
        else _unknown.Add(Name(code));
    }

    /// <summary>Does what a code it knows asks.</summary>
    private void Obey(string code)
    {
        switch (code)
        {
            case EraseRow:
                Current.Clear();
                _cursor.Letters = 0;
                break;
            case EraseBelow:
                Current.RemoveRange(_cursor.Letters, Current.Count - _cursor.Letters);
                _broken.Remove(Current);
                _rows.RemoveRange(_cursor.Row + 1, _rows.Count - _cursor.Row - 1);
                break;
            case [.., 'A']:
                GoUp(code);
                break;
            default:
                _colour = code == Normal ? "" : code;
                break;
        }
    }

    /// <summary>
    /// Goes this many rows up, from the left edge alone and never past the first row. A real terminal would do it, and
    /// end up where the chat didn't mean to be.
    /// </summary>
    private void GoUp(string code)
    {
        int rows = Array.IndexOf(RowsUp, code) + 1;
        if (_cursor.Letters > 0 || rows > _cursor.Row) _unknown.Add(Name(code));
        else _cursor.Row -= rows;
    }

    /// <summary>Goes to the start of the next row, which is a new one under the last.</summary>
    private void StartRow()
    {
        _cursor = (_cursor.Row + 1, 0);
        if (_cursor.Row == _rows.Count) _rows.Add([]);
    }

    /// <summary>Puts a letter on the row, or on the next one when it doesn't fit.</summary>
    private void Put(Rune letter)
    {
        if (CountCells(TextOf(Current.Take(_cursor.Letters))) + CountCells(letter) > width)
        {
            _broken.Add(Current);
            StartRow();
        }

        Place(letter.ToString());
    }

    /// <summary>
    /// Writes the letter at the cursor. One over a letter of another width is unknown, since what a terminal makes of
    /// half a letter isn't the same everywhere.
    /// </summary>
    private void Place(string letter)
    {
        int at = _cursor.Letters++;
        if (at == Current.Count) Current.Add((letter, _colour));
        else if (CountCells(Current[at].Letter) == CountCells(letter)) Current[at] = (letter, _colour);
        else _unknown.Add($"{Name(letter)} over {Name(Current[at].Letter)}");
    }

    /// <summary>Moves to the next tab stop, or to the row's end.</summary>
    private void Tab()
    {
        int column = CountCells(TextOf(Current.Take(_cursor.Letters)));
        for (int left = Math.Min(TabStop - column % TabStop, width - column); left > 0; left--) Place(" ");
    }

    /// <summary>What a row says, whatever its colours.</summary>
    private static string TextOf(IEnumerable<(string Letter, string Colour)> row) =>
        string.Concat(row.Select(letter => letter.Letter));

    /// <summary>
    /// A control character, a line or paragraph separator, or one that turns the reading order around. A real terminal
    /// may obey any of them.
    /// </summary>
    private static bool Drives(char letter) =>
        char.IsControl(letter) || letter is (>= '\u2028' and <= '\u202E') or (>= '\u2066' and <= '\u2069');

    /// <summary>
    /// How many cells one letter takes: none for a mark that joins the letter before it, two for the letters of China,
    /// Japan and Korea and for pictures, and one for the rest.
    /// </summary>
    private static int CountCells(Rune letter) => letter.Value switch
    {
        _ when Rune.GetUnicodeCategory(letter) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark
            or UnicodeCategory.Format => 0,
        (>= 0x1100 and <= 0x115F) or (>= 0x2E80 and <= 0xA4CF) or (>= 0xAC00 and <= 0xD7A3) => 2,
        (>= 0xF900 and <= 0xFAFF) or (>= 0xFE30 and <= 0xFE6F) or (>= 0xFF00 and <= 0xFF60) => 2,
        (>= 0xFFE0 and <= 0xFFE6) or (>= 0x1F300 and <= 0x1F64F) or (>= 0x1F680 and <= 0x1F9FF) => 2,
        >= 0x20000 and <= 0x3FFFD => 2,
        _ => 1
    };

    /// <summary>What was sent, each character in it that doesn't show as its code.</summary>
    private static string Name(string sent) => string.Concat(sent.Select(letter =>
        letter is > ' ' and <= '~'
            ? letter.ToString()
            : string.Create(CultureInfo.InvariantCulture, $"\\u{(int)letter:X4}")));
}
