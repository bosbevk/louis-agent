using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Delegation;
using LouisAgent.Core.Hosting.Messages;
using LouisAgent.Core.Hosting.Messages.Holes.Llms;
using LouisAgent.Core.Hosting.Messages.Holes.Pairs;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Headers;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Hosting.SessionLlms;

/// <summary>
/// The models a chat may name: every profile in <c>Llm:Profiles</c>, each a client made once at start; and the checks
/// that every model a lookup agent is given, and every pair a voice names, is one of them.
/// </summary>
public static class SessionLlmLoader
{
    private static readonly ILogger Log = AgentLogging.LoggerFactory.CreateLogger(typeof(SessionLlmLoader));

    /// <summary>Each profile in the models' settings as a model a chat may name, each said in the log.</summary>
    internal static IReadOnlyList<SessionLlm> Load(LlmSettings llm, ILlmClientFactory clientFactory)
    {
        var models = new List<SessionLlm>();
        foreach (var (name, profile) in llm.Profiles)
        {
            var model = new SessionLlm(name, clientFactory.Create(profile), profile.ResolveSupportsTools(),
                clientFactory.CreateUsageMapper(profile), profile.ResolveThinking(),
                clientFactory.CreateOwedToolChoice(profile))
            { Model = profile.Model };
            var loaded = new SessionLlmLoadedHoles(name, profile, model.SupportsTools ? "on" : "off",
                model.Thinking?.Wire() ?? "off");
            Log.Log(LogLevel.Information, HostingLogMessage.SessionLlmLoaded, loaded);
            models.Add(model);
        }

        return models;
    }

    /// <summary>
    /// Every model <c>Agent:LookupLlms</c> names is a profile in <c>Llm:Profiles</c> or <c>instance</c>; another stops
    /// start-up (<see cref="SessionLlmException"/>), so a typo never leaves a lookup agent with no model at run time.
    /// A profile also needs the host to name its own <c>Llm:Profile</c>, since a lookup agent opens on a pair.
    /// </summary>
    internal static void CheckLookupLlms(AgentOptions agent, LlmSettings llm)
    {
        string available = llm.Profiles.Count == 0 ? "none" : string.Join(", ", llm.Profiles.Keys);
        foreach (var (role, models) in agent.LookupLlms)
        {
            string? unknown = models.FirstOrDefault(model =>
                model != LookupAsk.InstanceLlm && !llm.Profiles.ContainsKey(model));
            if (unknown is not null)
            {
                var notAProfile = new LookupLlmUnknownHoles(unknown, role, available);
                throw new SessionLlmException(MessageText.Format(HostingErrorMessage.LookupLlmUnknown, notAProfile));
            }

            // A lookup agent opens on its profile's pair, and a host that names no profile of its own offers no pair.
            string? profile = models.FirstOrDefault(model => model != LookupAsk.InstanceLlm);
            if (profile is null || llm.Profile.Length > 0) continue;

            var needsProfile = new LookupLlmNeedsProfileHoles(role, profile);
            throw new SessionLlmException(MessageText.Format(HostingErrorMessage.LookupLlmNeedsProfile, needsProfile));
        }
    }

    /// <summary>
    /// Every pair a prompt of the catalogue names is one the host runs, so an ask that falls back on a voice's own pair
    /// is never refused for it; core's own prompts are read too.
    /// </summary>
    internal static void CheckVoicePairs(AgentCatalog catalog, ModelPairs pairs) =>
        CheckVoicePairs(SkillFileSource.CoreFiles.Concat(catalog.Prompts.SelectMany(SkillFileSource.FilesOf))
            .Select(PromptCatalog.Get).OfType<PromptFile>(), pairs);

    /// <summary>
    /// A prompt whose header names a pair the host doesn't run stops start-up (<see cref="SessionLlmException"/>),
    /// naming the file, the pair and the host's pairs; a host that names no profile of its own runs none.
    /// </summary>
    internal static void CheckVoicePairs(IEnumerable<PromptFile> prompts, ModelPairs pairs)
    {
        var lacking = prompts.FirstOrDefault(prompt =>
            prompt.Header?.Pair is { } pair && !pairs.TryResolve(pair, out _));
        if (lacking?.Header?.Pair is not { } notHere) return;

        var notRun = new VoicePairNotHereHoles(lacking.Path, notHere.Text, pairs.Text);
        throw new SessionLlmException(MessageText.Format(HostingErrorMessage.VoicePairNotHere, notRun));
    }
}
