using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace LouisAgent.Api.Sessions.Owners;

/// <summary>
/// Who a chat answers to besides the key: the signed-in person who opened it, or the visitor who holds its secret,
/// kept only as a hash; a chat only the key opened answers to the key alone.
/// </summary>
/// <param name="UserId">The signed-in person who opened it; none for any other chat.</param>
/// <param name="SecretHash">The hash of a visitor's chat's secret; none for any other chat.</param>
internal sealed record ChatOwner(string? UserId = null, string? SecretHash = null)
{
    /// <summary>A chat only the key reaches.</summary>
    public static readonly ChatOwner KeyOnly = new();

    /// <summary>A chat a signed-in person opened.</summary>
    public static ChatOwner Person(string userId) => new(userId);

    /// <summary>A visitor's chat, with the secret it hands back once; only its hash is kept.</summary>
    public static ChatOwner Visitor(out string secret)
    {
        secret = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SecretBytes));
        return new ChatOwner(SecretHash: HashOf(secret));
    }

    /// <summary>Whether the chat answers to this caller.</summary>
    public bool AnswersTo(SessionCaller caller)
    {
        if (caller.Keyed) return true;
        if (UserId is not null) return caller.UserId == UserId;
        if (SecretHash is null || caller.Secret is null) return false;
        // Compared in fixed time, so how long a wrong secret takes says nothing of the right one.
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(HashOf(caller.Secret)),
            Encoding.ASCII.GetBytes(SecretHash));
    }

    /// <summary>How many random bytes a visitor's secret is made of.</summary>
    private const int SecretBytes = 32;

    /// <summary>A secret as it is kept: its SHA-256, in hex.</summary>
    private static string HashOf(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
}
