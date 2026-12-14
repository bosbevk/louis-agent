using LouisAgent.Core.Hosting.Messages.Holes;
using LouisAgent.Core.Hosting.Messages.Holes.Audit;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Hosting.Messages.Holes.Llms;

namespace LouisAgent.Core.Hosting.Messages;

/// <summary>Log lines for the host's start-up and sessions, written to the console and the run file.</summary>
public enum HostingLogMessage
{
    [Description("Display currency: {Display}")]
    [Holes(typeof(DisplayCurrencyChosenHoles))]
    DisplayCurrencyChosen,

    [Description("LLM: {Llm}; tools={Tools}; thinking={Thinking}")]
    [Holes(typeof(LlmChosenHoles))]
    LlmChosen,

    [Description("A session may also name LLM profile '{Name}': {Llm}; tools={Tools}; thinking={Thinking}")]
    [Holes(typeof(SessionLlmLoadedHoles))]
    SessionLlmLoaded,

    [Description("""
        Usage ledger off: Agent:LogDirectory is not set. Set it to record token usage, or Agent:UsageLedger false to silence this.
        """)]
    LedgerOff,

    [Description("Usage ledger: {Path}")] LedgerAt,

    [Description("Loaded {Provider} (built in)")]
    [Holes(typeof(SkillFileEmbeddedHoles))]
    SkillFileEmbedded,

    [Description("Model {Model}: each prompt reads its {Exact} file, else its {Family} file, else the base")]
    [Holes(typeof(PromptFilesForModelHoles))]
    PromptFilesForModel,

    [Description("No model named: each prompt reads its base file")]
    PromptFilesForNoModel,

    [Description("""
        Toolsets {Toolsets}: {Tools} tools, a {PromptChars}-character system prompt, about {PrefixTokens} tokens of fixed prefix
        """)]
    [Holes(typeof(ToolsetProfileBuiltHoles))]
    ToolsetProfileBuilt,

    [Description("Toolsets {Toolsets}: dropped from the cache, the least recently used of {Capacity} profiles")]
    [Holes(typeof(ToolsetProfileDroppedHoles))]
    ToolsetProfileDropped,

    [Description("Audit record: {Folder}")]
    [Holes(typeof(AuditRecordAtHoles))]
    AuditRecordAt,

    [Description("""
        Audit record: {Folder}; each record and each new file's name is synced in this folder, durable as far as the storage beneath honours the flushes
        """)]
    [Holes(typeof(AuditRecordFullHoles))]
    AuditRecordFull,

    [Description("""
        Audit record: a flushed write isn't established to reach past the disk's own cache in this folder, so after a power cut the record may end early
        """)]
    AuditPersistenceNotEstablished,

    [Description("Audit record: a new file's name isn't established to survive a power cut in this folder")]
    AuditNewNamesNotEstablished,

    [Description("Audit record: {Where}; the database acknowledged each write")]
    [Holes(typeof(AuditRecordInDatabaseHoles))]
    AuditRecordInDatabase,

    [Description("Audit record: the program's own {Sink}; how durable it is, is the sink's to say")]
    [Holes(typeof(AuditRecordOwnSinkHoles))]
    AuditRecordOwnSink,

    [Description("""
        Audit record: an operator's values hash under key {OperatorKeyId} ({Source}), a visitor's under this process's key {VisitorKeyId}
        """)]
    [Holes(typeof(AuditHashKeysHoles))]
    AuditHashKeys,

    [Description("""
        Audit recovery: calls left open by a process that is gone now read as unknown: {Count}; check what each changed before it runs again
        """)]
    [Holes(typeof(AuditCallsRecoveredUnknownHoles))]
    AuditCallsRecoveredUnknown,
}
