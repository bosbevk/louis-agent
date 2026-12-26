namespace LouisAgent.Web.Chats.Playing;

/// <summary>Why the API took no message, when the visitor can do something about it.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum MessageRefusal
{
    /// <summary>The chat has had its messages, so only a new one takes more.</summary>
    ChatIsFull,

    /// <summary>The message is too long; a shorter one goes in the same chat.</summary>
    TooLong
}
