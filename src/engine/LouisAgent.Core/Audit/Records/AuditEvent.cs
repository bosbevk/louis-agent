using System.Text.Json;
using System.Text.Json.Serialization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes.Answers;
using LouisAgent.Core.Audit.Messages.Holes.Records;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records.Arguments;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Config.Choices;

namespace LouisAgent.Core.Audit.Records;

/// <summary>
/// One line of the audit record, of one of a closed set of kinds, each nested here: a tool call starting or ending is
/// the first. Every line says its kind, then its kind's schema, and names the writer that wrote it.
/// </summary>
/// <remarks>
/// A closed hierarchy, as a discriminated union is written in C#: the base's only constructor is private, so only a
/// kind nested here can derive, and a line holds a kind this build knows or doesn't read at all. Each kind checks its
/// own schema once it is read, so no reader has to remember to.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0049-nothing-is-compatible-before-a-sale.md">ADR 0049: nothing is backward compatible before a sale</seealso>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(ToolCall), "call")]
[JsonDerivedType(typeof(WriterClaim), WriterClaim.Kind)]
[JsonDerivedType(typeof(Decision), Decision.Kind)]
public abstract record AuditEvent : IJsonOnDeserialized
{
    private readonly int _reads;

    // Only the kinds nested here can derive; each names the schema it writes and reads.
    private AuditEvent(int currentSchema)
    {
        _reads = currentSchema;
        Schema = currentSchema;
    }

    /// <summary>The schema of this line's kind, which a reader checks before it trusts a field.</summary>
    [JsonRequired]
    [JsonPropertyOrder(-1)]
    public int Schema { get; init; }

    /// <summary>
    /// The id of the writer that wrote the line, which recovery asks whether it is alive. The sink sets it from its
    /// store, so a caller never names one, and a line without one never reads. It is every kind's last field.
    /// </summary>
    [JsonRequired]
    [JsonPropertyOrder(1)]
    public string Writer { get; init; } = "";

    /// <summary>What the line is about, as a refusal to write it names it.</summary>
    internal abstract string Subject { get; }

    /// <summary>Refuses a line whose schema isn't the one this build reads for its kind.</summary>
    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Schema == _reads)
        {
            CheckFields();
            return;
        }

        var unknown = new RecordSchemaUnknownHoles(GetType().Name, Schema, _reads);
        throw new JsonException(MessageText.Format(AuditErrorMessage.RecordSchemaUnknown, unknown));
    }

    /// <summary>Refuses a line whose fields, read whole, hold something no writer of its kind writes.</summary>
    private protected virtual void CheckFields()
    {
    }

    /// <summary>Refuses a list of a call's arguments that holds an empty entry.</summary>
    private static void RefuseMissingEntries(string tool, IReadOnlyList<AuditArgument>? arguments)
    {
        // The reader can put a null in the list whatever its type says, so it is read as a list that may hold one.
        IEnumerable<AuditArgument?> read = arguments ?? [];
        if (!read.Contains(null)) return;

        var empty = new ArgumentEntryMissingHoles(tool);
        throw new JsonException(MessageText.Format(AuditErrorMessage.ArgumentEntryMissing, empty));
    }

    /// <summary>
    /// A tool call starting or ending: which call it is, the arguments it was sent as the record may keep them, who
    /// ran it and what let it, and what became of it. It holds no result.
    /// </summary>
    /// <param name="Operation">The id that pairs a call's start with its end, made when the call begins.</param>
    /// <param name="Call">The model's id for the call, when a model asked for it.</param>
    /// <param name="Tool">The tool's name.</param>
    /// <param name="Effect">What the tool says it does to the world.</param>
    /// <param name="Arguments">The declared arguments the call was sent, each kept, cut or hashed.</param>
    /// <param name="HashKeyId">The id of the key its values hash under, never the key.</param>
    /// <param name="Stage">Whether the call is starting or has ended.</param>
    /// <param name="Outcome">What became of the call, on its end; null on its start.</param>
    /// <param name="Session">The session the call ran in, when there is one.</param>
    /// <param name="Turn">The user message number in that session.</param>
    /// <param name="Host">The host the call ran in: cli, acp, api, mcp or orchestrator.</param>
    /// <param name="Attribution">The agent that ran the call, and what let it run.</param>
    /// <param name="At">When the line was written, in UTC.</param>
    public sealed record ToolCall(
        string Operation,
        string? Call,
        string Tool,
        AuditEffect Effect,
        IReadOnlyList<AuditArgument> Arguments,
        string HashKeyId,
        AuditStage Stage,
        AuditOutcome? Outcome,
        string? Session,
        int? Turn,
        string? Host,
        AuditAttribution Attribution,
        DateTimeOffset At) : AuditEvent(CurrentSchema)
    {
        /// <summary>The schema a tool call's line is written and read in.</summary>
        public const int CurrentSchema = 2;

        /// <summary>The recording a played-back call was answered from; left out of every other line.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Recording { get; init; }

        /// <summary>The call's keys its tool doesn't declare, as hashes; absent when there are none.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public UndeclaredArguments? Undeclared { get; init; }

        /// <summary>Two lines are the same when every field is, their arguments compared entry by entry.</summary>
        public bool Equals(ToolCall? other) =>
            other is not null && base.Equals(other) && Operation == other.Operation && Call == other.Call
            && Tool == other.Tool && Effect == other.Effect && Arguments.SequenceEqual(other.Arguments)
            && HashKeyId == other.HashKeyId && Stage == other.Stage && Outcome == other.Outcome
            && Session == other.Session && Turn == other.Turn && Host == other.Host
            && Attribution == other.Attribution && At == other.At && Recording == other.Recording
            && Undeclared == other.Undeclared;

        /// <inheritdoc />
        public override int GetHashCode() =>
            HashCode.Combine(base.GetHashCode(), Operation, Tool, Stage, At, Arguments.Count);

        /// <inheritdoc />
        private protected override void CheckFields() => RefuseMissingEntries(Tool, Arguments);

        /// <inheritdoc />
        internal override string Subject => Tool;

        /// <summary>This start's end when what became of the call can't be known, as recovery writes it.</summary>
        public ToolCall UnknownEnd(DateTimeOffset at) =>
            this with
            {
                Stage = AuditStage.Ended,
                Outcome = AuditOutcome.Unknown,
                At = at
            };
    }

    /// <summary>
    /// A decision about a tool call, written where it is made and before anything it allows runs: a refusal, a
    /// request for approval, a person's answer, or an approval remembered. The call and request ids join it to the
    /// call's own lines.
    /// </summary>
    /// <param name="Session">The session the call was made in, when there is one.</param>
    /// <param name="Turn">The user message number in that session.</param>
    /// <param name="Host">The host the call was made in.</param>
    /// <param name="Call">The model's id for the call, when a model asked for it.</param>
    /// <param name="Request">The id of the request for approval the decision is about, when there is one.</param>
    /// <param name="Tool">The tool's name, readable; null when only its keyed hash is kept.</param>
    /// <param name="Decided">What was decided.</param>
    /// <param name="FirstRequest">
    /// The request whose answer a remembered approval stands on; none on every other decision.
    /// </param>
    /// <param name="Attribution">The agent the call was for, whom its host named, and what decided it.</param>
    /// <param name="Arguments">On a refusal or a request, the call's arguments as its own line would keep them.</param>
    /// <param name="HashKeyId">
    /// The id of the key the line's hashes are under, its arguments' or its tool name's, never the key.
    /// </param>
    /// <param name="At">When the line was written, in UTC.</param>
    public sealed record Decision(
        string? Session,
        int? Turn,
        string? Host,
        string? Call,
        string? Request,
        string? Tool,
        DecisionKind Decided,
        string? FirstRequest,
        AuditAttribution Attribution,
        IReadOnlyList<AuditArgument>? Arguments,
        string? HashKeyId,
        DateTimeOffset At) : AuditEvent(CurrentSchema)
    {
        /// <summary>The word a line says this kind with.</summary>
        public const string Kind = "decision";

        /// <summary>The schema a decision's line is written and read in.</summary>
        public const int CurrentSchema = 1;

        /// <summary>
        /// The keyed hash of a name the model called that no tool has, kept in place of the name when it hasn't a tool
        /// name's shape; absent when the tool is named readable.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ToolHash { get; init; }

        /// <summary>The call's keys its tool doesn't declare, as hashes; absent when there are none.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public UndeclaredArguments? Undeclared { get; init; }

        /// <summary>
        /// When the person answered, in UTC, on an approval or a rejection, which can go on the record well after;
        /// absent on every other decision.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DateTimeOffset? AnsweredAt { get; init; }

        /// <summary>Two lines are the same when every field is, their arguments compared entry by entry.</summary>
        public bool Equals(Decision? other) =>
            other is not null && base.Equals(other) && Session == other.Session && Turn == other.Turn
            && Host == other.Host && Call == other.Call && Request == other.Request && Tool == other.Tool
            && ToolHash == other.ToolHash && Decided == other.Decided && FirstRequest == other.FirstRequest
            && Attribution == other.Attribution && SameArguments(other.Arguments) && HashKeyId == other.HashKeyId
            && At == other.At && Undeclared == other.Undeclared && AnsweredAt == other.AnsweredAt;

        /// <inheritdoc />
        public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), Call, Tool, Decided, At);

        /// <summary>Whether both lines hold no arguments, or the same ones entry by entry.</summary>
        private bool SameArguments(IReadOnlyList<AuditArgument>? others) =>
            (Arguments, others) switch
            {
                (null, null) => true,
                ({ } mine, { } theirs) => mine.SequenceEqual(theirs),
                _ => false,
            };

        /// <inheritdoc />
        private protected override void CheckFields()
        {
            RefuseMissingEntries(Subject, Arguments);
            if (!NamesItsToolOnce)
            {
                var unclear = new DecisionToolShapeUnknownHoles(Call);
                throw new JsonException(MessageText.Format(AuditErrorMessage.DecisionToolShapeUnknown, unclear));
            }

            if (IsAnAnswer != (AnsweredAt is not null))
            {
                var misplaced = new AnswerTimeOutOfPlaceHoles(Call);
                throw new JsonException(MessageText.Format(AuditErrorMessage.AnswerTimeOutOfPlace, misplaced));
            }

            if (IsRemembered == (FirstRequest is not null)) return;

            var standsOn = new FirstRequestOutOfPlaceHoles(Call);
            throw new JsonException(MessageText.Format(AuditErrorMessage.FirstRequestOutOfPlace, standsOn));
        }

        /// <summary>Whether the line is a person's answer to a request, which always says when they answered.</summary>
        private bool IsAnAnswer =>
            Decided is DecisionKind.Approved or DecisionKind.ApprovedForThisChat or DecisionKind.Rejected;

        /// <summary>Whether the line is a remembered approval, which always names its first request.</summary>
        private bool IsRemembered => Decided is DecisionKind.Remembered;

        /// <summary>Whether the line names its tool once: readable, or only as its keyed hash.</summary>
        private bool NamesItsToolOnce =>
            (Tool, ToolHash) switch
            {
                ({ Length: > 0 }, null) => true,
                (null, { } hash) => ChainHash.IsHash(hash),
                _ => false,
            };

        /// <inheritdoc />
        internal override string Subject => Tool ?? ToolHash ?? Kind;
    }

    /// <summary>
    /// A writer's claim, written once when it opens its store: the system it ran on, the store it keeps the record
    /// in, and what it asserted a flushed write gives there. It records an assertion, never proof that the writer
    /// held an exclusive or valid lock.
    /// </summary>
    /// <param name="At">When the writer opened its store, in UTC.</param>
    /// <param name="Os">The family of operating system it ran on.</param>
    /// <param name="Store">Where it keeps the record: files in a folder, or a database.</param>
    /// <param name="FileSystem">The file system it read the folder as, or none when it couldn't read one.</param>
    /// <param name="DataAcknowledged">It asserted the OS acknowledged each flushed write.</param>
    /// <param name="ReachesPersistentMedia">It asserted a flush is documented to reach past the disk's cache.</param>
    /// <param name="NewNamesDurable">It asserted a new file's name is durable before its first write returns.</param>
    public sealed record WriterClaim(
        DateTimeOffset At,
        OsFamily Os,
        AuditStoreKind Store,
        string? FileSystem,
        bool DataAcknowledged,
        bool ReachesPersistentMedia,
        bool NewNamesDurable) : AuditEvent(CurrentSchema)
    {
        /// <summary>The word a line says this kind with.</summary>
        public const string Kind = "writer";

        /// <summary>The schema a writer's claim is written and read in.</summary>
        public const int CurrentSchema = 2;

        /// <inheritdoc />
        internal override string Subject => Kind;

        /// <summary>
        /// The claim a writer makes on this system, of a store of that kind: a folder read as that file system, or a
        /// database, which names none.
        /// </summary>
        public static WriterClaim Of(DateTimeOffset at, OsFamily os, AuditStoreKind store, string? fileSystem,
            AuditGuarantee guarantee) =>
            new(at, os, store, fileSystem, guarantee.DataAcknowledged, guarantee.ReachesPersistentMedia,
                guarantee.NewNamesDurable);

        /// <summary>The claim a writer makes on the system this process runs on, of a store of that kind.</summary>
        public static WriterClaim Of(DateTimeOffset at, AuditStoreKind store, string? fileSystem,
            AuditGuarantee guarantee) =>
            Of(at, ThisOs(), store, fileSystem, guarantee);

        /// <summary>The family of system this process runs on, as its claim names it.</summary>
        private static OsFamily ThisOs()
        {
            if (OperatingSystem.IsLinux()) return OsFamily.Linux;
            if (OperatingSystem.IsWindows()) return OsFamily.Windows;
            if (OperatingSystem.IsMacOS()) return OsFamily.Mac;
            return OsFamily.Other;
        }
    }
}
