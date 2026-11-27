using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Trails;
using LouisAgent.Web.Text;

namespace LouisAgent.Web.Tests.Text;

/// <summary>A step in the work panel is waiting until its result arrives, then failed or done.</summary>
public class StepMarksTests
{
    /// <summary>Each of the three states, and its sign.</summary>
    [TestCase(null, false, TrailState.Waiting, "⋯")]
    [TestCase(null, true, TrailState.Waiting, "⋯")]
    [TestCase("Error: not found", true, TrailState.Failed, "✗")]
    [TestCase("R35.99", false, TrailState.Done, "✓")]
    public void AStep_IsMarkedByItsResult(string? result, bool failed, TrailState state, string mark)
    {
        var step = new Block
        {
            Kind = BlockKind.Tool,
            ToolName = "FetchUrl",
            ToolResult = result,
            ToolFailed = failed
        };

        Assert.That((StepMarks.StateOf(step), StepMarks.MarkOf(step)), Is.EqualTo((state, mark)));
    }
}
