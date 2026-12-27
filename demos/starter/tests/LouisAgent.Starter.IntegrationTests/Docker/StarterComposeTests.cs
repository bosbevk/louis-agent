using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Starter.IntegrationTests.Docker;

/// <summary>
/// Compose itself reads the starter's file, which the unit tests read only as text: it starts nothing and asks for no
/// image. Runs where docker compose is installed.
/// </summary>
[Category("Integration")]
public class StarterComposeTests
{
    /// <summary>Long enough for a slow machine, short enough to fail a hang.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(1);

    /// <summary>The variables the file reads are the ones the starter's .env and its door may give.</summary>
    [Test]
    public void Compose_ReadsTheFile_AndItsVariables()
    {
        Outside.Tool(Compose("version").ExitCode == 0, "docker compose isn't installed");
        string file = Path.Combine(TestPaths.RepoRoot, "demos/starter/docker/docker-compose.yml");

        var read = Compose("-f", file, "config", "--variables", "--format", "json");

        Assert.That(read.ExitCode, Is.Zero, read.Output);
        Assert.That(read.Output, Does.Contain("STARTER_STACK_SECRETS_FOLDER").And.Contain("STARTER_PORT")
            .And.Contain("LLM_PROFILE"));
    }

    /// <summary>
    /// Compose takes the whole file, every key of it, which listing its variables doesn't ask. The secrets' folder is
    /// a made-up one with three empty files, named in an env file as the door names the real one.
    /// </summary>
    [Test]
    public void Compose_TakesEveryKeyOfTheFile()
    {
        Outside.Tool(Compose("version").ExitCode == 0, "docker compose isn't installed");
        var secrets = Directory.CreateTempSubdirectory("starter-compose-test-");
        try
        {
            foreach (string service in (string[])["api", "sql", "mongo"])
                File.WriteAllText(Path.Combine(secrets.FullName, $"secrets.{service}.env"), "");
            string names = Path.Combine(secrets.FullName, "names.txt");
            File.WriteAllText(names, $"STARTER_STACK_SECRETS_FOLDER={secrets.FullName.Replace('\\', '/')}\n");
            string file = Path.Combine(TestPaths.RepoRoot, "demos/starter/docker/docker-compose.yml");

            var read = Compose("--env-file", names, "-f", file, "config", "-q");

            Assert.That(read.ExitCode, Is.Zero, read.Output);
        }
        finally
        {
            secrets.Delete(recursive: true);
        }
    }

    /// <summary>Runs docker compose with these arguments, from a folder that holds nothing of ours.</summary>
    private static ProcessRunner.Result Compose(params string[] arguments) =>
        ProcessRunner.Run("docker", ["compose", .. arguments], Path.GetTempPath(), Timeout, ChildAccount.Host);
}
