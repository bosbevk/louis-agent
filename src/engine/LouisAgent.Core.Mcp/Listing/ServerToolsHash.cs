using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Listing;

/// <summary>
/// What a person copies into a server's settings to say they read its tools: one hash over every word, schema and hint
/// of the tools the settings name. A server that changes any of them has another hash, so its tools are read again.
/// </summary>
/// <param name="Value">The SHA-256, as 64 lowercase hex characters.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
public sealed record ServerToolsHash(string Value)
{
    // Says what the bytes are and in which form, so they never hash as anything else. Another form takes another number.
    private static ReadOnlySpan<byte> Label => "LouisAgent.Mcp.ServerTools.v1\n"u8;

    /// <summary>Refuses a text that is no Unicode, which would otherwise hash as another such text does.</summary>
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// The hash of the named tools in a server's list, whatever the order of either. A tool nobody named doesn't count,
    /// and a named one that is missing, or listed twice, gives a hash that no whole list has.
    /// </summary>
    /// <param name="listed">The server's list.</param>
    /// <param name="named">The server's own names of the tools that count, as the settings hold them.</param>
    /// <exception cref="ArgumentException">A tool's title or description is no Unicode.</exception>
    /// <exception cref="InvalidOperationException">A text in a tool's schema is no Unicode.</exception>
    public static ServerToolsHash Of(IEnumerable<Tool> listed, IEnumerable<string> named)
    {
        ILookup<string, Tool> byName = listed.ToLookup(tool => tool.Name, StringComparer.Ordinal);
        string[] names = [.. named.Order(StringComparer.Ordinal)];

        // Every part says how long it is or what comes after it, so no two lists are ever written the same.
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(Label);
        AddCount(sha, names.Length);
        foreach (string name in names)
        {
            AddText(sha, name);
            AddCount(sha, byName[name].Count());
            foreach (Tool tool in byName[name]) AddTool(sha, tool);
        }

        return new ServerToolsHash(Convert.ToHexStringLower(sha.GetHashAndReset()));
    }

    /// <summary>Whether this is the hash a person wrote down, in capitals or with space around it too.</summary>
    public bool Matches(string? written) => string.Equals(Value, written?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// One tool, all but its name. MCP has a place for a title on the tool and another among its hints, and a reader
    /// may show either, so both count, each in its own place.
    /// </summary>
    private static void AddTool(IncrementalHash sha, Tool tool)
    {
        AddText(sha, tool.Title);
        AddText(sha, tool.Description);
        AddSchema(sha, tool.InputSchema);
        AddSchema(sha, tool.OutputSchema);

        ToolAnnotations? hints = tool.Annotations;
        AddText(sha, hints?.Title);
        AddHint(sha, hints?.ReadOnlyHint);
        AddHint(sha, hints?.DestructiveHint);
        AddHint(sha, hints?.IdempotentHint);
        AddHint(sha, hints?.OpenWorldHint);
    }

    /// <summary>A hint: 0 when it wasn't given, 1 for false and 2 for true.</summary>
    private static void AddHint(IncrementalHash sha, bool? hint) => AddMark(sha, hint switch
    {
        null => 0,
        false => 1,
        true => 2,
    });

    /// <summary>A schema: 0 when it wasn't given, else 1 and its value.</summary>
    private static void AddSchema(IncrementalHash sha, JsonElement? schema)
    {
        AddMark(sha, schema is null ? (byte)0 : (byte)1);
        if (schema is { } given) AddValue(sha, given);
    }

    /// <summary>
    /// A JSON value: a letter for its kind, then what it holds. An object's properties keep their order and a number
    /// its digits, since a model is sent both as they stand; a text counts by its letters, however they were escaped.
    /// </summary>
    private static void AddValue(IncrementalHash sha, JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                AddObject(sha, value);
                break;
            case JsonValueKind.Array:
                AddMark(sha, (byte)'a');
                AddCount(sha, value.GetArrayLength());
                foreach (JsonElement item in value.EnumerateArray()) AddValue(sha, item);
                break;
            case JsonValueKind.String:
                AddMark(sha, (byte)'s');
                AddText(sha, value.GetString());
                break;
            case JsonValueKind.Number:
                AddMark(sha, (byte)'n');
                AddText(sha, value.GetRawText());
                break;
            case JsonValueKind.True:
                AddMark(sha, (byte)'t');
                break;
            case JsonValueKind.False:
                AddMark(sha, (byte)'f');
                break;
            default:
                AddMark(sha, (byte)'z');
                break;
        }
    }

    /// <summary>An object: how many properties it has, a name given twice counted twice, then each in turn.</summary>
    private static void AddObject(IncrementalHash sha, JsonElement value)
    {
        JsonProperty[] properties = [.. value.EnumerateObject()];
        AddMark(sha, (byte)'o');
        AddCount(sha, properties.Length);
        foreach (JsonProperty property in properties)
        {
            AddText(sha, property.Name);
            AddValue(sha, property.Value);
        }
    }

    /// <summary>A text: 0 when there is none, else 1, how many bytes it has, and its UTF-8.</summary>
    private static void AddText(IncrementalHash sha, string? text)
    {
        AddMark(sha, text is null ? (byte)0 : (byte)1);
        if (text is null) return;

        byte[] bytes = Utf8.GetBytes(text);
        AddCount(sha, bytes.Length);
        sha.AppendData(bytes);
    }

    /// <summary>A count: eight bytes, the smallest first on every machine.</summary>
    private static void AddCount(IncrementalHash sha, long count)
    {
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, count);
        sha.AppendData(bytes);
    }

    /// <summary>One byte that says what comes next.</summary>
    private static void AddMark(IncrementalHash sha, byte mark) => sha.AppendData([mark]);
}
