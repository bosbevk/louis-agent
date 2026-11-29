using System.Text.Json;

namespace LouisAgent.SessionStream.Tests;

/// <summary>
/// A budget's warning in the stream (F7.2 step 5): its own event, read as one with its words, so a chat can show it
/// while the answer goes on.
/// </summary>
public class BudgetWarningTests
{
    /// <summary>A warning event, as the API streams it, reads as a budget's warning carrying its words.</summary>
    [Test]
    public void ABudgetWarning_ReadsAsItsEvent_WithItsWords()
    {
        var data = JsonDocument.Parse(
            """{"type":"budget_warning","message":"This chat has used 80% of its spending limit."}""").RootElement;

        var read = SessionEvent.From("budget_warning", data.Clone());

        Assert.That(read, Is.TypeOf<BudgetWarned>()
            .With.Property(nameof(BudgetWarned.Message)).EqualTo("This chat has used 80% of its spending limit."));
    }
}
