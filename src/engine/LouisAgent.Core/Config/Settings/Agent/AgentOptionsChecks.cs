using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Messages;
using LouisAgent.Core.Config.Messages.Holes.Agent;
using LouisAgent.Core.Config.Messages.Holes.Agent.Skills;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Config.Settings.Agent;

/// <summary>
/// The checks of core's settings a range can't say: a time zone this machine knows, peers and a skills' owner that
/// are http or https addresses, a key for every peer, a skills seed that is there, and a run-as user the machine
/// has. A host with one wrong doesn't start, and says which setting.
/// </summary>
internal sealed class AgentOptionsChecks : IValidateOptions<AgentOptions>
{
    /// <summary>Every failure in the settings, or success when there is none.</summary>
    public ValidateOptionsResult Validate(string? name, AgentOptions options)
    {
        var failures = PeersNotHttp(options).Concat(PeersWithoutKey(options)).ToList();
        if (options.HostTimeZone is { } zone && !TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _))
        {
            var unknown = new UnknownHostTimeZoneHoles(zone);
            failures.Add(MessageText.Format(ConfigErrorMessage.UnknownHostTimeZone, unknown));
        }

        // A skills' owner is asked over HTTP, so any other address would fail every skill later on.
        if (options.SkillAuthority is { } authority && options.SkillAuthorityAddress is null)
        {
            var notHttp = new SkillAuthorityNotHttpHoles(authority);
            failures.Add(MessageText.Format(ConfigErrorMessage.SkillAuthorityNotHttp, notHttp));
        }

        // A seed is only read when a new skills folder first opens, so a missing one would show only then.
        if (options.SkillsSeedDirectory is { } seed && !Directory.Exists(seed))
        {
            var missing = new SkillsSeedMissingHoles(seed);
            failures.Add(MessageText.Format(ConfigErrorMessage.SkillsSeedMissing, missing));
        }

        // A seed without its version can't be planted, so every skill would fail once a new skills folder opens.
        if (options.SkillsSeedDirectory is { } versioned && Directory.Exists(versioned)
                                                         && SeedVersion.Of(versioned) is null)
        {
            var unversioned = new SkillsSeedUnversionedHoles(versioned);
            failures.Add(MessageText.Format(ConfigErrorMessage.SkillsSeedUnversioned, unversioned));
        }

        // A child the agent starts runs as this user, so a user the machine lacks would stop every tool later on.
        if (!options.Scripts.Account.RunsHere())
        {
            var noSuchUser = new RunAsNoSuchUserHoles(options.Scripts.RunAs!);
            failures.Add(MessageText.Format(ConfigErrorMessage.RunAsNoSuchUser, noSuchUser));
        }

        // A key that is set but can't be used stops the host here, before anything is hashed, and is never named.
        if (options.AuditHashKey is { } hashKey && !AuditHashKeySetting.TryRead(hashKey, out _))
            failures.Add(MessageText.Format(ConfigErrorMessage.AuditHashKeyUnusable));

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>A failure for each peer whose address isn't http or https.</summary>
    private static IEnumerable<string> PeersNotHttp(AgentOptions options) =>
        options.AgentPeers
            .Where(peer => !peer.Value.IsAbsoluteUri || peer.Value.Scheme is not ("http" or "https"))
            .Select(peer => new PeerNotHttpHoles(peer.Key, peer.Value.ToString()))
            .Select(notHttp => MessageText.Format(ConfigErrorMessage.PeerNotHttp, notHttp));

    /// <summary>
    /// A failure for each peer with no key to send it, its own or the default: every louis-agent API asks for one, so
    /// each ask would be refused.
    /// </summary>
    private static IEnumerable<string> PeersWithoutKey(AgentOptions options) =>
        options.DefaultPeerApiKey is not null
            ? []
            : options.AgentPeers.Keys
                .Where(peer => !options.PeerKeys.ContainsKey(peer))
                .Select(peer => new PeerWithoutKeyHoles(peer))
                .Select(withoutKey => MessageText.Format(ConfigErrorMessage.PeerWithoutKey, withoutKey));
}
