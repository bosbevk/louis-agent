using LouisAgent.Core.Sessions.SubSessions;

namespace LouisAgent.Core.Sessions.Replay.Store;

/// <summary>
/// What a recording holds for an ask: the value the seam answered or the failure's text it showed the agent, never
/// both and never neither. <see cref="OrThrow"/> is the replay's answer: the value, or the same kind of exception the
/// agent saw, built by the seam from the recorded text.
/// </summary>
public abstract record ReplayAnswer<T>
{
    /// <summary>Only the two kinds below are answers.</summary>
    private ReplayAnswer()
    {
    }

    /// <summary>The recorded value; throws <paramref name="failure"/>(the recorded text) when the recording is a failure.</summary>
    public abstract T OrThrow(Func<string, Exception> failure);

    /// <summary>The seam answered, with this value.</summary>
    public sealed record Answered(T Value) : ReplayAnswer<T>
    {
        /// <summary>The starts of the sessions the asked call opened while it answered; none for most asks.</summary>
        public IReadOnlyList<SubSessionEvent> SubSessionStarts { get; init; } = [];

        /// <summary>The value, since nothing failed.</summary>
        public override T OrThrow(Func<string, Exception> failure) => Value;
    }

    /// <summary>The seam failed, and showed the agent this text.</summary>
    public sealed record Failed(string Error) : ReplayAnswer<T>
    {
        /// <summary>Throws the seam's kind of exception again, with the recorded text.</summary>
        public override T OrThrow(Func<string, Exception> failure) => throw failure(Error);
    }
}
