using LouisAgent.Core.Agent.Turns;

namespace LouisAgent.Core.Agent;

/// <summary>
/// Names one chat, so what belongs to a chat can be kept apart from every other chat's by a part that serves them all.
/// Each <see cref="Conversation" /> holds one for its whole life.
/// </summary>
/// <remarks>
/// Ambient Context, read from the running turn's scope as the skill tools read their chat: a tool shared by every chat
/// of an engine has only a call's arguments, and this is how it learns which chat is asking.
/// </remarks>
public sealed class ChatKey
{
    /// <summary>Made by a conversation, one each.</summary>
    internal ChatKey()
    {
    }

    /// <summary>The key of the chat whose turn is running; none outside a turn.</summary>
    public static ChatKey? Current => TurnTools.Current?.Chat.Key;
}
