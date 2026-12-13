using LouisAgent.Abstractions.Packs;

namespace LouisAgent.Abstractions.Sessions;

/// <summary>
/// Who a turn runs as, as the tools in it can read it: the session's identity, by name, whether that identity is a
/// demonstration, so a tool that acts for a business (the leads pack's) can tell a demonstration's request from a
/// real one without being told by the model, whether the turn is a visitor's, who may approve nothing, and whether it
/// may run other agents only on the host's default pair.
/// </summary>
/// <remarks>
/// Ambient context, held in an <see cref="AsyncLocal{T}"/> as the visitor's place (<c>UserPlace</c>) is: the host
/// that runs a turn sets it around the turn, and a tool reads it, so neither the tool's arguments nor the model carry
/// it, and a pack still names no identity. None outside a turn.
/// </remarks>
/// <param name="Name">The identity's name, as the catalogue knows it.</param>
/// <param name="IsDemonstration">
/// Whether the identity says it's a demonstration (<see cref="IAgentIdentity.IsDemonstration"/>).
/// </param>
/// <param name="EndsEachAnswerWith">
/// The tool each answer ends with (<see cref="IAgentIdentity.EndsEachAnswerWith"/>), if the identity names one.
/// </param>
/// <param name="StopsOn">
/// The messages after which an answer owes no closing tool (<see cref="IAgentIdentity.StopsOn"/>), if any.
/// </param>
public sealed record TurnIdentity(
    string Name,
    bool IsDemonstration,
    string? EndsEachAnswerWith = null,
    IReadOnlyList<string>? StopsOn = null)
{
    private static readonly AsyncLocal<TurnIdentity?> CurrentIdentity = new();

    /// <summary>
    /// The turn is a visitor's: someone the host let in without a key, who may approve nothing an owner controls. The
    /// host sets it once, from how the session was opened, never from a name or the screen.
    /// </summary>
    public bool IsVisitor { get; init; }

    /// <summary>
    /// The turn may run other agents only on the host's default model and effort. The host sets it once, from how the
    /// session was opened, and every agent the turn asks is opened held too.
    /// </summary>
    public bool HeldToTheDefault { get; init; }

    /// <summary>The identity's name, when it has one; a blank name is none.</summary>
    public string? KnownName => string.IsNullOrWhiteSpace(Name) ? null : Name;

    /// <summary>Who the running turn runs as; none outside a turn.</summary>
    public static TurnIdentity? Current => CurrentIdentity.Value;

    /// <summary>Who a session in this identity runs as.</summary>
    public static TurnIdentity Of(IAgentIdentity identity) =>
        new(identity.Name, identity.IsDemonstration, identity.EndsEachAnswerWith, StopsOf(identity));

    /// <summary>An identity's stops; none stays none, so two turns of an identity without stops stay equal.</summary>
    private static IReadOnlyList<string>? StopsOf(IAgentIdentity identity) =>
        identity.StopsOn.Count == 0 ? null : identity.StopsOn;

    /// <summary>Runs what follows as this identity, until the scope ends and the one before comes back.</summary>
    public static IDisposable Use(TurnIdentity? identity)
    {
        var previous = CurrentIdentity.Value;
        CurrentIdentity.Value = identity;
        return new Restore(previous);
    }

    /// <summary>Puts the identity before back.</summary>
    private sealed class Restore(TurnIdentity? previous) : IDisposable
    {
        /// <summary>The scope ends.</summary>
        public void Dispose() => CurrentIdentity.Value = previous;
    }
}
