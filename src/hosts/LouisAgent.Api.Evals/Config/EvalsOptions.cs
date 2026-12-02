using LouisAgent.Abstractions.Settings;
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

    /// <summary>The judge's model, on the host's provider; unset, the host's own model.</summary>
    public string? JudgeModel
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

    /// <summary>The judge's LLM: the host's own provider and keys, on the judge's model when one is named.</summary>
    public LlmOptions JudgeLlm(LlmOptions host) => new()
    {
        Provider = host.Provider,
        Model = JudgeModel ?? host.Model,
        Endpoint = host.Endpoint,
        ApiKey = host.ApiKey,
        WorkspaceId = host.WorkspaceId
    };
}
