using System.Net;
using LouisAgent.Core.Mcp.Connecting.Checks.Challenges;
using LouisAgent.Core.Mcp.Tests.Servers.Credentials;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Checks.Challenges;

/// <summary>
/// A server's challenge gives its error code only when it is one RFC 6750 names, read from the Bearer challenge's own
/// parameter. Any other text of the server's, a seeded token among it, never gets out.
/// </summary>
public class BearerChallengeTests
{
    /// <summary>The error code comes from the Bearer challenge's own parameter, quoted or not.</summary>
    [TestCase("Bearer error=\"insufficient_scope\", scope=\"tools:call\"", "insufficient_scope")]
    [TestCase("Bearer realm=\"gate\", error_description=\"bad, error=fake\", error=\"invalid_token\"", "invalid_token")]
    [TestCase("Bearer error=invalid_token", "invalid_token")]
    [TestCase("Bearer error=\"invalid_request\"", "invalid_request")]
    [TestCase("Bearer realm=\"gate\"", null)]
    [TestCase("Basic error=\"invalid_token\"", null)]
    public void TheErrorCode_IsReadFromTheBearerChallenge(string challenge, string? error) =>
        Assert.That(ErrorCodeOf(challenge), Is.EqualTo(error));

    /// <summary>
    /// A code that isn't one of RFC 6750's, plain or not, is the server's own text, so it is left out, a seeded token
    /// in it too.
    /// </summary>
    [TestCase("Bearer error=\"not <plain>\"")]
    [TestCase("Bearer error=\"something_else\"")]
    [TestCase($"Bearer error=\"{RecordingTokens.Seeded}\"")]
    public void ACodeThatIsNotKnown_IsLeftOut(string challenge) => Assert.That(ErrorCodeOf(challenge), Is.Null);

    /// <summary>A code of ten thousand characters is left out whole, and is not cut and kept.</summary>
    [Test]
    public void AVeryLongCode_IsLeftOut() =>
        Assert.That(ErrorCodeOf($"Bearer error=\"{new string('a', 10_000)}\""), Is.Null);

    /// <summary>What the first Bearer challenge of a reply gives as its error code.</summary>
    private static string? ErrorCodeOf(string challenge)
    {
        using var reply = new HttpResponseMessage(HttpStatusCode.Unauthorized);
        reply.Headers.TryAddWithoutValidation("WWW-Authenticate", challenge);
        return BearerChallenge.ErrorCodeOf(reply.Headers.WwwAuthenticate);
    }
}
