using System.Net;
using LouisAgent.Api.Contracts;
using LouisAgent.Web.Api;

namespace LouisAgent.Web.Chats.Playing;

/// <summary>
/// Reads from a failed message whether it was refused, and why. It is asked of a message only: opening a chat past
/// the day's cap is a 429 too, which a new chat doesn't solve.
/// </summary>
public static class MessageRefusals
{
    /// <summary>
    /// Why the message was refused; none for any other failure, a 429 from something in front of the API among them.
    /// </summary>
    public static MessageRefusal? Of(Exception failure) => failure switch
    {
        AgentApiException { Status: HttpStatusCode.TooManyRequests, Kind: ApiErrorKind.RateLimit } =>
            MessageRefusal.ChatIsFull,
        AgentApiException { Status: HttpStatusCode.RequestEntityTooLarge } => MessageRefusal.TooLong,
        _ => null
    };
}
