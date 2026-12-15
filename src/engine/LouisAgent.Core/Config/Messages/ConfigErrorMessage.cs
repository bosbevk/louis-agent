using LouisAgent.Core.Config.Messages.Holes.Agent;
using LouisAgent.Core.Config.Messages.Holes.Audit;
using LouisAgent.Core.Config.Messages.Holes.Llm;
using LouisAgent.Core.Config.Messages.Holes.Pairs;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Messages.Holes.Agent.Skills;
using LouisAgent.Core.Config.Messages.Holes.Limits;

namespace LouisAgent.Core.Config.Messages;

/// <summary>Exception texts for the settings area: what is wrong and how to fix it.</summary>
public enum ConfigErrorMessage
{
    [Description("Unknown Cache '{Value}'. Use on or off.")]
    [Holes(typeof(UnknownCacheSettingHoles))]
    UnknownCacheSetting,

    [Description("Unknown CacheTtl '{Value}'. Use 5m or 1h.")]
    [Holes(typeof(UnknownCacheTtlHoles))]
    UnknownCacheTtl,

    [Description("""
                 Llm:Profiles:{Name}:Alias must be set to a model word of lowercase letters, digits and dashes, such as haiku: a session names a model by its alias and an effort.
                 """)]
    [Holes(typeof(LlmProfileAliasInvalidHoles))]
    LlmProfileAliasInvalid,

    [Description("""
                 Llm:Profiles:{First} and Llm:Profiles:{Second} both run as '{Pair}': give one a different Alias or Thinking, since a session names a model by its pair.
                 """)]
    [Holes(typeof(LlmPairTakenHoles))]
    LlmPairTaken,

    [Description("Llm:Profile '{Name}' isn't among the profiles in Llm:Profiles ({Available}).")]
    [Holes(typeof(LlmProfileUnknownHoles))]
    LlmProfileUnknown,

    [Description("Llm:Profiles '{Name}' isn't a profile name: use lowercase letters, digits and dashes.")]
    [Holes(typeof(LlmProfileNameInvalidHoles))]
    LlmProfileNameInvalid,

    [Description("Llm:Profiles:{Name}: {Reason}")]
    [Holes(typeof(LlmProfileInvalidHoles))]
    LlmProfileInvalid,

    [Description("""
                 Agent:HostTimeZone '{Value}' isn't a time zone this machine knows: use an IANA name such as Europe/London, or leave it empty for the machine's own.
                 """)]
    [Holes(typeof(UnknownHostTimeZoneHoles))]
    UnknownHostTimeZone,

    [Description("Agent:AgentPeers:{Name} '{Address}' isn't an http or https address.")]
    [Holes(typeof(PeerNotHttpHoles))]
    PeerNotHttp,

    [Description("""
                 Agent:AgentPeers:{Name} has no key to send it: set Agent:PeerKeys:{Name}, its own, or Agent:DefaultPeerApiKey, sent to every peer with none.
                 """)]
    [Holes(typeof(PeerWithoutKeyHoles))]
    PeerWithoutKey,

    [Description("Agent:SkillAuthority '{Address}' isn't an http or https address.")]
    [Holes(typeof(SkillAuthorityNotHttpHoles))]
    SkillAuthorityNotHttp,

    [Description("""
                 Agent:SkillsSeedDirectory '{Folder}' isn't a folder here: name the seed's folder, or leave it empty.
                 """)]
    [Holes(typeof(SkillsSeedMissingHoles))]
    SkillsSeedMissing,

    [Description("""
                 Agent:SkillsSeedDirectory '{Folder}' has no .seed holding its version: put the seed's version, a whole number, in its .seed file.
                 """)]
    [Holes(typeof(SkillsSeedUnversionedHoles))]
    SkillsSeedUnversioned,

    [Description("""
                 Agent:Scripts:RunAs '{User}' names no user a process can run as on this machine: name one with no write on the skills folder, or leave it empty to run as the host's own, which Windows needs.
                 """)]
    [Holes(typeof(RunAsNoSuchUserHoles))]
    RunAsNoSuchUser,

    [Description("""
                 Neither Agent:AuditDirectory nor Agent:LogDirectory names a folder and the program gives no audit sink of its own, so no tool call could be recorded and none would run: name a folder for the record, or give the host a sink.
                 """)]
    AuditWithoutFolder,

    [Description("""
                 The audit record's folder {Folder}{FolderLeadsTo}, from {Setting}, lies inside Agent:WorkspaceRoot {Workspace}{WorkspaceLeadsTo}, so the agent's file tools could change the record: name a folder for {Setting} outside the workspace.
                 """)]
    [Holes(typeof(AuditFolderInsideWorkspaceHoles))]
    AuditFolderInsideWorkspace,

    [Description(", which leads to {Path}")]
    [Holes(typeof(FolderLeadsToHoles))]
    FolderLeadsTo,

    [Description("""
                 Agent:WorkspaceRoot is empty, so the audit record's folder can't be shown to lie outside the agent's workspace: name the workspace, as a host's settings do.
                 """)]
    AuditWithoutWorkspace,

    [Description("""
                 {Folder} couldn't be followed to where it leads, so the audit record's folder can't be shown to lie outside Agent:WorkspaceRoot: {Error}
                 """)]
    [Holes(typeof(AuditFolderUnresolvableHoles))]
    AuditFolderUnresolvable,

    [Description("""
                 {Folder} leads on through more than {Most} links, so where it ends can't be found: most likely a loop of links.
                 """)]
    [Holes(typeof(FolderLinksTooManyHoles))]
    FolderLinksTooMany,

    [Description("""
                 Agent:AuditHashKey must be base64 of 32 to 64 random bytes: set one such key, or leave it empty for a key made for each run.
                 """)]
    AuditHashKeyUnusable,

    [Description("""
                 Limits:Host:AuditReadableCharacters must be from {Fewest} to {Most}: a host may lower the audit's readable cap, never raise it, and limits made in code are held to it too.
                 """)]
    [Holes(typeof(AuditReadableCharactersOutOfRangeHoles))]
    AuditReadableCharactersOutOfRange,

    [Description("""
                 Agent:AuditStore is {Store}, but the host composed nothing that opens it, so no tool call could be recorded and none would run: add .MongoAudit() to the host's builder, or leave Agent:AuditStore at file.
                 """)]
    [Holes(typeof(AuditStoreNotComposedHoles))]
    AuditStoreNotComposed,

    [Description("""
                 Agent:AuditStore is {Store}, but the program gives its own audit sink, {Sink}, which would be used instead and leave that store unused: leave Agent:AuditStore at file, or give the host no sink of its own.
                 """)]
    [Holes(typeof(AuditStoreBesideOwnSinkHoles))]
    AuditStoreBesideOwnSink,
}
