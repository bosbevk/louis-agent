using System.Text.Json;
using System.Text.Json.Serialization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes.Records;

namespace LouisAgent.Core.Audit.Records.Arguments;

/// <summary>
/// The keys a call sent that its tool doesn't declare, kept as hashes alone, so a stray key's name, which can hold
/// anything, never reaches the record. Two calls with the same stray names share <see cref="NamesHash"/>.
/// </summary>
/// <param name="Count">How many such keys there were.</param>
/// <param name="NamesHash">The keyed hash over their names' hashes, in order.</param>
/// <param name="Hash">The keyed hash over each name's hash followed by its value's, in the same order.</param>
/// <param name="Bytes">How many bytes the names and values held.</param>
public sealed record UndeclaredArguments(int Count, string NamesHash, string Hash, long Bytes) : IJsonOnDeserialized
{
    /// <summary>Refuses a summary that names no key or holds something other than hashes.</summary>
    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Count > 0 && Bytes >= 0 && AuditArgument.IsHash(NamesHash) && AuditArgument.IsHash(Hash)) return;
        var shape = new ArgumentShapeUnknownHoles("undeclared");
        throw new JsonException(MessageText.Format(AuditErrorMessage.ArgumentShapeUnknown, shape));
    }
}
