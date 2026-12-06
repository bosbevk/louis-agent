using LouisAgent.Core.Llm.ToolChoice;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Llm.ToolChoice;

/// <summary>
/// The two ways of asking for an owed tool: forced on a model that takes it, the model's own choice on one that
/// refuses; neither changes the turn's options or its tools.
/// </summary>
public class OwedToolChoiceTests
{
    /// <summary>A turn's options, with two tools and thinking asked for.</summary>
    private static ChatOptions Turn() => new()
    {
        Tools = [AIFunctionFactory.Create(() => "ok", "Offer"), AIFunctionFactory.Create(() => "ok", "ReadDoc")],
        ToolMode = ChatToolMode.Auto,
        Reasoning = new ReasoningOptions { Effort = ReasoningEffort.Low }
    };

    /// <summary>A forced ask names the tool and asks for no thinking.</summary>
    [Test]
    public void AForcedAsk_RequiresTheTool_AndNoThinking()
    {
        var asked = ForcedToolChoice.Instance.Ask(Turn(), "Offer");

        Assert.That(asked.ToolMode, Is.EqualTo(ChatToolMode.RequireSpecific("Offer")));
        Assert.That(asked.Reasoning, Is.Null);
    }

    /// <summary>
    /// An ask left to the model keeps the turn's tools, every one of them, and its thinking, so nothing the model
    /// checks its thinking against moves.
    /// </summary>
    [Test]
    public void AnAskLeftToTheModel_KeepsTheTurnsToolsAndThinking()
    {
        var turn = Turn();

        var asked = AutoToolChoice.Instance.Ask(turn, "Offer");

        Assert.That(asked.ToolMode, Is.EqualTo(ChatToolMode.Auto));
        Assert.That(asked.Tools!.Select(tool => tool.Name), Is.EqualTo(new[] { "Offer", "ReadDoc" }));
        Assert.That(asked.Reasoning?.Effort, Is.EqualTo(ReasoningEffort.Low));
    }

    /// <summary>Neither way changes the options the turn asked with.</summary>
    [Test]
    public void EitherAsk_LeavesTheTurnsOptionsAsTheyWere()
    {
        var turn = Turn();

        ForcedToolChoice.Instance.Ask(turn, "Offer");
        AutoToolChoice.Instance.Ask(turn, "Offer");

        Assert.That(turn.ToolMode, Is.EqualTo(ChatToolMode.Auto));
        Assert.That(turn.Reasoning, Is.Not.Null);
    }
}
