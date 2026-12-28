using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts.Config;

namespace LouisAgent.Accounts.IntegrationTests.Config;

/// <summary>
/// The start's own check of the sign-in keys' folder, asked of a real folder as a real other user: it refuses each way
/// that user reaches the folder, and passes one that is the app's alone. It runs as root and, through <c>sudo</c>, as
/// the ordinary user CI's machines have, so the refusal is seen there too.
/// </summary>
[Category("Integration")]
public class SignInKeysRunnerTests
{
    /// <summary>A user every Linux machine has, standing in for the one what the agent starts runs as.</summary>
    private static readonly ChildAccount Runner = new("nobody");

    /// <summary>Long enough for a slow machine, short enough to fail a hang.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    /// <summary>The folder's owner reads it, writes in it and goes into it.</summary>
    private const UnixFileMode Owner = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    /// <summary>Everybody writes in the folder, and only an owner takes something out, as in <c>/tmp</c>.</summary>
    private const UnixFileMode Sticky =
        Owner | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute | UnixFileMode.StickyBit;

    private DirectoryInfo _keys = null!;

    /// <summary>A keys' folder of the tests' own, on a machine where a check can be asked as the runner.</summary>
    [SetUp]
    public void MakeTheFolder()
    {
        Outside.Tool(OperatingSystem.IsLinux(), "A file has an owner and a mode on Linux only");
        _keys = Directory.CreateTempSubdirectory("sign-in-keys-runner-test-");
        Outside.Tool(Ask("-r", "/", Runner, Timeout).ExitCode == 0, $"nothing here runs as {Runner.RunAs}");
    }

    /// <summary>Takes the folder away.</summary>
    [TearDown]
    public void RemoveTheFolder() => _keys?.Delete(recursive: true);

    /// <summary>A folder of the app's alone lets the start go on.</summary>
    [Test]
    public void AFolderOfTheAppsAlone_Passes()
    {
        SetMode(Owner);

        Assert.That(CheckTheFolder, Throws.Nothing);
    }

    /// <summary>A folder the runner reads, writes in or goes into, any one of them, stops the start.</summary>
    [TestCase(UnixFileMode.OtherRead)]
    [TestCase(UnixFileMode.OtherWrite)]
    [TestCase(UnixFileMode.OtherExecute)]
    public void AFolderTheRunnerReaches_StopsTheStart(UnixFileMode reach)
    {
        SetMode(Owner | reach);

        Assert.That(CheckTheFolder, Throws.InvalidOperationException.With.Message.Contains(_keys.FullName)
            .And.Message.Contains(Runner.RunAs));
    }

    /// <summary>
    /// A folder above the keys' that the runner writes in stops the start, naming it: the runner really can put its
    /// own folder there, however closed the keys' own is.
    /// </summary>
    [Test]
    public void AFolderAboveTheRunnerWritesIn_StopsTheStart()
    {
        string above = MakeAbove(Owner | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute);
        string keys = MakeKeysIn(above);

        Assert.That(() => CheckTheWay(keys), RefusalNaming(above));
        Assert.That(CanMoveAway(keys), Is.True, "what the refusal keeps from happening");
    }

    /// <summary>
    /// In a sticky folder, such as <c>/tmp</c>, everybody may write and only an owner takes a folder away, so the
    /// app's own stays where it is and the start goes on.
    /// </summary>
    [Test]
    public void AStickyFolderAbove_Passes()
    {
        string keys = MakeKeysIn(MakeAbove(Sticky));

        Assert.That(() => CheckTheWay(keys), Throws.Nothing);
        Assert.That(CanMoveAway(keys), Is.False, "the reason it passes");
    }

    /// <summary>
    /// A link on the way counts twice: where it leads, and the folder it lies in, a sticky one too, since a link there
    /// may be anybody's.
    /// </summary>
    [TestCase(Owner, Owner | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute, "real")]
    [TestCase(Owner | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute, Owner, "links")]
    [TestCase(Sticky, Owner, "links")]
    public void ALinkOnTheWay_CountsByWhereItLies_AndWhereItLeads(UnixFileMode links, UnixFileMode real, string named)
    {
        string realFolder = MakeAbove(real, "real");
        string linkFolder = MakeAbove(links, "links");
        MakeKeysIn(realFolder);
        // Read from the folder the link lies in, as a relative target is.
        Directory.CreateSymbolicLink(Path.Combine(linkFolder, "link"), Path.Combine("..", "real"));

        Assert.That(() => CheckTheWay(Path.Combine(linkFolder, "link", "keys")),
            RefusalNaming(named == "real" ? realFolder : linkFolder));
    }

    /// <summary>A refusal that names this folder as the one to change, and the runner.</summary>
    private static NUnit.Framework.Constraints.IResolveConstraint RefusalNaming(string above) =>
        Throws.InvalidOperationException.With.Message.Contains($"goes through {above},").And.Message
            .Contains(Runner.RunAs);

    /// <summary>Whether the runner can move the keys' folder away, so that another could take its name.</summary>
    private static bool CanMoveAway(string keys) =>
        (Environment.IsPrivilegedProcess
            ? ProcessRunner.Run("mv", [keys, $"{keys}-moved"], "/", Timeout, Runner)
            : ProcessRunner.Run("sudo", ["-n", "-u", Runner.RunAs!, "mv", keys, $"{keys}-moved"], "/", Timeout,
                ChildAccount.Host)).ExitCode == 0;

    /// <summary>The check the start makes of every folder on the way, answered by the runner itself.</summary>
    private static void CheckTheWay(string keys) =>
        SignInKeysGuard.CheckTheWay(keys, Runner, (check, above) => Ask(check, above, Runner, Timeout));

    /// <summary>A folder above the keys', with this mode, in one the runner may only go through.</summary>
    private string MakeAbove(UnixFileMode mode, string name = "above")
    {
        SetMode(_keys.FullName, Owner | UnixFileMode.OtherExecute);
        string above = _keys.CreateSubdirectory(name).FullName;
        SetMode(above, mode | UnixFileMode.OtherExecute);
        return above;
    }

    /// <summary>A keys' folder of the app's alone in this one.</summary>
    private static string MakeKeysIn(string above)
    {
        string keys = Directory.CreateDirectory(Path.Combine(above, "keys")).FullName;
        SetMode(keys, Owner);
        return keys;
    }

    /// <summary>The check the start makes, its questions answered by the runner itself.</summary>
    private void CheckTheFolder() =>
        SignInKeysGuard.Check(_keys.FullName, Runner, check => Ask(check, _keys.FullName, Runner, Timeout));

    /// <summary>
    /// The start's own question where this is root, and the same one through <c>sudo</c> where it isn't, since only
    /// root starts a program as another user.
    /// </summary>
    private static ProcessRunner.Result Ask(string check, string folder, ChildAccount runner, TimeSpan timeout) =>
        Environment.IsPrivilegedProcess
            ? SignInKeysGuard.AskTheRunner(check, folder, runner, timeout)
            : ProcessRunner.Run("sudo", ["-n", "-u", runner.RunAs!, "test", check, folder], "/", timeout,
                ChildAccount.Host);

    /// <summary>Gives the folder this mode, whatever the machine's own mask takes away from a new one.</summary>
    private void SetMode(UnixFileMode mode) => SetMode(_keys.FullName, mode);

    /// <summary>The same, for any folder.</summary>
    private static void SetMode(string folder, UnixFileMode mode)
    {
        if (!OperatingSystem.IsWindows()) new DirectoryInfo(folder).UnixFileMode = mode;
    }
}
