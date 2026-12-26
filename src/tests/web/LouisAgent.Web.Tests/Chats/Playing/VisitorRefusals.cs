using System.Net;
using System.Text;

namespace LouisAgent.Web.Tests.Chats.Playing;

/// <summary>
/// How the API turns a visitor away, each with its status, its kind and its own words, as <c>VisitorLimits</c> and the
/// open door send them, and a proxy's bare 429 that says nothing of the API's.
/// </summary>
internal static class VisitorRefusals
{
    /// <summary>What the API says once a chat has had its messages.</summary>
    public const string ChatIsFullWords = "This chat has reached its 50 messages. Start a new chat to carry on.";

    /// <summary>What the API says of a message over the length.</summary>
    public const string TooLongWords = "That message is too long for this chat. Send a shorter one.";

    /// <summary>What the open door says once the day's chats are used up.</summary>
    public const string DaysCapWords =
        "The guide answers 5 conversations a day from one address, and this address has had them. " +
        "Try again tomorrow, or sign in.";

    /// <summary>The 429 for a message past the chat's count.</summary>
    public static HttpResponseMessage ChatIsFull() => LimitReached(ChatIsFullWords);

    /// <summary>The 413 for a message over the length.</summary>
    public static HttpResponseMessage TooLong() => Refusal(HttpStatusCode.RequestEntityTooLarge,
        $$$"""{"type":"error","error":{"type":"request_too_large","message":"{{{TooLongWords}}}"}}""");

    /// <summary>The 429 for a chat opened past the day's cap, of the same kind as a full chat's.</summary>
    public static HttpResponseMessage DaysCap() => LimitReached(DaysCapWords);

    /// <summary>A 429 from something in front of the API, with a page and none of the API's words.</summary>
    public static HttpResponseMessage FromAProxy() => new(HttpStatusCode.TooManyRequests)
    {
        Content = new StringContent("<html>slow down</html>", Encoding.UTF8, "text/html")
    };

    /// <summary>
    /// A 429 from a gateway that sends its errors in the API's shape, with a type of its own, or with none.
    /// </summary>
    public static HttpResponseMessage FromAGateway(bool withItsOwnType) => Refusal(HttpStatusCode.TooManyRequests,
        withItsOwnType
            ? """{"type":"error","error":{"type":"quota_exceeded","message":"Slow down."}}"""
            : """{"type":"error","error":{"message":"Slow down."}}""");

    /// <summary>The one shape and kind both limits' 429s have, so only their words differ.</summary>
    private static HttpResponseMessage LimitReached(string words) => Refusal(HttpStatusCode.TooManyRequests,
        $$$"""{"type":"error","error":{"type":"rate_limit_error","message":"{{{words}}}"}}""");

    /// <summary>A refusal with this body as JSON.</summary>
    private static HttpResponseMessage Refusal(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };
}
