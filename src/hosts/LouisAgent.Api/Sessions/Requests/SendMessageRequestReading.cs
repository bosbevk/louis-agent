using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Sessions;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Sessions.Requests;

/// <summary>
/// How the API reads a message's cause: a visitor's message carries none, and the host's holds to the same rule as
/// every other tag, so what it names stays short and printable.
/// </summary>
/// <remarks>
/// Extension methods over the shared <see cref="SendMessageRequest"/>, as <see cref="CreateSessionRequestReading"/>
/// does for its request: the record is the wire's and holds only data.
/// </remarks>
internal static class SendMessageRequestReading
{
    /// <summary>
    /// Why the message's cause is refused, naming the field; none for a message with no cause or one that is fine.
    /// </summary>
    public static string? CauseRefusal(this SendMessageRequest request, ApiLimits limits, bool fromAVisitor)
    {
        if (request.Cause is not { } cause) return null;
        if (fromAVisitor) return MessageText.Format(ApiUserText.VisitorCause);
        if (cause.Length <= limits.TagLength && !cause.Any(char.IsControl)) return null;

        var tooLong = new InvalidTagHoles("cause", limits.TagLength);
        return MessageText.Format(ApiUserText.InvalidTag, tooLong);
    }
}
