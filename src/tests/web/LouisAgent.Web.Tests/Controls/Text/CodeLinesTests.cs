using LouisAgent.Web.Controls.Text;

namespace LouisAgent.Web.Tests.Controls.Text;

/// <summary>
/// A key or a set of codes to copy: each its own line, in the order given, as text and never as markup.
/// </summary>
public class CodeLinesTests
{
    [Test]
    public void EachCode_IsALine_InItsOrder()
    {
        using var ctx = new BunitContext();
        IReadOnlyList<string> codes = ["aaaaa-bbbbb", "<b>ccccc</b>"];

        var cut = ctx.Render<CodeLines>(p => p.Add(lines => lines.Lines, codes));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".code-lines li").Select(line => line.TextContent),
                Is.EqualTo(new[] { "aaaaa-bbbbb", "<b>ccccc</b>" }));
            Assert.That(cut.FindAll(".code-lines b"), Is.Empty, "a code is text, never markup");
        });
    }
}
