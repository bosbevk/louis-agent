using System.Globalization;

namespace LouisAgent.Cli.Screens.Rich.Typing;

/// <summary>
/// The line a person is typing, changed by each key they press. A letter with its marks, or an emoji, is stepped over
/// and taken away whole, however many keys it came in.
/// </summary>
internal sealed class TypedLine
{
    /// <summary>The signs a word ends at, the same as when Windows itself reads a line.</summary>
    private const string Signs = @"\+!:=/.<>;|&";

    /// <summary>The character of Ctrl+D, which ends the input on an empty line.</summary>
    private const char CtrlD = '\u0004';

    /// <summary>
    /// The character of Ctrl+Z. It only gets here on Windows, since anywhere else the shell takes the key.
    /// </summary>
    private const char CtrlZ = '\u001A';

    /// <summary>The first half of an emoji whose second half is still to come.</summary>
    private char? _firstHalf;

    /// <summary>How many messages back Up has gone; none while the person's own text stands here.</summary>
    private int _stepsBack;

    /// <summary>What they had typed when they first pressed Up.</summary>
    private string _draft = string.Empty;

    /// <summary>Ctrl+Z was just pressed on an empty line, so an Enter right after it ends the input.</summary>
    private bool _endsAtEnter;

    /// <summary>
    /// The messages Up and Down bring back, where this line is kept too once it is finished. The answer to a question
    /// is given none, so it is never kept.
    /// </summary>
    public LineHistory? History { get; init; }

    /// <summary>What is typed so far.</summary>
    public string Text { get; private set; } = string.Empty;

    /// <summary>Where the next letter goes: how many characters of the text stand before it.</summary>
    public int Cursor { get; private set; }

    /// <summary>Enter was pressed, so the text is what they say.</summary>
    public bool IsFinished { get; private set; }

    /// <summary>
    /// They said that no line comes any more, with Ctrl+D on an empty line or with Ctrl+Z and Enter on one.
    /// </summary>
    public bool IsEndOfInput { get; private set; }

    /// <summary>Does what the key asks. One that means nothing here changes nothing.</summary>
    public void Press(ConsoleKeyInfo key)
    {
        bool endsAtEnter = _endsAtEnter;
        _endsAtEnter = false;
        // The character says what was typed, since a pasted one comes with whatever key the terminal made up for it.
        if (key.KeyChar is '\t' || !char.IsControl(key.KeyChar))
        {
            Insert(key.KeyChar);
            return;
        }

        _firstHalf = null;
        Edit(key);
        IsEndOfInput |= IsFinished && endsAtEnter;
    }

    /// <summary>
    /// Puts the character in at the cursor. Half an emoji waits for its other half, and is dropped when that never
    /// comes.
    /// </summary>
    private void Insert(char typed)
    {
        char? firstHalf = _firstHalf;
        _firstHalf = char.IsHighSurrogate(typed) ? typed : null;
        if (_firstHalf is not null || (char.IsLowSurrogate(typed) && firstHalf is null)) return;

        string letter = char.IsLowSurrogate(typed) ? $"{firstHalf}{typed}" : $"{typed}";
        Text = Text.Insert(Cursor, letter);
        Cursor += letter.Length;
    }

    /// <summary>Moves, takes away, brings back or finishes, as the key says.</summary>
    private void Edit(ConsoleKeyInfo key)
    {
        bool isCtrlHeld = key.Modifiers.HasFlag(ConsoleModifiers.Control);
        switch (key)
        {
            // A pasted line break or escape can come as another key with that character.
            case { Key: ConsoleKey.Enter } or { KeyChar: '\r' or '\n' }:
                Finish();
                break;
            case { KeyChar: CtrlD } when Text.Length is 0:
                IsEndOfInput = IsFinished = true;
                break;
            case { KeyChar: CtrlZ }:
                _endsAtEnter = Text.Length is 0;
                break;
            case { Key: ConsoleKey.Escape } or { KeyChar: '\e' }:
                Replace(string.Empty);
                break;
            case { Key: ConsoleKey.Backspace }:
                Remove(isCtrlHeld ? FindWordBefore() : FindLetterBefore(), Cursor);
                break;
            case { Key: ConsoleKey.Delete }:
                Remove(Cursor, FindLetterAfter());
                break;
            case { Key: ConsoleKey.LeftArrow }:
                Cursor = isCtrlHeld ? FindWordBefore() : FindLetterBefore();
                break;
            case { Key: ConsoleKey.RightArrow }:
                Cursor = isCtrlHeld ? FindWordAfter() : FindLetterAfter();
                break;
            case { Key: ConsoleKey.Home } when isCtrlHeld:
                Remove(0, Cursor);
                break;
            case { Key: ConsoleKey.Home }:
                Cursor = 0;
                break;
            case { Key: ConsoleKey.End } when isCtrlHeld:
                Remove(Cursor, Text.Length);
                break;
            case { Key: ConsoleKey.End }:
                Cursor = Text.Length;
                break;
            case { Key: ConsoleKey.UpArrow }:
                ShowOlder();
                break;
            case { Key: ConsoleKey.DownArrow }:
                ShowNewer();
                break;
        }
    }

    /// <summary>The line is what they say, and a message is kept for the next lines.</summary>
    private void Finish()
    {
        IsFinished = true;
        History?.Keep(Text);
    }

    /// <summary>Brings back the message before the one that stands here, and keeps what they had typed.</summary>
    private void ShowOlder()
    {
        if (History?.Find(_stepsBack + 1) is not { } older) return;

        if (_stepsBack is 0) _draft = Text;
        _stepsBack++;
        Replace(older);
    }

    /// <summary>Brings back the message after the one that stands here, and in the end what they had typed.</summary>
    private void ShowNewer()
    {
        if (_stepsBack is 0) return;

        _stepsBack--;
        Replace(History?.Find(_stepsBack) ?? _draft);
    }

    /// <summary>Another text stands here, with the cursor at its end.</summary>
    private void Replace(string text)
    {
        Text = text;
        Cursor = text.Length;
    }

    /// <summary>Takes away what stands between the two places, and leaves the cursor there.</summary>
    private void Remove(int start, int end)
    {
        Text = Text.Remove(start, end - start);
        Cursor = start;
    }

    /// <summary>Where the letter before the cursor starts, or the start of the line.</summary>
    private int FindLetterBefore() =>
        StringInfo.ParseCombiningCharacters(Text).LastOrDefault(start => start < Cursor);

    /// <summary>Where the letter after the cursor starts, or the end of the line.</summary>
    private int FindLetterAfter() =>
        StringInfo.ParseCombiningCharacters(Text).FirstOrDefault(start => start > Cursor, Text.Length);

    /// <summary>Where the word before the cursor starts, over the spaces after it, or the start of the line.</summary>
    private int FindWordBefore()
    {
        // From the cursor back, so the word's start is the last of its letters.
        int[] letters = [.. StringInfo.ParseCombiningCharacters(Text).Where(start => start < Cursor).Reverse()];
        int[] word = [.. letters.SkipWhile(start => FindKind(start) is LetterKind.Space)];
        return word.TakeWhile(start => FindKind(start) == FindKind(word[0])).LastOrDefault();
    }

    /// <summary>Where the next word starts, over the spaces before it, or the end of the line.</summary>
    private int FindWordAfter()
    {
        int[] letters = [.. StringInfo.ParseCombiningCharacters(Text).Where(start => start >= Cursor)];
        return letters.SkipWhile(start => FindKind(start) == FindKind(letters[0]))
            .SkipWhile(start => FindKind(start) is LetterKind.Space).FirstOrDefault(Text.Length);
    }

    /// <summary>What the letter that starts here is to a word.</summary>
    private LetterKind FindKind(int start) => Text[start] switch
    {
        ' ' => LetterKind.Space,
        var letter when Signs.Contains(letter) => LetterKind.Sign,
        _ => LetterKind.OfAWord
    };

    /// <summary>What a letter is to the words around it. Signs beside each other are a word of their own.</summary>
    private enum LetterKind
    {
        /// <summary>It is part of a word.</summary>
        OfAWord,

        /// <summary>It ends the word before it.</summary>
        Sign,

        /// <summary>It stands between two words.</summary>
        Space
    }
}
