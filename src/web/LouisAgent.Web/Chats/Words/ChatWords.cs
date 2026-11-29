using System.Net;
using LouisAgent.Web.Api;
using LouisAgent.Web.Text;

namespace LouisAgent.Web.Chats.Words;

/// <summary>
/// The words a chat writes of its own, in the app's language: a new chat's title, and an error as the page shows it.
/// </summary>
/// <remarks>
/// Text that needs no component is a plain class with its own tests, apart from the chat's runner, which keeps a
/// turn's life.
/// </remarks>
/// <param name="text">The app's words.</param>
public sealed class ChatWords(ChatText text)
{
    /// <summary>The most of a first message a title keeps.</summary>
    private const int TitleLength = 50;

    /// <summary>
    /// A chat's title: its first message on one line, else its first attachment's name, else the app's "New chat".
    /// </summary>
    public string WriteTitle(string message, List<Attachment> attachments)
    {
        string title = message.Length > 0
            ? message.ReplaceLineEndings(" ")
            : attachments.FirstOrDefault()?.Name ?? text.NewChat;
        return title.Length > TitleLength ? $"{title[..TitleLength]}…" : title;
    }

    /// <summary>
    /// An error as the page shows it: the app's words for the ones it knows, the message for the rest.
    /// </summary>
    public string Describe(Exception ex) => ex switch
    {
        AgentApiException { Status: HttpStatusCode.Unauthorized } => text.NeedsKey,
        AgentApiException { Status: HttpStatusCode.Conflict } => text.StillAnswering,
        AgentApiException api => api.Message,
        HttpRequestException => text.ApiUnreachable,
        _ => ex.Message,
    };
}
