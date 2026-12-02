using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Roles;

namespace LouisAgent.Core.Prompting.Roles;

/// <summary>Which roles this instance offers, and the file of one.</summary>
public static class RoleFiles
{
    /// <summary>
    /// The skill file of <paramref name="role"/>: the default mode's when none is named, else its built-in file at
    /// <paramref name="level"/>. A name from another level, or one this instance has off, is refused as unknown.
    /// </summary>
    internal static string? FileOf(AgentOptions agent, string? role, RoleLevel level)
    {
        // A lookup agent with no role would be the agent's voice with one tool, so it always opens with a role.
        if (string.IsNullOrEmpty(role) && level == RoleLevel.Lookup)
        {
            var noRole = new LookupNeedsRoleHoles(string.Join(", ", Enabled(agent, level)));
            throw new RoleException(MessageText.Format(SkillErrorMessage.LookupNeedsRole, noRole));
        }

        if (string.IsNullOrEmpty(role))
            return agent.DefaultVoice is { } voice ? RoleCatalog.FileName(voice, RoleLevel.Agent) : null;

        if (!RoleCatalog.IsValidName(role))
        {
            var invalid = new RoleNameInvalidHoles(role);
            throw new RoleException(MessageText.Format(SkillErrorMessage.RoleNameInvalid, invalid));
        }

        string file = RoleCatalog.FileName(role, level);
        // At level 0 only a mode is a name, and a lookup agent takes a role on the base, never the base itself.
        bool offered = level == RoleLevel.Subagent || RoleCatalog.Available(level).Contains(role);
        if (!offered || !IsEnabled(agent, role) || SkillFolder.Read(agent, file) is null)
        {
            var unknownRole = new UnknownRoleHoles(role, string.Join(", ", Enabled(agent, level)));
            throw new RoleException(MessageText.Format(SkillErrorMessage.UnknownRole, unknownRole));
        }

        return file;
    }

    /// <summary>
    /// Start-up's check of the roles: every <c>Agent:RolesEnabled</c> name is a role this instance has, and the mode
    /// of a session that names none has its file, so a missing one stops the start and not the first chat.
    /// </summary>
    internal static void Check(AgentOptions agent, string? defaultMode)
    {
        var known = Enum.GetValues<RoleLevel>().SelectMany(RoleCatalog.Available)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unknown = agent.RolesEnabled.Where(r => !known.Contains(r)).ToList();
        if (unknown.Count > 0)
        {
            var notRoles = new UnknownRolesEnabledHoles(string.Join(", ", unknown),
                string.Join(", ", known.Order(StringComparer.Ordinal)));
            throw new RoleException(MessageText.Format(SkillErrorMessage.UnknownRolesEnabled, notRoles));
        }

        // A framework host with no identity has no default: its sessions name their own.
        if (defaultMode is null) return;

        string file = RoleCatalog.FileName(defaultMode, RoleLevel.Agent);
        if (SkillFolder.Read(agent, file) is not null) return;
        var noMode = new DefaultModeMissingHoles(defaultMode, file);
        throw new RoleException(MessageText.Format(SkillErrorMessage.DefaultModeMissing, noMode));
    }

    /// <summary>
    /// The roles this instance offers at <paramref name="level"/>: the built-in ones, or only the enabled ones when
    /// the list is set.
    /// </summary>
    internal static IReadOnlyList<string> Enabled(AgentOptions agent, RoleLevel level) =>
        RoleCatalog.Available(level).Where(name => IsEnabled(agent, name)).ToList();

    /// <summary>Whether this instance has the role on: every role when no list is set.</summary>
    private static bool IsEnabled(AgentOptions agent, string role) =>
        agent.RolesEnabled.Count == 0 || agent.RolesEnabled.Contains(role, StringComparer.OrdinalIgnoreCase);
}
