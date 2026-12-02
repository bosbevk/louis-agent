namespace LouisAgent.SessionStream.Wire.Requests.Skills;

/// <summary>
/// The part of a draft's hash a person reads on the card and types after /approve: its first characters, the same on
/// the engine's side and the chat's, so the two never show different versions of one draft.
/// </summary>
public static class ShortHash
{
    /// <summary>How many characters it is, and the fewest a typed hash may have.</summary>
    public const int Length = 8;

    /// <summary>The short form of this hash; one already shorter is itself.</summary>
    public static string Of(string hash) => hash.Length > Length ? hash[..Length] : hash;
}
