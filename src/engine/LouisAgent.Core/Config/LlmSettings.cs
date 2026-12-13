using LouisAgent.Core.Config.Models;

namespace LouisAgent.Core.Config;

/// <summary>
/// The models this host may run, the <c>Llm</c> section of its configuration: every profile by its name, and the one
/// the host runs itself. A chat may name any of them.
/// </summary>
public sealed class LlmSettings
{
    /// <summary>The profile the host runs; with none named, the model's defaults.</summary>
    public string Profile { get; set; } = "";

    /// <summary>Every model this host may run, by its profile's name, such as <c>ollama-triage</c>.</summary>
    public Dictionary<string, LlmOptions> Profiles { get; set; } = [];

    /// <summary>The model the host runs: the profile named, or the defaults when none is.</summary>
    public LlmOptions HostProfile() => Profile.Length == 0 ? new LlmOptions() : Profiles[Profile];

    /// <summary>The pairs a session may name on this host, one for each profile.</summary>
    public ModelPairs Pairs() => ModelPairs.From(this);
}
