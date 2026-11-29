namespace LouisAgent.Api.Sessions.Facts;

/// <summary>
/// Tells a library outside the API what it may know of a chat, by its id (F7.3): whether it is there, whether it's a
/// visitor's, and its tags. The sessions themselves stay the API's own.
/// </summary>
/// <remarks>
/// A Facade over a Separated Interface (Refactoring.Guru, Fowler): the budgets' ask routes need three facts of a chat,
/// and the sessions that hold them are internal to the API, so one small public seam answers them. Louis's pick
/// (F7.3), over letting the budgets library see the API's internals and over writing the facts onto each ask.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/facade">Refactoring.Guru: Facade</seealso>
/// <seealso href="https://martinfowler.com/eaaCatalog/separatedInterface.html">Fowler: Separated Interface</seealso>
public interface IChatFacts
{
    /// <summary>The chat's facts; none for a chat nobody opened, or one that is gone.</summary>
    Task<ChatFacts?> FindAsync(string session, CancellationToken cancellationToken = default);
}
