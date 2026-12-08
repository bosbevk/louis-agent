using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;

namespace LouisAgent.Core.Audit.Integrity.Reading;

/// <summary>
/// Reads a line's torn field strictly: a list of at least one torn bytes, each its file, offset, length and hash in
/// that one order and nothing more, as the writer writes them.
/// </summary>
internal static class TornReader
{
    private static readonly byte[][] Names = [.. AuditEnvelope.TornFields.Select(Encoding.UTF8.GetBytes)];

    /// <summary>The torn bytes the field names, or why it isn't one the writer would write.</summary>
    internal static EnvelopeProblem? Read(ref Utf8JsonReader json, out IReadOnlyList<TornBytes> torn)
    {
        torn = [];
        if (!json.Read() || json.TokenType != JsonTokenType.StartArray) return EnvelopeProblem.TornOutOfShape;

        List<TornBytes> read = [];
        while (json.Read() && json.TokenType == JsonTokenType.StartObject)
        {
            if (!TryReadOne(ref json, out TornBytes? one)) return EnvelopeProblem.TornOutOfShape;
            read.Add(one);
        }

        // The list ends where it should, and the writer never writes an empty one.
        if (json.TokenType != JsonTokenType.EndArray || read.Count == 0) return EnvelopeProblem.TornOutOfShape;

        torn = read;
        return null;
    }

    /// <summary>One torn bytes, its fields in their order, or false at the first that isn't as written.</summary>
    private static bool TryReadOne(ref Utf8JsonReader json, [NotNullWhen(true)] out TornBytes? one)
    {
        one = null;
        if (!TryReadText(ref json, 0, out string? file) || file.Length == 0) return false;
        if (!TryReadWhole(ref json, 1, out long offset) || offset < 0) return false;
        if (!TryReadWhole(ref json, 2, out long length) || length is < 0 or > int.MaxValue) return false;
        if (!TryReadText(ref json, 3, out string? hash) || !ChainHash.IsHash(hash)) return false;
        if (!json.Read() || json.TokenType != JsonTokenType.EndObject) return false;

        one = new TornBytes(file, offset, (int)length, hash);
        return true;
    }

    /// <summary>The named field's text, written with no escape, as the writer writes a name and a hash.</summary>
    private static bool TryReadText(ref Utf8JsonReader json, int field, [NotNullWhen(true)] out string? text)
    {
        text = null;
        if (!IsNamed(ref json, field) || !json.Read() || json.TokenType != JsonTokenType.String) return false;
        if (json.ValueIsEscaped) return false;

        text = json.GetString();
        return text is not null;
    }

    /// <summary>The named field's whole number.</summary>
    private static bool TryReadWhole(ref Utf8JsonReader json, int field, out long value)
    {
        value = 0;
        if (!IsNamed(ref json, field) || !json.Read() || json.TokenType != JsonTokenType.Number) return false;

        return json.TryGetInt64(out value);
    }

    /// <summary>Whether the next token is the field that belongs at this place, its name unescaped.</summary>
    private static bool IsNamed(ref Utf8JsonReader json, int field) =>
        json.Read() && json.TokenType == JsonTokenType.PropertyName && !json.ValueIsEscaped
        && json.ValueSpan.SequenceEqual(Names[field]);
}
