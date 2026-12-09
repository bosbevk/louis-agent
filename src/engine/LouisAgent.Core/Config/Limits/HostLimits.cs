using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Settings;
using LouisAgent.Core.Config.Messages;
using LouisAgent.Core.Config.Messages.Holes.Limits;
// The data annotations' Range, the one the options validator reads.
using SettingRange = System.ComponentModel.DataAnnotations.RangeAttribute;

namespace LouisAgent.Core.Config.Limits;

/// <summary>How long the host's own work may take, and how many engines it keeps.</summary>
public sealed class HostLimits
{
    /// <summary>How long a skill's script may run before it is stopped.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan SkillScriptTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>The engines the host keeps built, one for each set of toolsets, the least used dropped first.</summary>
    [SettingRange(1, int.MaxValue)]
    public int Engines { get; set; } = 16;

    /// <summary>How long a console host waits for its work to finish when it is asked to stop.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan ShutdownTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long fetching the price table may take before the file is used.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan PricesUrlTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>How long fetching the exchange rates may take before the file is used.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan RatesUrlTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long an audit write, or recovery at start, waits for another writer to let go of the record's folder
    /// before it is refused.
    /// </summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan AuditLockTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How many UTC audit months to keep, including the current month. Zero disables deletion.</summary>
    [SettingRange(0, 1200)]
    public int AuditRetentionMonths { get; set; }

    /// <summary>
    /// The most characters of a value the audit record may keep readable; a host may lower it, never raise it, since
    /// the value is the model's text before any tool checked it.
    /// </summary>
    [SettingRange(FewestAuditReadableCharacters, MostAuditReadableCharacters)]
    public int AuditReadableCharacters { get; set; } = MostAuditReadableCharacters;

    /// <summary>The fewest readable characters a host may set the audit's cap to.</summary>
    public const int FewestAuditReadableCharacters = 1;

    /// <summary>The most readable characters a host may let the audit record keep of one value.</summary>
    public const int MostAuditReadableCharacters = 256;

    /// <summary>
    /// Refuses a readable cap out of its range, for limits made in code as much as for limits bound from settings,
    /// since the cap is a ceiling on what the audit keeps of a person's words.
    /// </summary>
    public void CheckAuditReadableCharacters()
    {
        if (AuditReadableCharacters is >= FewestAuditReadableCharacters and <= MostAuditReadableCharacters) return;
        var range = new AuditReadableCharactersOutOfRangeHoles(FewestAuditReadableCharacters,
            MostAuditReadableCharacters);
        throw new InvalidOperationException(
            MessageText.Format(ConfigErrorMessage.AuditReadableCharactersOutOfRange, range));
    }

    /// <summary>How long the host waits for its traces to be sent when it ends.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan TelemetryFlushWait { get; set; } = TimeSpan.FromSeconds(3);
}
