using System.Text.RegularExpressions;
using LouisAgent.Abstractions.Guardrails.Workspace;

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

    /// <summary>The names of files the stacks' doors call a secret, read from their shared module.</summary>
    private static Regex DoorsSecretName
    {
        get
        {
            string path = Path.Combine(TestPaths.RepoRoot, "src/tools/StackSecrets/StrayScan.psm1");
            string module = File.ReadAllText(path);
            const string setting = "$SecretFileName = '";
            int start = module.IndexOf(setting, StringComparison.Ordinal) + setting.Length;
            // PowerShell's -match, which the module uses, ignores case.
            return new Regex(module[start..module.IndexOf('\'', start)], RegexOptions.IgnoreCase);
        }
    }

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

    /// <summary>
    /// A file the stacks' doors name as a secret is one the build leaves out and the file tools never read, wherever
    /// it lies: the three lists of secret names, the doors', the build's and the tools', are held to each other here.
    /// </summary>
    [TestCase(".env")]
    [TestCase("demos/x/.env")]
    [TestCase("a/b/.env.secrets")]
    [TestCase("a/secrets.site.env")]
    [TestCase("a/secrets.json")]
    [TestCase("certs/server.pem")]
    [TestCase("certs/tls.key")]
    [TestCase("certs/site.pfx")]
    public void AFileTheDoorsNameAsASecret_IsLeftOutOfTheBuild_AndFromTheTools(string path)
    {
        Assert.Multiple(() =>
        {
            Assert.That(DoorsSecretName.IsMatch(Path.GetFileName(path)), Is.True, "the doors name it");
            Assert.That(RootIgnore.LeavesOut(path), Is.True, "the build leaves it out");
            Assert.That(SensitiveFiles.IsSensitive(path), Is.True, "the file tools never read it");
        });
    }

    /// <summary>
    /// A secret's name in another case is one Docker's ignore rules can't leave out, since they match case exactly,
    /// so the doors name it, and refuse a build while it lies in the clone.
    /// </summary>
    [TestCase("demos/x/.ENV")]
    [TestCase("certs/server.KEY")]
    [TestCase("a/Secrets.env")]
    public void ASecretsNameInAnotherCase_IsTheDoorsToHold(string path)
    {
        Assert.Multiple(() =>
        {
            Assert.That(DoorsSecretName.IsMatch(Path.GetFileName(path)), Is.True, "the doors name it");
            Assert.That(RootIgnore.LeavesOut(path), Is.False, "Docker matches case exactly");
        });
    }

    /// <summary>An example holds no secret, so the build keeps it and the doors don't name it.</summary>
    [TestCase("demos/louis-agent/config/.env.example")]
    [TestCase("src/site/config/.env.example")]
    public void AnExample_ReachesTheBuild(string path)
    {
        Assert.That(RootIgnore.LeavesOut(path), Is.False);
    }

    /// <summary>
    /// "secrets" is a secret's name as a whole stem, in any case, whatever follows it but a letter: a secrets file
    /// of any kind or number is named.
    /// </summary>
    [TestCase("secrets")]
    [TestCase("secrets-dev.json")]
    [TestCase("secrets_prod.yaml")]
    [TestCase("secrets2.env")]
    [TestCase("SECRETS.JSON")]
    public void ASecretsStem_IsTheDoorsToName(string name)
    {
        Assert.That(DoorsSecretName.IsMatch(name), Is.True);
    }

    /// <summary>
    /// A name that only starts with the letters of "secrets", as a type's or a test's does, is code, not a secret,
    /// so the doors let a stack start beside it.
    /// </summary>
    [TestCase("SecretSettingMessagesTests.cs")]
    [TestCase("SecretStore.cs")]
    [TestCase("secretsmanager.py")]
    public void ANameThatOnlyStartsLikeSecrets_IsNotTheDoorsToName(string name)
    {
        Assert.That(DoorsSecretName.IsMatch(name), Is.False);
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
