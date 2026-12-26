using System.Text.Json.Serialization;
using LouisAgent.Choices;

namespace LouisAgent.Web.Chats.Playing;

/// <summary>
/// Why the API took no message, when the visitor can do something about it. The browser keeps it with the chat by its
/// wire name, never its number.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
[JsonConverter(typeof(JsonStringEnumConverter<MessageRefusal>))]
public enum MessageRefusal
{
    /// <summary>The chat has had its messages, so only a new one takes more.</summary>
    [WireName("chat-is-full")] ChatIsFull,

    /// <summary>The message is too long; a shorter one goes in the same chat.</summary>
    [WireName("too-long")] TooLong
}
