using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Packs.Sequences;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Sequences;
using static LouisAgent.Core.Tests.Delegation.Sequences.SequencePeer;

namespace LouisAgent.Core.Tests.Delegation.Sequences;

/// <summary>
/// What each step is given, as the sequence's <see cref="StepInput"/> says: the whole conversation so far, or only
/// the answer before. The first step always gets the first message, and one too long for a step is refused first.
/// </summary>
public class SequenceInputTests
{
    /// <summary>The steps of the sequence the tests run.</summary>
    private static readonly string[] ThreeSteps = ["testprod", "testprod.researcher", "partner:shop"];

    /// <summary>The identity that owns the sequence, which may call each of its steps.</summary>
    private static readonly FakeIdentity Triage = new("triage", calls: ThreeSteps);

    /// <summary>The identities this instance runs.</summary>
    private static readonly IReadOnlyList<IAgentIdentity> Identities =
        [Triage, new FakeIdentity("testprod", voice: "testprod/voice-en")];

    /// <summary>Runs the three steps on this first message, within these limits, and gives back the answer.</summary>
    private static async Task<string> RunAsync(SequencePeer peer, StepInput input, string firstMessage,
        DelegationLimits limits)
    {
        using var _ = TurnIdentity.Use(TurnIdentity.Of(Triage));
        var runner = new SequenceRunner(SequencePeer.Servers, Identities, "own-key", limits,
            http: new HttpClient(peer.Handler));

        return await runner.RunAsync(new AgentSequence("fix-an-error", ThreeSteps, input), firstMessage,
            TestPairs.Host.Default);
    }

    /// <summary>Runs the three steps with the input given, and gives back what each step was sent.</summary>
    private static async Task<IReadOnlyList<string>> SentAsync(StepInput input)
    {
        var peer = new SequencePeer();
        await RunAsync(peer, input, "The build fails on main.", new DelegationLimits());
        return peer.Sent;
    }

    /// <summary>
    /// The whole conversation: each step gets the first message, then every answer so far in order, each under the
    /// step that gave it.
    /// </summary>
    [Test]
    public async Task TheWholeConversation_GivesEachStepEveryAnswerSoFar()
    {
        var sent = await SentAsync(StepInput.WholeConversation);

        const string soFar = "The build fails on main.\n\nWhat the steps before you answered, in order:\n\n";
        string first = Framed("testprod", "Answer 1"), second = Framed("testprod.researcher", "Answer 2");
        Assert.Multiple(() =>
        {
            Assert.That(sent[0], Is.EqualTo("The build fails on main."));
            Assert.That(sent[1], Is.EqualTo($"{soFar}testprod answered:\n{first}"));
            Assert.That(sent[2],
                Is.EqualTo($"{soFar}testprod answered:\n{first}\n\ntestprod.researcher answered:\n{second}"));
        });
    }

    /// <summary>Only the previous answer: each step after the first gets the answer before it, framed.</summary>
    [Test]
    public async Task OnlyThePreviousAnswer_GivesEachStepTheAnswerBefore()
    {
        var sent = await SentAsync(StepInput.PreviousAnswer);

        Assert.That(sent,
            Is.EqualTo(new[]
            {
                "The build fails on main.", Framed("testprod", "Answer 1"),
                Framed("testprod.researcher", "Answer 2")
            }));
    }

    /// <summary>
    /// A first message too long for a step's input is refused before the first step, naming the limit and its length,
    /// so no step is paid for; cutting it would change the task.
    /// </summary>
    [Test]
    public async Task AFirstMessageOverTheLimit_IsRefused_AndNoStepIsAsked()
    {
        var peer = new SequencePeer();

        string answer = await RunAsync(peer, StepInput.FirstMessageAndPreviousAnswer, new string('m', 101),
            new DelegationLimits { SequenceStepInputCharacters = 100 });

        Assert.Multiple(() =>
        {
            Assert.That(answer,
                Does.StartWith("Error: the sequence fix-an-error can't run: its first message is 101 characters, ")
                    .And.EndWith("more than the 100 a step's input may hold. Ask it with a shorter message."));
            Assert.That(peer.Opened, Is.Empty);
        });
    }
}
