namespace LouisAgent.Core.Config.Settings.Agent;

/// <summary>
/// What <c>Agent:AuditHashKey</c> may hold: base64 of 32 to 64 bytes. The settings' check and the audit's key both
/// read a key through it, so the two can't disagree on what a usable one is.
/// </summary>
public static class AuditHashKeySetting
{
    /// <summary>The fewest bytes a key may have: as long as the hash it keys.</summary>
    public const int FewestBytes = 32;

    /// <summary>The most bytes a key may have: one block of SHA-256, past which a key adds no strength.</summary>
    public const int MostBytes = 64;

    /// <summary>The key's bytes from its setting, when it is base64 of an allowed length.</summary>
    public static bool TryRead(string setting, out byte[] key)
    {
        // A buffer of the most bytes allowed refuses a longer key before any of it is kept.
        Span<byte> buffer = stackalloc byte[MostBytes];
        bool read = Convert.TryFromBase64String(setting, buffer, out int written) && written >= FewestBytes;
        key = read ? buffer[..written].ToArray() : [];
        buffer.Clear();
        return read;
    }
}
