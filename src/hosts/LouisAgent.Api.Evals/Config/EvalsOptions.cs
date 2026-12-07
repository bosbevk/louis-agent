using LouisAgent.Abstractions.Settings;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Evals.Messages;
using LouisAgent.Api.Evals.Messages.Holes;
using LouisAgent.Core.Config;
// The data annotations' Range, the one the options validator reads.
using SettingRange = System.ComponentModel.DataAnnotations.RangeAttribute;

namespace LouisAgent.Api.Evals.Config;

/// <summary>
/// The evals' settings, the host's <c>Evals</c> section: the folder a run is kept in, the judge's model, and how long
/// the agent may take over one turn. The evals ask the agent at the program's own address with the API's own key, so
/// neither is a setting of theirs.
/// </summary>
/// <remarks>
/// The options pattern: bound from the host's configuration and checked as it starts, each part owning its own
/// settings, so the evals' folder can move without the site's.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
public sealed class EvalsOptions
{
    /// <summary>The section the settings are read from.</summary>
    public const string Section = "Evals";

    /// <summary>The setting a run's folder comes from, named when it isn't set.</summary>
    public const string DataFolderSetting = $"{Section}:{nameof(DataFolder)}";

    /// <summary>The folder the runs are kept under, in <c>evals/runs</c>; unset, a run can't be kept.</summary>
    public string? DataFolder
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>The setting the judge's profile comes from, named when it isn't one the host lists.</summary>
    public const string JudgeProfileSetting = $"{Section}:{nameof(JudgeProfile)}";

    /// <summary>
    /// The profile in <c>Llm:Profiles</c> the judge runs on, so every run is judged alike whatever the agent runs on;
    /// unset, the host's own.
    /// </summary>
    public string? JudgeProfile
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>The judge's model, on the judge's profile; unset, that profile's own model.</summary>
    public string? JudgeModel
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// How hard the judge thinks (low, medium, high or off), whatever the agent's profile says; unset, its provider's
    /// default.
    /// </summary>
    public string? JudgeThinking
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// How long the agent may take over a turn before its answer starts: 10 minutes, as a slow turn needs.
    /// </summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan TurnTime { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>The folder a run is kept in, under the data folder; none without one.</summary>
    public string? RunsFolder => DataFolder is null ? null : Path.Combine(DataFolder, "evals", "runs");

    /// <summary>
    /// The judge's LLM: its profile's provider and keys, or the host's own when none is named, on the judge's model and
    /// thinking when they are. A profile the host doesn't list is refused, naming the setting.
    /// </summary>
    public LlmOptions JudgeLlm(LlmSettings llm)
    {
        var profile = JudgeProfile is null ? llm.HostProfile() : Listed(JudgeProfile, llm);
        return new LlmOptions
        {
            Provider = profile.Provider,
            Model = JudgeModel ?? profile.Model,
            Thinking = JudgeThinking,
            Endpoint = profile.Endpoint,
            ApiKey = profile.ApiKey,
            WorkspaceId = profile.WorkspaceId
        };
    }

    /// <summary>The profile the host lists by this name.</summary>
    private static LlmOptions Listed(string name, LlmSettings llm)
    {
        if (llm.Profiles.TryGetValue(name, out var profile)) return profile;

        string available = llm.Profiles.Count == 0 ? "none" : string.Join(", ", llm.Profiles.Keys);
        var unknown = new JudgeProfileUnknownHoles(JudgeProfileSetting, name, available);
        throw new InvalidOperationException(MessageText.Format(EvalsApiMessage.JudgeProfileUnknown, unknown));
    }
}
