using System.Text;
using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Audit.Arguments;

/// <summary>
/// One call of a planted tool through the audit, in an operator's turn or a visitor's, and the line it left.
/// </summary>
internal static class AuditedCall
{
    /// <summary>A visitor's turn: someone the host let in without a key.</summary>
    public static TurnIdentity Visitor { get; } = new("site", IsDemonstration: false) { IsVisitor = true };

    /// <summary>The host's limits as they are by default.</summary>
    public static HostLimits Defaults { get; } = new();

    /// <summary>What a value with no bytes of its own is hashed as.</summary>
    public static byte[] NoBytesLabel { get; } = "audit value with no bytes"u8.ToArray();

    /// <summary>A model's call's arguments, each value a JSON element, as the chat client hands them.</summary>
    public static AIFunctionArguments From(string json) =>
        new(JsonSerializer.Deserialize<Dictionary<string, object?>>(json)!);

    /// <summary>The line a call of the planted note leaves, in the turn, key and limits given.</summary>
    public static async Task<AuditEvent.ToolCall> LineOf(AIFunctionArguments arguments, AuditHashKey key,
        HostLimits limits, TurnIdentity? turn = null)
    {
        var sink = new RecordingAuditSink();
        await CallAsync(arguments, sink, key, limits, turn);
        return sink.Records.Last();
    }

    /// <summary>Calls the planted note through the audit and the sink given.</summary>
    public static async Task CallAsync(AIFunctionArguments arguments, IAuditSink sink, AuditHashKey key,
        HostLimits limits, TurnIdentity? turn = null)
    {
        var function = AgentCatalog.FunctionOf(typeof(NoteTools).GetMethod(nameof(NoteTools.Note))!,
            _ => new NoteTools());
        var audited = (AIFunction)AuditedTool.Around(function, sink, key, limits, TimeProvider.System);
        using var asked = TurnIdentity.Use(turn);
        try
        {
            await audited.InvokeAsync(arguments);
        }
        catch (Exception)
        {
            // The tool may refuse what it was sent; its line is written either way, and the line is what is tested.
        }
    }

    /// <summary>The line as the record writes it.</summary>
    public static string TextOf(AuditEvent line) => Encoding.UTF8.GetString(AuditJson.BytesOf(line));

    /// <summary>What kind of note it is, a choice the model makes from a fixed set.</summary>
    public enum NoteKind
    {
        Plain,
        Urgent
    }

    /// <summary>A note's draft, its title and kind readable and its body hashed.</summary>
    public sealed record NoteDraft(
        [property: ReadableInAudit] string? Title,
        string? Body,
        [property: ReadableInAudit] NoteKind? Kind = null);

    /// <summary>
    /// A note-taking tool with a readable branch, flag, kind and remote, a draft with a readable title and kind, and
    /// values that are hashed.
    /// </summary>
    public sealed class NoteTools
    {
        /// <summary>Takes a note.</summary>
        [ToolEffect(ReadOnly = true, OpenWorld = false)]
        public string Note([ReadableInAudit] string? branch = null, [ReadableInAudit] bool force = false,
            string? text = null, bool quiet = false, int count = 0, object? payload = null,
            [ReadableInAudit] string? remote = null, NoteDraft? draft = null, object? shape = null,
            [ReadableInAudit] NoteKind kind = NoteKind.Plain) => "noted";
    }
}
