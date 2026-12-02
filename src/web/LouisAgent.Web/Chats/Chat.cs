using LouisAgent.Web.Usage;

namespace LouisAgent.Web.Chats;

/// <summary>A chat as the browser keeps it; the server only holds the session (and loses it on restart).</summary>
public sealed class Chat
{
    public required string SessionId { get; init; }

    /// <summary>
    /// The secret a visitor's chat answers to, kept in this browser alone; none for a chat opened with a key or by a
    /// signed-in person.
    /// </summary>
    public string? Secret { get; init; }
    public string Title { get; set; } = "New chat";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;
    public List<Turn> Turns { get; init; } = [];

    /// <summary>The API no longer knows this session, so the chat can be read but not continued.</summary>
    public bool Ended { get; set; }

    /// <summary>Pinned to the top of a sidebar.</summary>
    public bool Favourite { get; set; }

    /// <summary>Moved out of the recent chats; still opens and continues.</summary>
    public bool Archived { get; set; }

    /// <summary>
    /// The chat's usage: the sum of its turns'. Added up here, not asked of the API, as the browser keeps the
    /// chat after the API's session is gone.
    /// </summary>
    public TurnUsage? Usage() =>
        Turns.Select(t => t.Usage).OfType<TurnUsage>().Aggregate((TurnUsage?)null, (total, usage) => total is null ? usage : total + usage);
}
