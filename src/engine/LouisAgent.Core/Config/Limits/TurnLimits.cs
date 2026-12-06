// The data annotations' Range, the one the options validator reads.
using SettingRange = System.ComponentModel.DataAnnotations.RangeAttribute;

namespace LouisAgent.Core.Config.Limits;

/// <summary>
/// How far one turn may go: its rounds of tools, its answer's length, and the tool results it keeps whole.
/// </summary>
public sealed class TurnLimits
{
    /// <summary>The rounds of tool calls one request may make before the model must answer.</summary>
    [SettingRange(1, int.MaxValue)]
    public int ToolRounds { get; set; } = 10;

    /// <summary>The most tokens the model may write in one answer.</summary>
    [SettingRange(1, int.MaxValue)]
    public int OutputTokens { get; set; } = 16_000;

    /// <summary>How many times an answer cut off by its length is asked to carry on.</summary>
    [SettingRange(1, int.MaxValue)]
    public int CutOffContinuations { get; set; } = 3;

    /// <summary>
    /// How many times an answer that still owes its identity's ending tool is asked for it before the turn fails.
    /// </summary>
    [SettingRange(1, int.MaxValue)]
    public int EndingAsks { get; set; } = 2;

    /// <summary>A tool's result longer than this many characters reaches the model as a summary.</summary>
    [SettingRange(1, int.MaxValue)]
    public int ToolResultCharacters { get; set; } = 50_000;

    /// <summary>The most of a long result the summary is written from, in characters.</summary>
    [SettingRange(1, int.MaxValue)]
    public int SummaryInputCharacters { get; set; } = 200_000;
}
