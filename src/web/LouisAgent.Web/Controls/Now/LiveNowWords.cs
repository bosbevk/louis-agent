using System.Globalization;
using LouisAgent.Abstractions.Words;
using LouisAgent.Web.Controls.Now.Parts;

namespace LouisAgent.Web.Controls.Now;

/// <summary>
/// How the live board says when the report was read: the day as the board writes a shipped day, then the time on the
/// 24-hour clock, both in the visitor's own zone and in the page's words.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class LiveNowWords
{
    /// <summary>How the time it was read is written, on the 24-hour clock.</summary>
    private const string TimeFormat = "HH:mm";

    /// <summary>When the report was read, its day and time in the visitor's own zone.</summary>
    public static string SayReadAt(PartWords<LiveNowPart, string> words, DateTimeOffset readAt, TimeZoneInfo zone)
    {
        var there = TimeZoneInfo.ConvertTime(readAt, zone);
        string day = NowWords.FormatDay(DateOnly.FromDateTime(there.DateTime));
        string time = there.ToString(TimeFormat, CultureInfo.InvariantCulture);
        return string.Format(CultureInfo.InvariantCulture, words[LiveNowPart.ReadAt], day, time);
    }
}
