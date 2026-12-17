using System.Globalization;
using System.Text;

namespace LouisAgent.Core.Mcp.Messages;

/// <summary>
/// Which characters a reader sees nothing of, or that change how the ones around them show. Words can be hidden in
/// them, so a person is shown their numbers instead.
/// </summary>
/// <seealso href="https://www.unicode.org/reports/tr44/#Default_Ignorable_Code_Point">Unicode: Default_Ignorable_Code_Point</seealso>
internal static class UnseenCharacter
{
    /// <summary>Whether this is one.</summary>
    public static bool Is(Rune letter) => IsOfAnUnseenKind(letter) || IsUnseenAmongOthers(letter.Value);

    /// <summary>Whether its whole kind shows nothing: a terminal's escape, a mark that turns the direction.</summary>
    private static bool IsOfAnUnseenKind(Rune letter) => Rune.GetUnicodeCategory(letter) is UnicodeCategory.Control
        or UnicodeCategory.Format or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned;

    /// <summary>
    /// Whether Unicode lists it as one to show nothing of, though .NET counts it among letters and marks that do show.
    /// The blank of braille isn't on that list, and looks like a space.
    /// </summary>
    private static bool IsUnseenAmongOthers(int code) => code is
        0x034F // the mark that joins others
        or 0x115F or 0x1160 or 0x3164 or 0xFFA0 // Hangul's fillers
        or 0x17B4 or 0x17B5 // two vowels of Khmer
        or (>= 0x180B and <= 0x180D) or 0x180F // Mongolian's variation selectors
        or 0x2800 // the blank of braille
        or (>= 0xFE00 and <= 0xFE0F) or (>= 0xE0100 and <= 0xE01EF); // every other variation selector
}
