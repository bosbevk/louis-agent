using LouisAgent.Composition.Logging;
using LouisAgent.Composition.Settings;
using LouisAgent.Core.Config.Messages;
using LouisAgent.Core.Config.Messages.Holes.Agent;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Config.Settings.Agent;

/// <summary>
/// What core's settings work out once they're bound: the workspace found when none was given, a blank text as none,
/// names lower-cased, a peer's address ending in a slash, and an empty rates address as no fetch.
/// </summary>
internal sealed class AgentOptionsDefaults : IPostConfigureOptions<AgentOptions>
{
    private static readonly ILogger Log = AgentLogging.For<AgentOptionsDefaults>();

    /// <summary>Finishes the bound settings, so every reader gets the same values.</summary>
    public void PostConfigure(string? name, AgentOptions options)
    {
        options.WorkspaceRoot = Path.GetFullPath(WorkspaceOf(options.WorkspaceRoot));
        options.SkillsDirectory = SettingText.Given(options.SkillsDirectory);
        options.BrowserUserAgent = SettingText.Given(options.BrowserUserAgent);
        options.WebReplay = SettingText.Given(options.WebReplay);
        options.ReplayDirectory = SettingText.Given(options.ReplayDirectory);
        options.LogDirectory = SettingText.Given(options.LogDirectory);
        options.HostTimeZone = SettingText.Given(options.HostTimeZone);
        // Empty is the way to say no fetch at all; not given keeps the default address.
        options.RatesUrl = SettingText.Given(options.RatesUrl);
        options.RolesEnabled = Names(options.RolesEnabled);
        // Each peer given a trailing slash; one that isn't an absolute address is left for the checks to name.
        options.AgentPeers = options.AgentPeers.ToDictionary(peer => peer.Key.ToLowerInvariant(),
            peer => peer.Value.IsAbsoluteUri ? new Uri($"{peer.Value.ToString().TrimEnd('/')}/") : peer.Value,
            StringComparer.OrdinalIgnoreCase);
        options.PeerKeys = options.PeerKeys.ToDictionary(key => key.Key.ToLowerInvariant(),
            key => key.Value, StringComparer.OrdinalIgnoreCase);
        options.LookupLlms = options.LookupLlms.ToDictionary(lookup => lookup.Key.ToLowerInvariant(),
            lookup => (IReadOnlyList<string>)Names(lookup.Value), StringComparer.Ordinal);
    }

    /// <summary>The workspace given, else the repository's root, else the current folder, said in the log.</summary>
    private static string WorkspaceOf(string given)
    {
        if (SettingText.Given(given) is { } root) return root;
        if (AgentOptions.FindRepositoryRoot(Environment.CurrentDirectory) is { } repository)
        {
            var found = new WorkspaceRootFromRepositoryHoles(repository);
            Log.Log(LogLevel.Information, ConfigLogMessage.WorkspaceRootFromRepository, found);
            return repository;
        }

        var here = new WorkspaceRootFromCurrentDirectoryHoles(Environment.CurrentDirectory);
        Log.Log(LogLevel.Warning, ConfigLogMessage.WorkspaceRootFromCurrentDirectory, here);
        return Environment.CurrentDirectory;
    }

    /// <summary>Names trimmed and lower-cased, each once, the blank ones left out.</summary>
    private static List<string> Names(IEnumerable<string> names) =>
        [.. names.Select(SettingText.Given).OfType<string>().Select(name => name.ToLowerInvariant()).Distinct()];
}
