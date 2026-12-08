using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Audit.Integrity.Reading;

/// <summary>
/// The one way a line's record is read back: as a kind this build knows, in its one shape, or not at all, with why.
/// Recovery and the verifier both ask it, so neither can be more lenient than the other.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0049-nothing-is-compatible-before-a-sale.md">ADR 0049: nothing is backward compatible before a sale</seealso>
public static class AuditEventReader
{
    /// <summary>Reads a record's bytes as a line holds them, or says why it can't be read.</summary>
    public static bool TryRead(ReadOnlySpan<byte> record, [NotNullWhen(true)] out AuditEvent? read,
        [NotNullWhen(false)] out string? reason)
    {
        try
        {
            read = JsonSerializer.Deserialize<AuditEvent>(record, AuditJson.Options);
            reason = read is null ? MessageText.Format(AuditErrorMessage.RecordNotAnObject) : null;
        }
        catch (Exception failure) when (failure is JsonException or NotSupportedException)
        {
            read = null;
            reason = failure.Message;
        }

        return read is not null;
    }
}
