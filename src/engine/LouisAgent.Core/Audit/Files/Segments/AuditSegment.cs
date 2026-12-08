using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace LouisAgent.Core.Audit.Files.Segments;

/// <summary>
/// One file of the audit record: its month, and its number within the month, the first being 1. Segments are ordered
/// by value, so a .10 comes after a .9 however their names sort as text.
/// </summary>
/// <param name="Year">The UTC year of its month.</param>
/// <param name="Month">Its UTC month, 1 to 12.</param>
/// <param name="Number">Its place in the month, from 1.</param>
public sealed record AuditSegment(int Year, int Month, int Number) : IComparable<AuditSegment>
{
    private const string Prefix = "audit-";
    private const string Extension = ".jsonl";
    private const int YearDigits = 4;
    private const int MonthStart = YearDigits + 1;
    private const int MonthEnd = MonthStart + 2;
    private const int MonthsInAYear = 12;
    private const int First = 1;

    /// <summary>Its file's name: audit-2026-11.jsonl for a month's first, then .2, .3 and on.</summary>
    public string FileName => Number == First
        ? $"{Prefix}{Year:D4}-{Month:D2}{Extension}"
        : $"{Prefix}{Year:D4}-{Month:D2}.{Number}{Extension}";

    /// <summary>The month's segment after this one.</summary>
    public AuditSegment Next => this with { Number = Number + 1 };

    /// <summary>The first segment of the moment's UTC month.</summary>
    public static AuditSegment Of(DateTimeOffset at) => new(at.UtcDateTime.Year, at.UtcDateTime.Month, First);

    /// <summary>Reads a file's name as a segment, or false when it isn't one the writer would give.</summary>
    public static bool TryParse(string fileName, [NotNullWhen(true)] out AuditSegment? segment)
    {
        segment = null;
        if (!fileName.StartsWith(Prefix, StringComparison.Ordinal)) return false;
        if (!fileName.EndsWith(Extension, StringComparison.Ordinal)) return false;

        // What is left is the month, 2026-11, and after it a number from 2, .2, when it isn't the month's first.
        ReadOnlySpan<char> name = fileName.AsSpan(Prefix.Length..^Extension.Length);
        if (name.Length < MonthEnd || name[YearDigits] != '-') return false;
        if (!TryReadDigits(name[..YearDigits], out int year)) return false;
        if (!TryReadDigits(name[MonthStart..MonthEnd], out int month) || month is < First or > MonthsInAYear)
            return false;
        if (!TryReadNumber(name[MonthEnd..], out int number)) return false;

        segment = new AuditSegment(year, month, number);
        return true;
    }

    /// <inheritdoc />
    public int CompareTo(AuditSegment? other) =>
        other is null ? 1 : (Year, Month, Number).CompareTo((other.Year, other.Month, other.Number));

    // Nothing is the month's first; otherwise a dot and a number from 2, written as the writer writes it, with no
    // leading zero.
    private static bool TryReadNumber(ReadOnlySpan<char> text, out int number)
    {
        number = First;
        if (text.IsEmpty) return true;
        if (text[0] != '.') return false;

        ReadOnlySpan<char> digits = text[1..];
        if (!TryReadDigits(digits, out number)) return false;
        return digits[0] != '0' && number > First;
    }

    // Only ASCII digits, and at least one; a sign, a space or another kind of digit is no part of a name.
    private static bool TryReadDigits(ReadOnlySpan<char> text, out int value)
    {
        value = 0;
        if (text.IsEmpty || text.ContainsAnyExceptInRange('0', '9')) return false;

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
