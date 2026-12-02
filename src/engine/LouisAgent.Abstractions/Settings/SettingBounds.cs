namespace LouisAgent.Abstractions.Settings;

/// <summary>
/// The ends of a setting's range, written as the text a range check reads, so a limit says what its bound means
/// instead of a number to work out. Every options type's ranges name them.
/// </summary>
public static class SettingBounds
{
    /// <summary>The shortest wait a setting takes: one second.</summary>
    public const string OneSecond = "00:00:01";

    /// <summary>The longest most waits may be: one day.</summary>
    public const string OneDay = "1.00:00:00";

    /// <summary>The longest time there is, for a lifetime that may be as long as the host likes.</summary>
    public const string LongestTime = "10675199.02:48:05.4775807";

    /// <summary>The fewest bytes a size may be: one.</summary>
    public const string OneByte = "1";

    /// <summary>The most bytes there are, for a size that may be as large as the host likes.</summary>
    public const string MostBytes = "9223372036854775807";
}
