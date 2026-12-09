using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.EngineTools.Skills.Messages;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config;
using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Hosting.Messages;
using LouisAgent.Core.Hosting.Messages.Holes;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Headers;
using LouisAgent.Core.Prompting.Headers.Identities;
using LouisAgent.Core.Prompting.Headers.Variants;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Prompting.Roles;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Hosting.Prompts;

/// <summary>
/// The system prompt assembled from skill files (S, CL15, from AgentHost): the principles, the role, the identity's
/// skills (F129) and the guides.
/// </summary>
public static class SkillLoader
{
    private static readonly ILogger Log = AgentLogging.For<CompositeSkillProvider>();

    /// <summary>The system prompt with every toolset's guide (hosts that load every toolset, and tests).</summary>
    public static ISkillProvider Load(AgentOptions agent) => Load(agent, ToolsetCatalog.All);

    /// <summary>
    /// Loads the system prompt for a toolset profile (F5): the role, at level 0 its identity's skills (F129: the always
    /// ones, then the list of the on-demand ones), the guide of each of <paramref name="toolsets"/> and no other
    /// (docs/CLAUDE.md, *Adding a toolset*). Our own skill files are plain markdown read by
    /// <see cref="MarkdownSkillProvider"/>; a provider class of its own is only for skills we don't control. Every
    /// file is read from the assembly (<see cref="SkillFileSource"/>, CL8 step 4): the skills the agent keeps are no
    /// part of the prompt, since the door reads them (F97.1).
    /// </summary>
    /// <param name="agent">The instance's settings: where its skills are, and its default mode.</param>
    /// <param name="toolsets">The session's toolsets: their guides, and no other, go in the prompt.</param>
    /// <param name="role">The session's role (F21): at level 0 a mode, one file of voice and routing (CL9:
    /// <c>acme/voice-en</c>); below it a role. Null: the default mode (the identity's), and below
    /// level 0 only its voice, since a sub-session's toolsets were chosen for it (F21). <see cref="RoleException"/>
    /// for a name that isn't valid or has no file there.</param>
    /// <param name="level">The session's level (CL8): where its role is.</param>
    /// <param name="calls">
    /// The addresses the session's identity may ask (F127.3.1), listed after the agents guide when it has that
    /// toolset.
    /// </param>
    /// <param name="variant">
    /// The keys of the session's model: its own file beside a role or a skill is read instead, and none for core's
    /// principles and guides (ADR 0114).
    /// </param>
    public static ISkillProvider Load(AgentOptions agent, IEnumerable<ToolsetDefinition> toolsets, string? role = null,
        RoleLevel level = RoleLevel.Agent, IReadOnlyList<string>? calls = null, PromptVariant? variant = null)
    {
        var composite = new CompositeSkillProvider();

        // The principles first, for every agent at every level (ADR 0020); then the role, so who the agent is (and,
        // for a mode, how it routes) frames everything after it
        AddBuiltIn(agent, composite, SkillFiles.Principles);
        string? roleFile = RoleFiles.FileOf(agent, role, level);
        // A lookup agent's base frames its role (F30): what every lookup agent is, then what this one does
        if (level == RoleLevel.Lookup && role is not null && RoleCatalog.LookupBaseOf(role) is { } lookupBase)
            AddBuiltIn(agent, composite, ReadFor(lookupBase, variant));
        if (roleFile is null)
        {
            // No role and no identity's default: only the principles and the guides.
        }
        else if (role is null && level != RoleLevel.Agent && Read(agent, ReadFor(roleFile, variant)) is { } mode)
            composite.AddProvider(MarkdownSkillProvider.FromText(RoleCatalog.ModeParts(mode).Voice));
        else
            AddBuiltIn(agent, composite, ReadFor(roleFile, variant));

        // A language mode ({product}/voice-{xx}) says how it talks; its product's shared voice.md routes (CL9 step 6)
        if (level == RoleLevel.Agent && (role ?? agent.DefaultVoice) is { } named &&
            RoleCatalog.LanguageOf(named) is not null)
            AddBuiltIn(agent, composite,
                ReadFor(RoleCatalog.FileName(RoleCatalog.SharedOf(named), RoleLevel.Agent), variant));
        // The identity's skills beside its voice (F129, ADR 0114): the always ones whole, the on-demand ones listed
        AddSkills(composite, SkillsOf(agent, role, level, variant));

        // The guides of this profile's toolsets only, so the prompt never describes tools the session doesn't have
        var profile = toolsets.ToList();
        foreach (string fileName in ToolsetCatalog.SkillFilesOf(profile))
            AddBuiltIn(agent, composite, fileName);
        // Whom it may ask (F127.3.1): the identity's Calls, the same list AskAgent checks, so the two never differ;
        // its lookup agents are no agents to ask, and the roles that hand them work name them (F127.5).
        calls = calls
            ?.Where(call => !(AgentAddress.TryParse(call, out var address) && AgentAddresses.IsLookup(address)))
            .ToList();
        if (calls is { Count: > 0 } && profile.Any(t => t.Name == CoreToolset.Agents.Wire()))
            composite.AddProvider(MarkdownSkillProvider.FromText(string.Join("\n",
            [
                MessageText.Format(SubSessionToolMessage.AgentsYouMayAskHeading), "",
                MessageText.Format(SubSessionToolMessage.AgentsYouMayAskIntro), "",
                .. calls.Select(call =>
                    MessageText.Format(SubSessionToolMessage.AgentYouMayAsk, new { Address = call }))
            ])));

        return composite;
    }

    /// <summary>
    /// The toolsets a role always loads (F33), from its header's metadata (CL27): none for a role that names none, or
    /// a name that isn't a built-in role at that level.
    /// </summary>
    public static IReadOnlyList<string> ToolsetsOf(string? role, RoleLevel level) =>
        RoleCatalog.IsValidName(role) && PromptCatalog.Get(RoleCatalog.FileName(role!, level))?.Header is { } header
            ? header.Toolsets
            : [];

    /// <summary>
    /// A prompt file as the model reads it, without its header (CL27), which is for the loader.
    /// </summary>
    internal static string? Read(AgentOptions agent, string fileName) =>
        SkillFolder.Read(agent, fileName) is { } file ? PromptCatalog.Get(fileName)?.Body ?? file : null;

    /// <summary>
    /// The skills of the identity a session speaks for (F129): its mode's, named or the default, at level 0 only,
    /// since below it a role is no identity's voice. The prompt carries them, and its engine's ReadSkill reads them.
    /// </summary>
    public static IReadOnlyList<IdentitySkill> SkillsOf(AgentOptions agent, string? role, RoleLevel level,
        PromptVariant? variant = null) =>
        level == RoleLevel.Agent && (role ?? agent.DefaultVoice) is { } mode
            ? IdentitySkills.OfMode(mode, variant)
            : [];

    /// <summary>The model's own file beside a prompt when it has one, else the prompt's.</summary>
    private static string ReadFor(string fileName, PromptVariant? variant) => variant?.PathOf(fileName) ?? fileName;

    /// <summary>
    /// Puts an identity's always skills in the prompt, then one short list of the on-demand ones, each by its name and
    /// the line that says when to read it.
    /// </summary>
    private static void AddSkills(CompositeSkillProvider composite, IReadOnlyList<IdentitySkill> skills)
    {
        foreach (var skill in skills.Where(s => s.Load == SkillLoad.Always))
            composite.AddProvider(MarkdownSkillProvider.FromText(skill.Body));

        var onDemand = skills.Where(s => s.Load == SkillLoad.OnDemand)
            .Select(s => MessageText.Format(SkillReadToolMessage.OnDemandSkill,
                new
                {
                    s.Name,
                    s.Description
                }))
            .ToList();
        if (onDemand.Count == 0) return;
        composite.AddProvider(MarkdownSkillProvider.FromText(string.Join("\n",
        [
            MessageText.Format(SkillReadToolMessage.OnDemandHeading), "",
            MessageText.Format(SkillReadToolMessage.OnDemandIntro), "", .. onDemand
        ])));
    }

    /// <summary>Adds a skill file to the prompt (<see cref="Read"/>); a missing one is skipped.</summary>
    private static void AddBuiltIn(AgentOptions agent, CompositeSkillProvider composite, string fileName)
    {
        if (Read(agent, fileName) is not { } text) return;

        composite.AddProvider(MarkdownSkillProvider.FromText(text));
        var loaded = new SkillFileEmbeddedHoles(fileName);
        Log.Log(LogLevel.Information, HostingLogMessage.SkillFileEmbedded, loaded);
    }
}
