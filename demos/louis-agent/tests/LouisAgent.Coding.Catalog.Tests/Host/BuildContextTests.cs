namespace LouisAgent.Coding.Tests.Host;

/// <summary>
/// Every image of both stacks is built from the repository root, and the root's <c>.dockerignore</c> keeps the
/// stacks' secrets folders out of it, so a build never copies a secret into a layer or the cache.
/// </summary>
public class BuildContextTests
{
    /// <summary>The compose files whose images are built from this repository.</summary>
    private static readonly string[] ComposeFiles =
        ["demos/louis-agent/docker/docker-compose.yml", "src/site/docker/docker-compose.yml"];

    /// <summary>Files that sit in the stacks' old secrets folders, by the names the settings scripts wrote.</summary>
    private static readonly string[] SecretFiles =
    [
        "demos/louis-agent/secrets/secrets.env",
        "src/site/secrets/secrets.site.env",
        "src/site/secrets/secrets.framework.env"
    ];

    /// <summary>The repository root's ignore file.</summary>
    private static DockerIgnore RootIgnore =>
        DockerIgnore.Parse(File.ReadAllText(Path.Combine(TestPaths.RepoRoot, ".dockerignore")));

    [Test]
    public void EveryBuildContext_IsTheRoot_OrHoldsNoSecretsFolder()
    {
        // Each context's folder, as compose reads it: relative to the compose file's own folder.
        var contexts = ComposeFiles.SelectMany(file => File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, file))
                .Select(line => line.Trim()).Where(line => line.StartsWith("context:", StringComparison.Ordinal))
                .Select(line => Path.GetFullPath(Path.Combine(TestPaths.RepoRoot, Path.GetDirectoryName(file)!,
                    line["context:".Length..].Trim()))))
            .Distinct()
            .ToArray();
        string root = Path.GetFullPath(TestPaths.RepoRoot).TrimEnd(Path.DirectorySeparatorChar);

        // A context other than the root isn't held by the root's .dockerignore, so it must hold no secrets at all.
        var unheld = contexts.Where(context => context.TrimEnd(Path.DirectorySeparatorChar) != root)
            .Where(context => Directory.EnumerateDirectories(context, "secrets", SearchOption.AllDirectories).Any());

        Assert.Multiple(() =>
        {
            Assert.That(contexts, Does.Contain(Path.GetFullPath(TestPaths.RepoRoot)).Or.Contain(root),
                "the stacks' images are built from the root");
            Assert.That(unheld, Is.Empty);
        });
    }

    [Test]
    public void TheBuildContext_LeavesOutTheStacksSecretsFolders()
    {
        var ignore = RootIgnore;

        Assert.Multiple(() =>
        {
            Assert.That(SecretFiles.Where(file => !ignore.LeavesOut(file)), Is.Empty,
                "a secrets file reaches the build: add **/secrets/ to .dockerignore");
            Assert.That(ignore.LeavesOut("src/site/config/prices.json"), Is.False, "the site's prices still go in");
        });
    }

    [Test]
    public void NoDockerfile_HasAnIgnoreFileOfItsOwn()
    {
        // A Dockerfile's own ignore file, beside it, would win over the root's for that image.
        var ownIgnores = Directory.EnumerateFiles(TestPaths.RepoRoot, "*.dockerignore", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(TestPaths.RepoRoot, file).Replace('\\', '/'))
            .Where(file => file != ".dockerignore" && !file.Contains("/bin/") && !file.Contains("/obj/"));

        Assert.That(ownIgnores, Is.Empty);
    }

    [TestCase("**/secrets/", "a/b/secrets/x.env", true)]
    [TestCase("**/secrets/", "secrets/x.env", true)]
    [TestCase("**/config/.env.*\n!**/config/.env.example", "a/config/.env.example", false)]
    [TestCase("**/config/.env.*", "a/config/.env.local", true)]
    [TestCase("**/bin", "a/binary.txt", false)]
    public void ARule_IsReadAsDockerReadsIt(string rules, string path, bool leftOut)
    {
        Assert.That(DockerIgnore.Parse(rules).LeavesOut(path), Is.EqualTo(leftOut));
    }
}
