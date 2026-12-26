using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Sessions;
using LouisAgent.Api.Sessions.Prompts;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Sessions.Requests;

/// <summary>
/// How the API reads a message: how long it is, and its cause, which a visitor's message never carries and the host's
/// holds to the same rule as every other tag, so what it names stays short and printable.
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

    /// <summary>
    /// How long the message is, in characters: its words, the page it carries, each window's page, and each attachment
    /// as the prompt writes it within the host's <paramref name="limits"/>.
    /// </summary>
    public static int CountCharacters(this SendMessageRequest request, ApiLimits limits) =>
        LengthOf(request.Message) + LengthOf(request.Page) +
        (request.Windows ?? []).Sum(window => LengthOf(window?.Identity) + LengthOf(window?.Page)) +
        TurnPrompt.AttachmentsOf(request, limits).Sum(attached => TurnPrompt.BlankLine.Length + attached.Length);

    /// <summary>
    /// A page's length: its address, title and text, the part of the site, the places the visitor is at, and its areas
    /// and links in the lines the prompt gives them.
    /// </summary>
    private static int LengthOf(PageRequest? page)
    {
        if (page is null) return 0;
        IEnumerable<PageAreaRequest?> places = [page.InView, page.Open, page.Selected];
        return LengthOf(page.Url) + LengthOf(page.Title) + LengthOf(page.Text) + LengthOf(page.Focus) +
               places.Sum(place => LengthOf(place?.Id) + LengthOf(place?.Heading)) +
               LengthOf(page.Areas) + LengthOf(page.Links);
    }

    /// <summary>The length of a page's areas, or its links, as the prompt lists them.</summary>
    private static int LengthOf(IEnumerable<PageAreaRequest?>? listed) =>
        PageBlock.Lines((listed ?? []).OfType<PageAreaRequest>()).Length;

    /// <summary>A text's length; one that wasn't sent has none.</summary>
    private static int LengthOf(string? text) => text?.Length ?? 0;
}
