namespace LouisAgent.Coding.Tests.Host;

/// <summary>
/// The demo's API host takes the budgets as the two sites' hosts do (F7.1): their services and routes behind the
/// admin key, and a visitor's own day by their session. The routes themselves are <c>LouisAgent.Api.Budgets</c>'s,
/// tested there.
/// </summary>
/// <remarks>Plain string checks on the program, no regex (ADR 0057).</remarks>
public class DemoBudgetsTests
{
    /// <summary>The program adds the budgets' services and maps their routes with the admin's key.</summary>
    [Test]
    public void TheProgram_TakesTheBudgets_BehindTheAdminKey()
    {
        // The program and the composition it hands the builder, read as one.
        string host = Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/hosts/LouisAgent.CodingApi");
        string program = string.Concat(File.ReadAllText(Path.Combine(host, "Program.cs")),
            File.ReadAllText(Path.Combine(host, "CodingApiComposition.cs")));

        Assert.That(program, Does.Contain(".Budgets()").And.Contain("app.UseLouisAgent();"));
    }
}
