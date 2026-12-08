using System.Security.Cryptography;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Messages;
using LouisAgent.Core.Config.Settings.Agent;

namespace LouisAgent.Core.Audit.Hashing;

/// <summary>
/// The key a host's audit record hashes values under, and the short id that names it on a line. It is the key the
/// host configured, else the one made for this process, and it is never logged or written.
/// </summary>
/// <remarks>
/// Each key is split with HKDF under two labels, one for values and one for the id, so a line's id is never the hash
/// of any value and gives no part of the key away (RFC 5869 §3.2).
/// </remarks>
/// <seealso href="https://www.rfc-editor.org/rfc/rfc5869">RFC 5869: HKDF</seealso>
public sealed class AuditHashKey
{
    private const int ValuesKeyBytes = 32;
    private const int IdBytes = 8;
    private static readonly byte[] ValuesLabel = "audit argument values"u8.ToArray();
    private static readonly byte[] IdLabel = "audit hash key id"u8.ToArray();

    private readonly byte[] _values;

    private AuditHashKey(byte[] key, AuditHashKeySource source)
    {
        _values = HKDF.DeriveKey(HashAlgorithmName.SHA256, key, ValuesKeyBytes, info: ValuesLabel);
        Id = Convert.ToHexStringLower(HKDF.DeriveKey(HashAlgorithmName.SHA256, key, IdBytes, info: IdLabel));
        Source = source;
        // Only the two keys split from it are kept, so the key itself leaves memory here.
        CryptographicOperations.ZeroMemory(key);
    }

    /// <summary>The key made for this process from the system's secure generator, the same for every engine.</summary>
    public static AuditHashKey Process { get; } =
        new(RandomNumberGenerator.GetBytes(AuditHashKeySetting.FewestBytes), AuditHashKeySource.MadeForProcess);

    /// <summary>The id that names this key on a line: 16 hex characters.</summary>
    public string Id { get; }

    /// <summary>Whether the host configured this key, or it was made for this process.</summary>
    public AuditHashKeySource Source { get; }

    /// <summary>
    /// The key the host's settings name, else the process's own. A key that is set but can't be used is refused,
    /// never swapped for the process's.
    /// </summary>
    public static AuditHashKey Of(AgentOptions options)
    {
        if (options.AuditHashKey is not { } setting) return Process;
        if (!AuditHashKeySetting.TryRead(setting, out byte[] key))
            throw new InvalidOperationException(MessageText.Format(ConfigErrorMessage.AuditHashKeyUnusable));
        return new AuditHashKey(key, AuditHashKeySource.Configured);
    }

    /// <summary>The keyed hash of these bytes, as 64 lower-case hex characters.</summary>
    public string Hash(ReadOnlySpan<byte> value) => Convert.ToHexStringLower(HashBytes(value));

    /// <summary>A value's keyed hash as bytes, for a hash taken over other hashes.</summary>
    internal byte[] HashBytes(ReadOnlySpan<byte> value) => HMACSHA256.HashData(_values, value);

    /// <summary>A keyed hash fed in pieces, so a value made of many parts is never copied whole first.</summary>
    internal IncrementalHash Incremental() => IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, _values);
}
