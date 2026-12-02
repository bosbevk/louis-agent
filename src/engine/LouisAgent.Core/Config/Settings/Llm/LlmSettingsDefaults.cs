using LouisAgent.Abstractions.Settings;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Config.Settings.Llm;

/// <summary>
/// What the models' settings work out once they're bound: the profile named trimmed, and in each profile a blank text
/// as none and the provider in lower case, so a profile written <c>Ollama</c> runs as <c>ollama</c>.
/// </summary>
internal sealed class LlmSettingsDefaults : IPostConfigureOptions<LlmSettings>
{
    /// <summary>Finishes the bound settings, so every reader gets the same values.</summary>
    public void PostConfigure(string? name, LlmSettings options)
    {
        options.Profile = SettingText.Given(options.Profile) ?? "";
        foreach (var profile in options.Profiles.Values)
        {
            profile.Provider = profile.Provider.Trim().ToLowerInvariant();
            profile.Endpoint = SettingText.Given(profile.Endpoint);
            profile.ApiKey = SettingText.Given(profile.ApiKey);
            profile.WorkspaceId = SettingText.Given(profile.WorkspaceId);
            profile.Thinking = SettingText.Given(profile.Thinking);
            profile.Cache = SettingText.Given(profile.Cache);
            profile.CacheTtl = SettingText.Given(profile.CacheTtl);
        }
    }
}
