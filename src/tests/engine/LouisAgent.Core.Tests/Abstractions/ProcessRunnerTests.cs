using System.Diagnostics;
using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Core.Tests.Abstractions;

/// <summary>
/// The process runner hands a child its input and brings back its exit code and output, whether or not the child
/// read the input, and the child never sees the host's secrets.
/// </summary>
public class ProcessRunnerTests
{
    /// <summary>Long enough for a slow runner, short enough to fail a hang.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// A megabyte of input: more than the pipe holds, so a child that never reads it closes it first.
    /// </summary>
    private static readonly string Megabyte = new('x', 1 << 20);

    /// <summary>
    /// A child that exits without reading a megabyte of input still gives its exit code and its output, not −1 and
    /// "Broken pipe".
    /// </summary>
    [Test]
    public void AChildThatNeverReadsItsInput_KeepsItsExitCodeAndOutput()
    {
        var result = ProcessRunner.Run("dotnet", ["--version"], Path.GetTempPath(), Timeout, ChildAccount.Host,
            Megabyte);

        Assert.That(result.ExitCode, Is.EqualTo(0), result.Output);
        Assert.That(result.Output.Trim(), Does.Match(@"^\d+\.\d+"), "the version, not an error");
        Assert.That(result.TimedOut, Is.False);
    }

    /// <summary>A child that reads its input still gets all of it.</summary>
    [Test]
    public void AChildThatReadsItsInput_GetsIt()
    {
        const string input = "first\nsecond";
        var (program, arguments) = InputPrinter();

        var result = ProcessRunner.Run(program, arguments, Path.GetTempPath(), Timeout, ChildAccount.Host, input);

        Assert.That(result.ExitCode, Is.EqualTo(0), result.Output);
        Assert.That(result.Output.ReplaceLineEndings("\n"), Is.EqualTo(input + "\n"));
    }

    /// <summary>
    /// A child never sees a host setting the host was given, and does see what its caller hands it on purpose.
    /// </summary>
    [Test]
    public void AChild_SeesNoHostSetting_AndWhatItsCallerGives()
    {
        const string setting = "ProcessRunnerTests__Secret";
        const string colonSetting = "ProcessRunnerTests:Secret";
        Environment.SetEnvironmentVariable(setting, "the-hosts-secret");
        Environment.SetEnvironmentVariable(colonSetting, "the-hosts-colon-secret");
        try
        {
            var given = new Dictionary<string, string> { ["PROCESS_RUNNER_TESTS_GIVEN"] = "on-purpose" };
            var (program, arguments) = EnvironmentPrinter();

            var result = ProcessRunner.Run(program, arguments, Path.GetTempPath(), Timeout, ChildAccount.Host,
                environment: given);

            Assert.Multiple(() =>
            {
                Assert.That(result.ExitCode, Is.EqualTo(0), result.Output);
                Assert.That(result.Output, Does.Not.Contain("the-hosts-secret"));
                Assert.That(result.Output, Does.Not.Contain("the-hosts-colon-secret"));
                Assert.That(result.Output, Does.Contain("on-purpose"));
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable(setting, null);
            Environment.SetEnvironmentVariable(colonSetting, null);
        }
    }

    /// <summary>
    /// A start made for an account runs as its user, keeps no host setting, and carries what its caller hands it, so a
    /// host that runs its own process reads it the way the runner would.
    /// </summary>
    [Test]
    public void AStartForAnAccount_NamesItsUser_AndKeepsNoHostSetting()
    {
        const string setting = "ProcessRunnerTests__Start";
        const string colonSetting = "ProcessRunnerTests:Secret";
        Environment.SetEnvironmentVariable(setting, "the-hosts-secret");
        Environment.SetEnvironmentVariable(colonSetting, "the-hosts-colon-secret");
        try
        {
            var given = new Dictionary<string, string> { ["PROCESS_RUNNER_TESTS_GIVEN"] = "on-purpose" };
            var runner = new ChildAccount("skill-runner");

            var start = ProcessRunner.CreateStartInfo("git", ["status", "--porcelain"], Path.GetTempPath(), runner,
                given);

            Assert.Multiple(() =>
            {
                Assert.That(start.UserName, Is.EqualTo("skill-runner"));
                Assert.That(start.ArgumentList, Is.EqualTo(new[] { "status", "--porcelain" }));
                Assert.That(start.Environment.ContainsKey(setting), Is.False);
                Assert.That(start.Environment.ContainsKey(colonSetting), Is.False);
                Assert.That(start.Environment["PROCESS_RUNNER_TESTS_GIVEN"], Is.EqualTo("on-purpose"));
                Assert.That(start.UseShellExecute, Is.False);
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable(setting, null);
            Environment.SetEnvironmentVariable(colonSetting, null);
        }
    }

    /// <summary>A program whose two outputs are read apart has what it printed on each, exactly as it wrote it.</summary>
    [Test]
    public async Task AProgramReadApart_KeepsItsTwoOutputsApart()
    {
        var version = await ProcessRunner.RunApartAsync(Start("dotnet", "--version"), Timeout);
        var missing = await ProcessRunner.RunApartAsync(Start("sort", "no-such-file.txt"), Timeout);

        Assert.That((version.ExitCode, version.Error), Is.EqualTo((0, "")));
        Assert.That(version.Output, Does.Match(@"^\d+\.\d+\S*\r?\n$"));
        Assert.That(missing.ExitCode, Is.Not.Zero);
        Assert.That(missing.Output, Is.Empty);
        Assert.That(missing.Error.Trim(), Is.Not.Empty);
    }

    /// <summary>A program that couldn't start says so as an error, never as something it printed.</summary>
    [Test]
    public async Task AProgramReadApartThatCantStart_SaysSoAsItsError()
    {
        var result = await ProcessRunner.RunApartAsync(Start("no-such-program"), Timeout);

        Assert.That((result.ExitCode, result.Output), Is.EqualTo((-1, "")));
        Assert.That(result.Error, Does.StartWith("Error running no-such-program:"));
    }

    /// <summary>A run already stopped starts nothing, so even a program that doesn't exist gives no error.</summary>
    [Test]
    public void AProgramReadApart_AlreadyStopped_NeverStarts() =>
        Assert.That(async () => await ProcessRunner.RunApartAsync(Start("no-such-program"), Timeout,
            new CancellationToken(canceled: true)), Throws.InstanceOf<OperationCanceledException>());

    /// <summary>The start of a program in the temp folder, as the host itself.</summary>
    private static ProcessStartInfo Start(string program, params string[] arguments) =>
        ProcessRunner.CreateStartInfo(program, arguments, Path.GetTempPath(), ChildAccount.Host);

    /// <summary>A program that copies its input to its output until the pipe closes.</summary>
    private static (string Program, string[] Arguments) InputPrinter() =>
        OperatingSystem.IsWindows()
            ? ("powershell.exe",
                ["-NoProfile", "-NonInteractive", "-Command", "[Console]::Write([Console]::In.ReadToEnd())"])
            : ("cat", []);

    /// <summary>A program that prints its environment, on Windows and elsewhere.</summary>
    private static (string Program, string[] Arguments) EnvironmentPrinter() =>
        OperatingSystem.IsWindows() ? ("cmd", ["/c", "set"]) : ("env", []);
}
