using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Messages;
using LouisAgent.Core.Config.Messages.Holes;
using LouisAgent.Core.Config.Messages.Holes.Agent;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Config.Settings.Agent;

/// <summary>
/// The checks of core's settings a range can't say: a time zone this machine knows, and peers that are http or https
/// addresses. A host with either wrong doesn't start, and says which setting.
/// </summary>
internal sealed class AgentOptionsChecks : IValidateOptions<AgentOptions>
{
    /// <summary>Every failure in the settings, or success when there is none.</summary>
    public ValidateOptionsResult Validate(string? name, AgentOptions options)
    {
        var failures = PeersNotHttp(options).ToList();
        if (options.HostTimeZone is { } zone && !TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _))
        {
            var unknown = new UnknownHostTimeZoneHoles(zone);
            failures.Add(MessageText.Format(ConfigErrorMessage.UnknownHostTimeZone, unknown));
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>A failure for each peer whose address isn't http or https.</summary>
    private static IEnumerable<string> PeersNotHttp(AgentOptions options) =>
        options.AgentPeers
            .Where(peer => !peer.Value.IsAbsoluteUri || peer.Value.Scheme is not ("http" or "https"))
            .Select(peer => new PeerNotHttpHoles(peer.Key, peer.Value.ToString()))
            .Select(notHttp => MessageText.Format(ConfigErrorMessage.PeerNotHttp, notHttp));
}
