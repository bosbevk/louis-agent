using LouisAgent.Abstractions.Settings;
// The data annotations' Range, the one the options validator reads.
using SettingRange = System.ComponentModel.DataAnnotations.RangeAttribute;

namespace LouisAgent.Core.Config.Limits;

/// <summary>
/// How far asking another agent may go: how deep, how many in a turn, how long each may take, how big a
/// sub-session's prompt may grow, and how much of an agent's work one read gives back. Where a tool's description
/// tells the model a limit, the description is filled from these, so it says the host's own number.
/// </summary>
public sealed class DelegationLimits
{
    /// <summary>The deepest a host may let an ask go.</summary>
    private const int DeepestAllowed = 32;

    /// <summary>The largest prompt budget a host may set, in tokens.</summary>
    private const int LargestPromptBudget = 10_000_000;

    /// <summary>
    /// The deepest an agent may be asked, 0 being the agent a person talks to: room for a voice, three agents asked
    /// below it, and a lookup agent under the last. It stops a chain of asks going on and on.
    /// </summary>
    [SettingRange(0, DeepestAllowed)]
    public int MaxDepth { get; set; } = 4;

    /// <summary>
    /// The most tokens a sub-session's prompt should reach: when the next request would pass it, the asked agent
    /// answers from what it has. Below Claude Haiku 5.5's long-prompt threshold (100k in config/prices.json), so the
    /// request it forces still has room for the last round's results under the price step. 0 turns it off.
    /// </summary>
    [SettingRange(0, LargestPromptBudget)]
    public int SubSessionPromptBudget { get; set; } = 80_000;

    /// <summary>The other agents one turn may ask.</summary>
    [SettingRange(1, int.MaxValue)]
    public int AsksPerTurn { get; set; } = 3;

    /// <summary>The lookup agents one turn may hand work to.</summary>
    [SettingRange(1, int.MaxValue)]
    public int LookupsPerTurn { get; set; } = 16;

    /// <summary>How long a lookup agent may take before its asker goes on without it.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan LookupTimeout { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>The sub-sessions a chat may keep open at once.</summary>
    [SettingRange(1, int.MaxValue)]
    public int OpenSubSessions { get; set; } = 3;

    /// <summary>How long an agent on another instance may take to answer.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan PeerTimeout { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>How long reading an asked agent's work from another instance may take.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan PeerWorkTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>The most of an asked agent's work one read hands back, the latest part kept, in characters.</summary>
    [SettingRange(1, int.MaxValue)]
    public int ReadAgentWorkCharacters { get; set; } = 12_000;

    /// <summary>
    /// The most one step of a sequence is sent, in characters: a quarter of the sub-session budget at about 2.5
    /// characters a token, and as much as any tool result may hold before it is summarised.
    /// </summary>
    [SettingRange(1, int.MaxValue)]
    public int SequenceStepInputCharacters { get; set; } = 50_000;
}
