using LouisAgent.Api.Sessions.Facts;

namespace LouisAgent.Api.Budgets.Testing.Asks;

/// <summary>
/// The API's sessions as the ask routes' tests need them (F7.3): these chats are there, and any other is gone.
/// </summary>
/// <param name="chats">The chats that are there.</param>
public sealed class KnownChats(params ChatFacts[] chats) : IChatFacts
{
    /// <summary>The chat by its id; none for one not given, as for a chat that is gone.</summary>
    public Task<ChatFacts?> FindAsync(string session, CancellationToken cancellationToken = default) =>
        Task.FromResult(chats.FirstOrDefault(chat => chat.Session == session));
}
