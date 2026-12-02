using LouisAgent.Api.Sessions.Owners;

namespace LouisAgent.Api.Sessions.Facts;

/// <summary>
/// Tells a library outside the API what it may know of a chat, by its id and for its caller: whether it is there and
/// theirs, whether it's a visitor's, and its tags. The sessions themselves stay the API's own.
/// </summary>
/// <remarks>
/// A Facade over a Separated Interface (Refactoring.Guru, Fowler): the budgets' ask routes need three facts of a chat,
/// and the sessions that hold them are internal to the API, so one small public seam answers them.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/facade">Refactoring.Guru: Facade</seealso>
/// <seealso href="https://martinfowler.com/eaaCatalog/separatedInterface.html">Fowler: Separated Interface</seealso>
public interface IChatFacts
{
    /// <summary>
    /// The chat's facts, for a caller it answers to; none for a chat nobody opened, one that is gone, or someone
    /// else's.
    /// </summary>
    Task<ChatFacts?> FindAsync(string session, SessionCaller caller, CancellationToken cancellationToken = default);
}
