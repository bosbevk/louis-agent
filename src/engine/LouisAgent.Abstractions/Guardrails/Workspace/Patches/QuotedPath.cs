using System.Text;

namespace LouisAgent.Abstractions.Guardrails.Workspace.Patches;

/// <summary>
/// A path as git quotes one with unusual characters in it: between double quotes, each such character escaped the way
/// C does, a byte as three octal digits.
/// </summary>
/// <seealso href="https://git-scm.com/docs/git-config#Documentation/git-config.txt-corequotePath">Git: core.quotePath</seealso>
internal static class QuotedPath
{
    /// <summary>What opens and closes a quoted path.</summary>
    public const char Quote = '"';

    /// <summary>What starts an escape.</summary>
    private const char Escape = '\\';

    /// <summary>How many digits a byte's octal number has.</summary>
    private const int OctalDigits = 3;

    /// <summary>
    /// Reads the quoted path a text starts with, and what comes after its closing quote. A quote that never closes, or
    /// an escape git doesn't write, is no path.
    /// </summary>
    public static bool TryRead(string text, out string path, out string rest)
    {
        path = rest = "";
        if (!text.StartsWith(Quote)) return false;

        // As bytes, since git escapes each byte of a letter such as ü by itself.
        var bytes = new List<byte>();
        int at = 1;
        while (at < text.Length && text[at] != Quote)
        {
            int length = LengthOfNext(text, at);
            if (!TryDecode(text.AsSpan(at, Math.Min(length, text.Length - at)), bytes)) return false;
            at += length;
        }

        if (at >= text.Length) return false;
        path = Encoding.UTF8.GetString(bytes.ToArray());
        rest = text[(at + 1)..];
        return true;
    }

    /// <summary>How many characters the next piece takes: an escape whole, or everything up to one.</summary>
    private static int LengthOfNext(string text, int at)
    {
        if (text[at] != Escape)
        {
            int plain = text.AsSpan(at).IndexOfAny(Quote, Escape);
            return plain < 0 ? text.Length - at : plain;
        }

        bool isByte = at + 1 < text.Length && char.IsAsciiDigit(text[at + 1]);
        return isByte ? 1 + OctalDigits : 2;
    }

    /// <summary>Adds the bytes one piece stands for, unless it is an escape git doesn't write.</summary>
    private static bool TryDecode(ReadOnlySpan<char> piece, List<byte> bytes)
    {
        if (piece[0] != Escape)
        {
            bytes.AddRange(Encoding.UTF8.GetBytes(piece.ToString()));
            return true;
        }

        int value = piece.Length == 1 + OctalDigits ? Octal(piece[1..]) : Control(piece[1..]);
        if (value is < byte.MinValue or > byte.MaxValue) return false;

        bytes.Add((byte)value);
        return true;
    }

    /// <summary>The number three octal digits spell, or less than nothing when one is no octal digit.</summary>
    private static int Octal(ReadOnlySpan<char> digits)
    {
        int value = 0;
        foreach (char digit in digits)
        {
            if (digit is < '0' or > '7') return -1;
            value = value * 8 + (digit - '0');
        }

        return value;
    }

    /// <summary>What C's one-letter escape stands for, or less than nothing for a letter it hasn't got.</summary>
    private static int Control(ReadOnlySpan<char> letter) => letter switch
    {
        "a" => '\a',
        "b" => '\b',
        "t" => '\t',
        "n" => '\n',
        "v" => '\v',
        "f" => '\f',
        "r" => '\r',
        "\"" => Quote,
        "\\" => Escape,
        _ => -1
    };
}
