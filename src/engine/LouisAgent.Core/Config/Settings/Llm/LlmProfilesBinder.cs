using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Config.Settings.Llm;

/// <summary>
/// Reads each profile of <c>Llm:Profiles</c> a second time on its own, so a value that can't be read stops the host
/// naming its key. The binder drops a profile it fails on without a word when it binds a map of them.
/// </summary>
internal sealed class LlmProfilesBinder(IConfiguration configuration) : IConfigureOptions<LlmSettings>
{
    /// <summary>Replaces the profiles the binder bound with the ones read one by one, each whole or refused.</summary>
    public void Configure(LlmSettings options) =>
        options.Profiles = configuration.GetSection($"{CoreSettingsBinding.LlmSection}:Profiles").GetChildren()
            .ToDictionary(profile => profile.Key, profile => profile.Get<LlmOptions>() ?? new LlmOptions());
}
