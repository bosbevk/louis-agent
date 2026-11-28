using LouisAgent.Web.Controls.Switches;

namespace LouisAgent.Web.Tests.Controls.Switches;

/// <summary>
/// A few choices as pressed pills beside their label, the chosen one pressed for a screen reader too, a press
/// handing its value back.
/// </summary>
public class ChoicePillsTests
{
    [Test]
    public void TheChosenPill_IsPressed_AndAPressHandsBackItsValue()
    {
        using var ctx = new BunitContext();
        int chosen = 1;

        var pills = ctx.Render<ChoicePills<int>>(p => p
            .Add(choice => choice.Label, "Repeats").Add(choice => choice.Choices, [1, 3])
            .Add(choice => choice.Value, 1).Add(choice => choice.Part, "run-ask-repeats")
            .Add(choice => choice.ValueChanged, (int picked) => chosen = picked));
        var buttons = pills.FindAll("[data-part=run-ask-repeats] [role=group] button");
        buttons[1].Click();

        Assert.Multiple(() =>
        {
            Assert.That(pills.Find("[role=group]").GetAttribute("aria-label"), Is.EqualTo("Repeats"));
            Assert.That(buttons.Select(button => button.TextContent), Is.EqualTo(new[] { "1", "3" }));
            Assert.That(buttons[0].GetAttribute("aria-pressed"), Is.EqualTo("true"));
            Assert.That(buttons[1].GetAttribute("aria-pressed"), Is.EqualTo("false"));
            Assert.That(chosen, Is.EqualTo(3));
        });
    }
}
