using LouisAgent.Testing.Secrets;

namespace LouisAgent.Starter.IntegrationTests.Docker;

/// <summary>
/// The starter's settings script writes one secrets file for each service of its stack, from the starter's store of
/// user secrets, into the folder config/.env names, and only when that folder is safe. The two databases' passwords
/// are set once in the store, and the API's addresses are made from them.
/// </summary>
[Category("Integration")]
public class StarterSettingsScriptTests
{
    private const string Script = "demos/starter/docker/settings.ps1";

    private const string Module = "src/tools/StackSecrets";

    /// <summary>The .env compose reads, which names the folder.</summary>
    private const string EnvFile = "demos/starter/config/.env";

    private const string Store = "louis-agent-starter";

    /// <summary>A password that fits, made up for these tests.</summary>
    private const string SqlPassword = "Made-up-for-tests-1";

    private const string MongoPassword = "made.up.for.tests.2";

    /// <summary>This test's clone, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>The folder the files go in, outside every repository.</summary>
    private string _folder = null!;

    /// <summary>A fresh clone for each test, with both passwords and the API's key in the starter's store.</summary>
    [SetUp]
    public void SetUp()
    {
        _clone = StackClone.Create(Script, Module);
        _folder = Path.Combine(_clone.Elsewhere, "starter-secrets");
        _clone.WriteLines(EnvFile, $"STARTER_SECRETS_FOLDER={_folder}");
        WriteStore(SqlPassword, MongoPassword);
    }

    /// <summary>Removes the clone.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>
    /// Each service gets its own file: the databases their password alone, and the API its key and the two addresses
    /// inside the stack, whatever address the store keeps for a run on the PC. Nothing is printed of a value, and
    /// nothing lands in the clone.
    /// </summary>
    [Test]
    public void EachService_GetsAFileOfItsOwn()
    {
        var run = _clone.RunScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(Written("secrets.sql.env"), Is.EqualTo($"MSSQL_SA_PASSWORD={SqlPassword}\n"));
            Assert.That(Written("secrets.mongo.env"), Is.EqualTo($"MONGO_INITDB_ROOT_PASSWORD={MongoPassword}\n"));
            Assert.That(Written("secrets.api.env"), Is.EqualTo(
                "Api__ApiKey=the-api-key\n"
                + $"Accounts__SqlUrl=Server=sql;Database=LouisAgentStarter;User Id=sa;Password={SqlPassword};"
                + "Encrypt=true;TrustServerCertificate=true\n"
                + $"Api__Sessions__Url=mongodb://starter:{MongoPassword}@mongo:27017/?authSource=admin\n"));
            Assert.That(run.Output + run.Said, Does.Not.Contain(SqlPassword).And.Not.Contain(MongoPassword)
                .And.Not.Contain("the-api-key"));
            Assert.That(Directory.EnumerateFiles(_clone.Clone, "secrets.*.env", SearchOption.AllDirectories),
                Is.Empty);
        });
    }

    /// <summary>
    /// A password that is missing, short, of one kind of character or holding one an address would read otherwise
    /// stops the script, naming its key and never its value, and the files there stay as they were.
    /// </summary>
    [TestCase("", MongoPassword, "Stack:SqlPassword")]
    [TestCase("Short-1", MongoPassword, "Stack:SqlPassword")]
    [TestCase("only-small-letters-here", MongoPassword, "Stack:SqlPassword")]
    [TestCase("Has;a=separator-in-it-1", MongoPassword, "Stack:SqlPassword")]
    [TestCase(SqlPassword, "", "Stack:MongoPassword")]
    [TestCase(SqlPassword, "has@a:sign/in-it-22", "Stack:MongoPassword")]
    public void APasswordThatDoesntFit_StopsTheScript(string sql, string mongo, string named)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "secrets.api.env"), "OLD=file\n");
        WriteStore(sql, mongo);

        var run = _clone.RunScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain(named));
            foreach (string password in new[] { sql, mongo }.Where(given => given.Length > 0))
                Assert.That(run.Said, Does.Not.Contain(password));
            Assert.That(Written("secrets.api.env"), Is.EqualTo("OLD=file\n"));
            Assert.That(Written("secrets.sql.env"), Is.Null);
        });
    }

    /// <summary>A folder in the clone, or none, stops the script, naming the setting, and nothing is written.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public void AFolderThatIsntSafe_StopsTheScript_AndNothingIsWritten(bool named)
    {
        string inTheClone = $"STARTER_SECRETS_FOLDER={_clone.InClone("starter-secrets")}";
        _clone.WriteLines(EnvFile, named ? inTheClone : "STARTER_PORT=5199");

        var run = _clone.RunScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("STARTER_SECRETS_FOLDER"));
            Assert.That(Directory.EnumerateFiles(_clone.Root, "secrets.*.env", SearchOption.AllDirectories), Is.Empty);
        });
    }

    /// <summary>A folder a container mounts stops the script before anything is written.</summary>
    [Test]
    public void AFolderAContainerMounts_StopsTheScript()
    {
        _clone.FakeDocker(0, mounted: _clone.Elsewhere);

        var run = _clone.RunScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("mount"));
            Assert.That(Directory.Exists(_folder), Is.False, "nothing written");
        });
    }

    /// <summary>
    /// The starter's store as a developer keeps it: the API's key, the address of an accounts' database on the PC,
    /// and the stack's two passwords.
    /// </summary>
    private void WriteStore(string sqlPassword, string mongoPassword) => _clone.WriteStore(Store,
        $$"""
          {
            "Api:ApiKey": "the-api-key",
            "Accounts:SqlUrl": "Server=on-the-pc", "Api:Sessions:Url": "mongodb://on-the-pc",
            "Stack:SqlPassword": "{{sqlPassword}}", "Stack:MongoPassword": "{{mongoPassword}}"
          }
          """);

    /// <summary>A file in the secrets folder; none when it isn't there.</summary>
    private string? Written(string file)
    {
        string path = Path.Combine(_folder, file);
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }
}
