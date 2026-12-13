using System.Text.RegularExpressions;
using LouisAgent.Abstractions.Guardrails.Workspace;
using LouisAgent.Testing.Repository;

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

    /// <summary>The name of the ignore file Docker reads at a build context's top.</summary>
    private const string RootIgnoreName = ".dockerignore";

    /// <summary>A build context's folder, as a compose file names it.</summary>
    private const string ContextKey = "context:";

    /// <summary>What a worktree's <c>.git</c> file holds: where its repository's history is kept.</summary>
    private const string GitFileText = "gitdir: elsewhere";

    /// <summary>Files that sit in the stacks' old secrets folders, by the names the settings scripts wrote.</summary>
    private static readonly string[] SecretFiles =
    [
        "demos/louis-agent/secrets/secrets.env",
        "src/site/secrets/secrets.site.env",
        "src/site/secrets/secrets.framework.env"
    ];

    /// <summary>The names of files the stacks' doors call a secret, read from their shared module.</summary>
    private static Regex DoorsSecretName => ReadDoorsPattern("SecretFileName");

    /// <summary>The names of the templates the doors let pass, read from the same module.</summary>
    private static Regex DoorsTemplateName => ReadDoorsPattern("ExampleName");

    /// <summary>Whether the doors take the file for a template, which holds no secret.</summary>
    private static bool IsDoorsTemplate(string path) => DoorsTemplateName.IsMatch(Path.GetFileName(path));

    /// <summary>One of the module's name patterns, as PowerShell's -match reads it.</summary>
    private static Regex ReadDoorsPattern(string variable)
    {
        string path = Path.Combine(TestPaths.RepoRoot, "src/tools/StackSecrets/StrayScan.psm1");
        string module = File.ReadAllText(path);
        string setting = $"${variable} = '";
        int start = module.IndexOf(setting, StringComparison.Ordinal) + setting.Length;
        // PowerShell's -match, which the module uses, ignores case.
        return new Regex(module[start..module.IndexOf('\'', start)], RegexOptions.IgnoreCase);
    }

    /// <summary>The repository root's ignore file.</summary>
    private static DockerIgnore RootIgnore =>
        DockerIgnore.Parse(File.ReadAllText(Path.Combine(TestPaths.RepoRoot, RootIgnoreName)));

    private string _root = "";

    /// <summary>A new empty folder for a test to build its tree in.</summary>
    [SetUp]
    public void MakeTheRoot() => _root = Directory.CreateTempSubdirectory("build-context-").FullName;

    /// <summary>Takes the tree away again.</summary>
    [TearDown]
    public void DeleteTheRoot() => Directory.Delete(_root, recursive: true);

    /// <summary>
    /// The stacks' images are built from the root, and any other folder they build from holds no secrets.
    /// </summary>
    [Test]
    public void EveryBuildContext_IsTheRoot_OrHoldsNoSecretsFolder()
    {
        // Each context's folder, as compose reads it: relative to the compose file's own folder.
        var contexts = ComposeFiles.SelectMany(file => File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, file))
                .Select(line => line.Trim()).Where(line => line.StartsWith(ContextKey, StringComparison.Ordinal))
                .Select(line => Path.GetFullPath(Path.Combine(TestPaths.RepoRoot, Path.GetDirectoryName(file)!,
                    line[ContextKey.Length..].Trim()))))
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

    /// <summary>
    /// The stacks' own secrets files never reach a build, while the site's ordinary config still does.
    /// </summary>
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
    [TestCase("a/prod.env")]
    [TestCase("db.env")]
    [TestCase("a/.envrc")]
    [TestCase(".secrets")]
    [TestCase("home/.ssh/id_rsa")]
    [TestCase("id_ed25519")]
    [TestCase("a/credentials.json")]
    [TestCase("secrets")]
    [TestCase("a/secrets.yaml")]
    [TestCase("secrets-dev.json")]
    [TestCase("a/secrets2")]
    [TestCase("a/secrets_prod.yaml")]
    [TestCase(".streamlit/secrets.toml")]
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
    /// A file none of the three lists calls a secret, a template, a program's settings or code named like one, is
    /// named by none of them, so the doors, the build and the tools agree the other way too.
    /// </summary>
    [TestCase("SecretStore.cs")]
    [TestCase("a/secretsmanager.py")]
    [TestCase("src/tools/StackSecrets/StackSecrets.psd1")]
    [TestCase("appsettings.json")]
    [TestCase("config/.env.example")]
    [TestCase("config/.env.template")]
    [TestCase("secrets.example")]
    public void AFileNoListCallsASecret_IsNamedByNone(string path)
    {
        Assert.Multiple(() =>
        {
            Assert.That(DoorsSecretName.IsMatch(Path.GetFileName(path)) && !IsDoorsTemplate(path), Is.False,
                "the doors name it");
            Assert.That(RootIgnore.LeavesOut(path), Is.False, "the build leaves it out");
            Assert.That(SensitiveFiles.IsSensitive(path), Is.False, "the file tools hide it");
        });
    }

    /// <summary>
    /// A secret's name in another case is one Docker's ignore rules can't leave out, since they match case exactly,
    /// so the doors name it, and refuse a build while it lies in the clone.
    /// </summary>
    [TestCase("demos/x/.ENV")]
    [TestCase("certs/server.KEY")]
    [TestCase("a/Secrets.json")]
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

    /// <summary>Only the root's ignore file decides what a build leaves out; no image has one of its own.</summary>
    [Test]
    public void NoDockerfile_HasAnIgnoreFileOfItsOwn()
    {
        Assert.That(ListOwnIgnoreFiles(TestPaths.RepoRoot), Is.Empty);
    }

    /// <summary>
    /// A worktree is a whole other copy of the repository, so its root ignore file is no image's own, while one
    /// beside a Dockerfile still is.
    /// </summary>
    [Test]
    public void AWorktreesIgnoreFile_IsNoImagesOwn()
    {
        File.WriteAllText(Path.Combine(_root, RootIgnoreName), "");
        string worktree = Directory.CreateDirectory(Path.Combine(_root, ".claude", "worktrees", "other")).FullName;
        File.WriteAllText(Path.Combine(worktree, ".git"), GitFileText);
        File.WriteAllText(Path.Combine(worktree, RootIgnoreName), "");
        string images = Directory.CreateDirectory(Path.Combine(_root, "docker")).FullName;
        File.WriteAllText(Path.Combine(images, "Dockerfile.api.dockerignore"), "");

        Assert.That(ListOwnIgnoreFiles(_root), Is.EqualTo(new[] { "docker/Dockerfile.api.dockerignore" }));
    }

    /// <summary>
    /// A worktree is a whole copy of the repository, its own secrets too, so nothing under .claude reaches a build.
    /// </summary>
    [Test]
    public void AWorktree_IsLeftOutOfTheBuild()
    {
        Assert.That(RootIgnore.LeavesOut(".claude/worktrees/x/README.md"), Is.True);
    }

    /// <summary>
    /// Every ignore file but the root's: a Dockerfile's own, beside it, would win over the root's for that image.
    /// </summary>
    private static IEnumerable<string> ListOwnIgnoreFiles(string root) =>
        RepositoryWalk.EnumerateFiles(root, $"*{RootIgnoreName}")
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
            .Where(file => file != RootIgnoreName);

    /// <summary>
    /// Our reading of an ignore rule leaves out the same paths Docker's does, so the checks above are true.
    /// </summary>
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
