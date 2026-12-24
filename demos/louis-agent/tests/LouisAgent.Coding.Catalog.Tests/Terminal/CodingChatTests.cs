namespace LouisAgent.Coding.Tests.Terminal;

/// <summary>What the coding agent's chat in the terminal asks of the framework's.</summary>
// The program is read as text, since it can't be run without its chat opening.
public class CodingChatTests
{
    /// <summary>
    /// The chat has room for a line above a half-typed message, so what its long tasks log shows without an Enter.
    /// </summary>
    [Test]
    public void TheChat_ShowsLinesWhileAPersonTypes()
    {
        string program = File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "demos/louis-agent/hosts/LouisAgent.CodingCli/Program.cs"));

        Assert.That(program, Does.Contain("CodingCliComposition.Compose(agent);").And.Contain("agent.ChatLines();"));
    }
}
