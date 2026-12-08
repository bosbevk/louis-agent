using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using LouisAgent.Core.Audit.Records.Arguments;

namespace LouisAgent.Core.Agent.Audit.Arguments;

/// <summary>
/// One argument's value as the audit hashes it: its kind, the bytes its hash is taken over, and its text when it is
/// a string or a flag. Reading a value never throws: one .NET can't read is unreadable.
/// </summary>
/// <param name="Kind">What kind of JSON value it was.</param>
/// <param name="Bytes">The bytes its hash is taken over.</param>
/// <param name="Counted">Whether the record says how many bytes those were; never for a flag or a fixed label.</param>
/// <param name="Text">The text of a string or a flag, which a marked value may keep.</param>
internal sealed record AuditValueBytes(AuditValueKind Kind, byte[] Bytes, bool Counted, string? Text = null)
{
    /// <summary>What a value with no JSON bytes of its own is hashed as, so its hash says nothing about it.</summary>
    private static readonly byte[] NoBytesLabel = "audit value with no bytes"u8.ToArray();

    /// <summary>A value with no bytes of its own: a default element, or an object that isn't JSON.</summary>
    private static AuditValueBytes NoBytes { get; } = new(AuditValueKind.Unreadable, NoBytesLabel, Counted: false);

    /// <summary>A value as the tool was handed it, read as JSON with the options the tool reads it with.</summary>
    public static AuditValueBytes Of(object? value, JsonSerializerOptions options)
    {
        JsonElement element;
        try
        {
            element = value is JsonElement given
                ? given
                : JsonSerializer.SerializeToElement(value, value?.GetType() ?? typeof(object), options);
        }
        catch (Exception)
        {
            // A delegate or any other object JSON can't write has no bytes the audit could keep.
            return NoBytes;
        }

        return Of(element);
    }

    /// <summary>A JSON value, hashed by its kind.</summary>
    private static AuditValueBytes Of(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Null => new AuditValueBytes(AuditValueKind.Null, [], Counted: false),
            JsonValueKind.True => Flag(true),
            JsonValueKind.False => Flag(false),
            JsonValueKind.Number => new AuditValueBytes(AuditValueKind.Number, RawOf(element), Counted: true),
            JsonValueKind.String => TextOf(element),
            JsonValueKind.Object => CompactOf(element, AuditValueKind.Object),
            JsonValueKind.Array => CompactOf(element, AuditValueKind.Array),
            _ => NoBytes
        };

    /// <summary>A flag, hashed as its word.</summary>
    private static AuditValueBytes Flag(bool flag)
    {
        string word = flag ? "true" : "false";
        return new AuditValueBytes(AuditValueKind.Boolean, Encoding.UTF8.GetBytes(word), Counted: false, word);
    }

    /// <summary>A string, hashed as the UTF-8 of its value, so two escapings of one text hash alike.</summary>
    private static AuditValueBytes TextOf(JsonElement element)
    {
        try
        {
            string text = element.GetString()!;
            return new AuditValueBytes(AuditValueKind.Text, Encoding.UTF8.GetBytes(text), Counted: true, text);
        }
        catch (Exception)
        {
            return Unreadable(element);
        }
    }

    /// <summary>An object or an array, hashed in the compact form .NET writes it in.</summary>
    private static AuditValueBytes CompactOf(JsonElement element, AuditValueKind kind)
    {
        try
        {
            var written = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(written))
                element.WriteTo(writer);
            return new AuditValueBytes(kind, written.WrittenSpan.ToArray(), Counted: true);
        }
        catch (Exception)
        {
            return Unreadable(element);
        }
    }

    /// <summary>A value .NET can't read, hashed over the raw bytes the model sent.</summary>
    private static AuditValueBytes Unreadable(JsonElement element)
    {
        byte[] raw = RawOf(element);
        return raw.Length == 0 ? NoBytes : new AuditValueBytes(AuditValueKind.Unreadable, raw, Counted: true);
    }

    /// <summary>The value's raw UTF-8 as it was sent, or none when it has none.</summary>
    private static byte[] RawOf(JsonElement element)
    {
        try
        {
            return JsonMarshal.GetRawUtf8Value(element).ToArray();
        }
        catch (Exception)
        {
            return [];
        }
    }
}
