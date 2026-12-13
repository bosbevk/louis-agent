using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Audit.Decisions;

/// <summary>
/// A chat's answers given in this process, each held with who gave it and when until it joins the chat's history, and
/// from then until it is on the record. An answer read back from a saved history was never given here, so it holds
/// none, and an answer dropped before it joined never goes on the record.
/// </summary>
internal sealed class GivenAnswers
{
    /// <summary>The answers given that haven't joined the history yet, by the object the chat will send.</summary>
    private readonly Dictionary<ToolApprovalResponseContent, GivenAnswer> _waiting =
        new(ReferenceEqualityComparer.Instance);

    /// <summary>The answers that joined the history and aren't on the record yet, in the order they joined.</summary>
    private readonly List<GivenAnswer> _unrecorded = [];

    /// <summary>Held while either is read or changed, since a host answers outside the chat's turn.</summary>
    private readonly Lock _gate = new();

    /// <summary>The answers that took effect and wait for the record, in the order they did.</summary>
    public IReadOnlyList<GivenAnswer> Unrecorded
    {
        get
        {
            lock (_gate) return [.. _unrecorded];
        }
    }

    /// <summary>Holds who gave this answer and when, until the answer joins the history; gives the answer back.</summary>
    public ToolApprovalResponseContent Keep(ToolApprovalResponseContent answer, GivenAnswer given)
    {
        lock (_gate) _waiting[answer] = given;
        return answer;
    }

    /// <summary>Forgets every answer that hasn't joined the history, as when a set is written over.</summary>
    public void Drop()
    {
        lock (_gate) _waiting.Clear();
    }

    /// <summary>Notes each answer given here among these messages as having taken effect, for the record.</summary>
    public void Joined(IEnumerable<ChatMessage> messages)
    {
        lock (_gate)
        {
            // Found by the very object the chat sends, never by its request's id, so a history brought back, or
            // another chat's, never matches.
            foreach (var answer in messages.SelectMany(message => message.Contents)
                         .OfType<ToolApprovalResponseContent>())
            {
                if (!_waiting.Remove(answer, out GivenAnswer? given)) continue;
                _unrecorded.Add(given);
            }
        }
    }

    /// <summary>The answer is on the record.</summary>
    public void Recorded(GivenAnswer given)
    {
        lock (_gate) _unrecorded.Remove(given);
    }
}
