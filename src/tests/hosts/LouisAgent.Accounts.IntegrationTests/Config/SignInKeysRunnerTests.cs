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

    /// <summary>The check the start makes, its three questions answered by the runner itself.</summary>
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
    private void SetMode(UnixFileMode mode)
    {
        if (!OperatingSystem.IsWindows()) _keys.UnixFileMode = mode;
    }
}
