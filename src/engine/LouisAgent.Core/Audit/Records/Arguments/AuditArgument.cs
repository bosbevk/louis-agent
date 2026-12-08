using System.Text.Json;
using System.Text.Json.Serialization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes.Records;

namespace LouisAgent.Core.Audit.Records.Arguments;

/// <summary>
/// One argument of a call as the record keeps it: its value readable, cut, or only its keyed hash, never more than
/// its tool marked readable. A line holding an entry of any other shape doesn't read.
/// </summary>
/// <param name="Name">The argument's name, as its tool declares it.</param>
/// <param name="Kind">What kind of JSON value it was.</param>
/// <param name="Value">What is kept readable: a marked text, cut to the host's limit, or a marked flag.</param>
/// <param name="Hash">The keyed hash of the whole value, when it isn't kept whole.</param>
/// <param name="Bytes">How many bytes the hash was taken over; none for a flag or a value with no bytes.</param>
public sealed record AuditArgument(
    string Name,
    AuditValueKind Kind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Value = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Hash = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    long? Bytes = null) : IJsonOnDeserialized
{
    /// <summary>A keyed hash's length: 32 bytes as hex.</summary>
    internal const int HashLength = 64;

    /// <summary>Refuses an entry whose fields don't make one of the shapes the record writes.</summary>
    void IJsonOnDeserialized.OnDeserialized()
    {
        if (IsWellShaped) return;
        var shape = new ArgumentShapeUnknownHoles(Name);
        throw new JsonException(MessageText.Format(AuditErrorMessage.ArgumentShapeUnknown, shape));
    }

    /// <summary>Whether the fields make one of the shapes the record writes for this kind.</summary>
    private bool IsWellShaped =>
        Name.Length > 0 && (Hash is null || IsHash(Hash)) && Bytes is null or >= 0 &&
        (Bytes is null || Hash is not null)
        && Kind switch
        {
            AuditValueKind.Null => Value is null && Hash is null,
            AuditValueKind.Boolean => Bytes is null &&
                                      (Value is null ? Hash is not null : Value is "true" or "false" && Hash is null),
            AuditValueKind.Text => Value is not null || Hash is not null,
            AuditValueKind.Unreadable => Value is null && Hash is not null,
            _ => Value is null && Hash is not null && Bytes is not null
        };

    /// <summary>Whether a text is a keyed hash: 64 lower-case hex characters.</summary>
    internal static bool IsHash(string text) =>
        text.Length == HashLength && text.All(letter => char.IsAsciiHexDigitLower(letter) || char.IsAsciiDigit(letter));
}
