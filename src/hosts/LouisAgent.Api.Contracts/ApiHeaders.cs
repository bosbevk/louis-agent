namespace LouisAgent.Api.Contracts;

/// <summary>
/// The headers the API and the framework's web agree on. The one the web sends with every call, so a sign-in cookie
/// counts only on a call the app made itself: a cross-site form carries the cookie but can't add a header. The
/// engine's key check holds the same two values; a test keeps them equal, since the engine references no contract.
/// The one a visitor's call carries their chat's secret in. And the one the API answers a turn with when the engine
/// paced its words.
/// </summary>
public static class ApiHeaders
{
    /// <summary>The header's name.</summary>
    public const string RequestedWith = "X-Requested-With";

    /// <summary>The value the framework's web sends.</summary>
    public const string RequestedWithWeb = "LouisAgent.Web";

    /// <summary>
    /// The header a visitor's call to their chat carries its secret in, the one the chat was given when it opened, so
    /// the chat answers to nobody else.
    /// </summary>
    public const string ChatSecret = "X-Chat-Secret";

    /// <summary>
    /// The header on a turn's answer that says the engine already paced its words, so a page leaves its own
    /// pacer off and the words are paced once.
    /// </summary>
    public const string StreamPaced = "Stream-Paced";

    /// <summary>Its one value: the words were paced.</summary>
    public const string StreamPacedOn = "on";
}
