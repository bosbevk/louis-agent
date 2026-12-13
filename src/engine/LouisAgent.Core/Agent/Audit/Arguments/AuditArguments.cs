using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;
using LouisAgent.Core.Agent.Audit.Arguments.Drafts;
using LouisAgent.Core.Agent.Tools.Parameters;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records.Arguments;
using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Audit.Arguments;

/// <summary>
/// A call's arguments as its audit line keeps them: each declared one readable, cut or hashed, as its tool's rules
/// allow, and the keys the tool doesn't declare as hashes alone. Building them never throws.
/// </summary>
/// <param name="Declared">The declared arguments the call sent, in the tool's order.</param>
/// <param name="Undeclared">The keys it sent that the tool doesn't declare; none when every key is declared.</param>
internal sealed record AuditArguments(IReadOnlyList<AuditArgument> Declared, UndeclaredArguments? Undeclared)
{
    /// <summary>Where a URL's scheme ends: a text that holds it may carry credentials, so it is never kept.</summary>
    private const string UrlMark = "://";

    /// <summary>The bytes of a name hash's length prefix.</summary>
    private const int LengthPrefixBytes = sizeof(int);

    /// <summary>
    /// A call's arguments, looked up as the tool's binder looks them up, hashed under <paramref name="key"/>. No rules
    /// keep nothing readable, as for a tool no method of ours made or a visitor's turn.
    /// </summary>
    public static AuditArguments Of(AIFunction tool, AIFunctionArguments arguments, AuditArgumentRules? rules,
        AuditHashKey key, HostLimits limits)
    {
        JsonSerializerOptions options = rules?.Options ?? AIJsonUtilities.DefaultOptions;
        IReadOnlyList<string> readable = rules?.Readable ?? [];
        IReadOnlyList<ReadableDraft> drafts = rules?.Drafts ?? [];
        var names = DeclaredParameters.Of(tool);
        var known = new HashSet<string>(names, StringComparer.Ordinal);

        // Each argument, then a draft's marked fields after its whole hash, as the method received them.
        var declared = new List<AuditArgument>();
        foreach (string name in names.Where(arguments.ContainsKey))
        {
            declared.Add(EntryOf(name, AuditValueBytes.Of(arguments[name], options), readable.Contains(name), key,
                limits.AuditReadableCharacters));
            var fields = drafts.FirstOrDefault(draft => draft.Parameter == name)?.FieldsOf(arguments[name]) ?? [];
            declared.AddRange(fields.Select(field => EntryOf(field.Path, AuditValueBytes.Of(field.Value, options),
                readable: true, key, limits.AuditReadableCharacters)));
        }

        var undeclared = arguments.Keys.Where(name => !known.Contains(name)).ToList();
        return new AuditArguments(declared, undeclared.Count == 0 ? null : Summed(undeclared, arguments, options, key));
    }

    /// <summary>
    /// A call's arguments when no tool declares any of them, as for a name no tool has: every key a hash alone,
    /// counted, hashed under <paramref name="key"/>.
    /// </summary>
    public static AuditArguments OfUndeclared(AIFunctionArguments arguments, AuditHashKey key) =>
        new([], arguments.Count == 0
            ? null
            : Summed([.. arguments.Keys], arguments, AIJsonUtilities.DefaultOptions, key));

    /// <summary>One declared argument: a marked flag or text kept, every other value hashed by its kind.</summary>
    private static AuditArgument EntryOf(string name, AuditValueBytes value, bool readable, AuditHashKey key,
        int readableCharacters) =>
        value switch
        {
            { Kind: AuditValueKind.Null } => new AuditArgument(name, AuditValueKind.Null),
            { Kind: AuditValueKind.Boolean, Text: { } flag } when readable =>
                new AuditArgument(name, AuditValueKind.Boolean, Value: flag),
            { Kind: AuditValueKind.Text, Text: { } text } when readable &&
                                                               !text.Contains(UrlMark, StringComparison.Ordinal) =>
                Kept(name, text, value, key, readableCharacters),
            { Counted: false } => new AuditArgument(name, value.Kind, Hash: key.Hash(value.Bytes)),
            _ => new AuditArgument(name, value.Kind, Hash: key.Hash(value.Bytes), Bytes: value.Bytes.Length)
        };

    /// <summary>A marked text: whole when it fits, else cut on a whole character beside the whole one's hash.</summary>
    private static AuditArgument Kept(string name, string text, AuditValueBytes value, AuditHashKey key,
        int readableCharacters)
    {
        if (text.Length <= readableCharacters) return new AuditArgument(name, AuditValueKind.Text, Value: text);

        // The longest run of whole characters that fits, so an emoji or an accent is never split.
        int end = 0;
        while (end < text.Length)
        {
            int next = end + StringInfo.GetNextTextElementLength(text, end);
            if (next > readableCharacters) break;
            end = next;
        }

        return new AuditArgument(name, AuditValueKind.Text, Value: text[..end], Hash: key.Hash(value.Bytes),
            Bytes: value.Bytes.Length);
    }

    /// <summary>
    /// The keys no tool declared, as hashes alone, in the order of their names' hashes, so the same stray names
    /// share one names hash whatever order they came in.
    /// </summary>
    private static UndeclaredArguments Summed(IReadOnlyList<string> undeclared, AIFunctionArguments arguments,
        JsonSerializerOptions options, AuditHashKey key)
    {
        var strays = undeclared
            .Select(name => (Name: Encoding.UTF8.GetBytes(name), Value: AuditValueBytes.Of(arguments[name], options)))
            .Select(stray => (NameHash: key.HashBytes(stray.Name), stray.Name.Length, stray.Value))
            .OrderBy(stray => stray.NameHash, Comparer<byte[]>.Create((a, b) => a.AsSpan().SequenceCompareTo(b)))
            .ToList();

        using var names = key.Incremental();
        using var whole = key.Incremental();
        Span<byte> prefix = stackalloc byte[LengthPrefixBytes];
        long bytes = 0;
        foreach (var stray in strays)
        {
            BinaryPrimitives.WriteInt32BigEndian(prefix, stray.NameHash.Length);
            names.AppendData(prefix);
            names.AppendData(stray.NameHash);
            whole.AppendData(stray.NameHash);
            whole.AppendData(key.HashBytes(stray.Value.Bytes));
            bytes += stray.Length + (stray.Value.Counted ? stray.Value.Bytes.Length : 0);
        }

        return new UndeclaredArguments(strays.Count, Convert.ToHexStringLower(names.GetHashAndReset()),
            Convert.ToHexStringLower(whole.GetHashAndReset()), bytes);
    }
}
