namespace LouisAgent.SiteFramework.Tests.Host;

/// <summary>
/// The framework site's host takes the evals as louis-agent.dev's does (F126.5.2): their services beside the API's,
/// and their routes on the API's group behind the admin key, so the framework Orbi is measured on the host that
/// serves it. The routes themselves, the key check included, are <c>LouisAgent.Api.Evals</c>'s, tested there.
/// </summary>
public class FrameworkEvalRoutesTests
{
    /// <summary>The framework host's program and the composition it hands the builder, read as one.</summary>
    private static string Program() => string.Concat(
        File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "src/site/LouisAgent.SiteFrameworkApi/Program.cs")),
        File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/site/LouisAgent.SiteFrameworkApi/SiteFrameworkApiComposition.cs")));

    /// <summary>The program adds the evals' services and maps their routes with the admin's key.</summary>
    [Test]
    public void TheProgram_TakesTheEvals_BehindTheAdminKey()
    {
        string program = Program();

        Assert.Multiple(() =>
        {
            Assert.That(program, Does.Contain(".Evals()"));
            Assert.That(program, Does.Contain(".Api()"), "the API's part reads the admin key the evals' routes take");
            Assert.That(program, Does.Contain("app.UseLouisAgent();"));
        });
    }

    /// <summary>
    /// The program takes the budgets (F7.1) as it takes the evals, behind the admin key, and a visitor's own day.
    /// </summary>
    [Test]
    public void TheProgram_TakesTheBudgets_BehindTheAdminKey()
    {
        string program = Program();

        Assert.That(program, Does.Contain(".Budgets()").And.Contain("app.UseLouisAgent();"));
    }
}
