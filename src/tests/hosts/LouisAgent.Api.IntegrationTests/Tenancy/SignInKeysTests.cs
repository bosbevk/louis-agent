using LouisAgent.Abstractions.Tools;
using static LouisAgent.Api.IntegrationTests.Tenancy.TenancyHost;

namespace LouisAgent.Api.IntegrationTests.Tenancy;

/// <summary>
/// The keys behind every sign-in are kept in the folder the settings name: a restart signs nobody out, two copies of
/// the program read each other's sign-ins, and no other user of the machine reaches the folder. Runs when
/// <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class SignInKeysTests
{
    private const string Database = "louis_agent_test_sign_in_keys";

    /// <summary>A user every Linux machine has, standing in for the one what the agent starts runs as.</summary>
    private const string Runner = "nobody";

    /// <summary>What <c>test</c> answers when the user it runs as can't.</summary>
    private const int Cannot = 1;

    /// <summary>Everybody may read the folder and go into it, and its owner alone writes there.</summary>
    private const UnixFileMode EveryUserReads =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
        UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

    /// <summary>Long enough for a slow machine, short enough to fail a hang.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private DirectoryInfo _parent = null!;

    /// <summary>The keys' folder, which the host makes.</summary>
    private string Keys => Path.Combine(_parent.FullName, "keys");

    /// <summary>One customer with the first product, and somebody in it.</summary>
    [OneTimeSetUp]
    public async Task StartFromNothing()
    {
        Needed();
        await DropAsync(Database);
        await using var host = await StartAsync(Database);
        await host.AddTenantAsync("smith", One);
        await host.AddPersonAsync("sam", "smith");
    }

    /// <summary>Drops the database.</summary>
    [OneTimeTearDown]
    public Task Drop() => DropAsync(Database);

    /// <summary>
    /// A folder every user may go into, so whoever can't reach the keys in it is held by the keys' own folder.
    /// </summary>
    [SetUp]
    public void MakeTheParent()
    {
        _parent = Directory.CreateTempSubdirectory("sign-in-keys-test-");
        if (!OperatingSystem.IsWindows()) _parent.UnixFileMode = EveryUserReads;
    }

    /// <summary>Takes the keys away.</summary>
    [TearDown]
    public void RemoveTheParent() => _parent.Delete(recursive: true);

    /// <summary>A host that starts again on the same folder still knows who was signed in.</summary>
    [Test]
    public async Task AfterARestart_StillSignedIn()
    {
        string? signedIn;
        await using (var before = await StartAsync(Database, keysFolder: Keys))
            signedIn = await SignInAsync(before);

        await using var after = await StartAsync(Database, keysFolder: Keys);
        string scope = await ReadScopeAsync(after, signedIn);

        Assert.Multiple(() =>
        {
            Assert.That(scope, Is.EqualTo("one/smith"));
            Assert.That(ListKeys(), Is.Not.Empty, "the folder the settings name holds the keys");
        });
    }

    /// <summary>Two copies of the program on one folder each take the other's sign-in.</summary>
    [Test]
    public async Task ACookieFromOneCopy_WorksOnTheOther()
    {
        await using var here = await StartAsync(Database, keysFolder: Keys);
        await using var there = await StartAsync(Database, keysFolder: Keys);

        string onTheOther = await ReadScopeAsync(there, await SignInAsync(here));
        string backAgain = await ReadScopeAsync(here, await SignInAsync(there));

        Assert.Multiple(() =>
        {
            Assert.That((onTheOther, backAgain), Is.EqualTo(("one/smith", "one/smith")));
            Assert.That(ListKeys(), Is.Not.Empty, "the folder the settings name holds the keys");
        });
    }

    /// <summary>A sign-in is read with the keys it was made with, and with no other folder's.</summary>
    [Test]
    public async Task ACookie_IsNobodysWithOtherKeys()
    {
        await using var here = await StartAsync(Database, keysFolder: Keys);
        await using var elsewhere = await StartAsync(Database, keysFolder: Path.Combine(_parent.FullName, "others"));

        string scope = await ReadScopeAsync(elsewhere, await SignInAsync(here));

        Assert.That(scope, Is.EqualTo("401"));
    }

    /// <summary>
    /// The folder the host makes is its own user's alone: another user can't read it, write in it or go into it, nor
    /// read a key by its name.
    /// </summary>
    [Test]
    public async Task TheRunner_CannotReadTheKeys()
    {
        Outside.Tool(OperatingSystem.IsLinux(), "A file has an owner and a mode on Linux only");
        Outside.Tool(AskTheRunner("-r", _parent.FullName) == 0, $"nothing here runs as {Runner}");

        await using var host = await StartAsync(Database, keysFolder: Keys, runner: RunnerHere);
        await SignInAsync(host);

        Assert.That(ListKeys(), Is.Not.Empty);
        Assert.Multiple(() =>
        {
            foreach (string check in (string[])["-r", "-w", "-x"])
                Assert.That(AskTheRunner(check, Keys), Is.EqualTo(Cannot), $"test {check} on the folder");
            Assert.That(AskTheRunner("-r", ListKeys()[0]), Is.EqualTo(Cannot), "a key's own file");
        });
    }

    /// <summary>
    /// A host whose keys' folder the runner can read doesn't start. Only root starts a program as another user, so on
    /// CI's machines this skips, and <c>SignInKeysRunnerTests</c> in the accounts' own integration tests holds the
    /// refusal there.
    /// </summary>
    [Test]
    public void AFolderTheRunnerCanRead_StopsTheStart()
    {
        Assume.That(OperatingSystem.IsLinux(), "a child's user is set on Linux only");
        Assume.That(Environment.IsPrivilegedProcess, "only root starts a child as another user");
        var keys = Directory.CreateDirectory(Keys);
        if (!OperatingSystem.IsWindows()) keys.UnixFileMode = EveryUserReads;

        Assert.That(async () => await StartAsync(Database, keysFolder: Keys, runner: new ChildAccount(Runner)),
            Throws.InvalidOperationException.With.Message.Contains(Keys));
    }

    /// <summary>
    /// The runner the host is given: only root starts a child as another user, so without it the host has none.
    /// </summary>
    private static ChildAccount RunnerHere =>
        Environment.IsPrivilegedProcess ? new ChildAccount(Runner) : ChildAccount.Host;

    /// <summary>
    /// What <c>test</c> answers as the runner: started as that user where this one is root, and through <c>sudo</c>
    /// where it isn't, as on CI's machines.
    /// </summary>
    private static int AskTheRunner(string check, string path)
    {
        var answer = Environment.IsPrivilegedProcess
            ? ProcessRunner.Run("test", [check, path], "/", Timeout, new ChildAccount(Runner))
            : ProcessRunner.Run("sudo", ["-n", "-u", Runner, "test", check, path], "/", Timeout, ChildAccount.Host);
        return answer.ExitCode;
    }

    /// <summary>The key files in the folder; none while there is no folder.</summary>
    private string[] ListKeys() => Directory.Exists(Keys) ? Directory.GetFiles(Keys, "key-*.xml") : [];

    /// <summary>Signs in at the first product, and gives back the cookie.</summary>
    private static async Task<string?> SignInAsync(TenancyHost host)
    {
        using var browser = host.OpenBrowser();
        await browser.SignInAsync("sam");
        return browser.SignIn;
    }

    /// <summary>Whose work a call with this sign-in is at this host, or the status when it takes none.</summary>
    private static async Task<string> ReadScopeAsync(TenancyHost host, string? signIn)
    {
        using var browser = host.OpenBrowser();
        browser.SignIn = signIn;
        return await browser.ReadScopeAsync();
    }
}
