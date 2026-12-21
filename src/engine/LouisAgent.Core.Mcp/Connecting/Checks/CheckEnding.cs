namespace LouisAgent.Core.Mcp.Connecting.Checks;

/// <summary>
/// Tells whether a failure is one a check of the way out ended a request with: a key that isn't approved, a token
/// not given, or a token the server refused. Their words are ours, and hold no address and no token.
/// </summary>
internal static class CheckEnding
{
    /// <summary>Whether this failure is one of those endings.</summary>
    public static bool Includes(Exception failure) =>
        failure is CertificateNotApprovedException or TokenNotGivenException or TokenRefusedException;
}
