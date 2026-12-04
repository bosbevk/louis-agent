using LouisAgent.Testing.Secrets;

namespace LouisAgent.Site.IntegrationTests.StackSecrets;

/// <summary>
/// The module every stack script shares: it writes a secrets file whole or not at all, lets only the folders' own
/// names past the secret-name guard, reads a .env as compose does, and writes nothing to stdout, which a stack's start
/// keeps for compose.
/// </summary>
[Category("Integration")]
public class StackSecretsModuleTests
{
    private const string Module = "src/tools/StackSecrets/StackSecrets.psm1";

    /// <summary>The script each test writes, which imports the module and calls it with the test's arguments.</summary>
    private const string Probe = "probe.ps1";

    /// <summary>This test's clone, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>A fresh clone for each test.</summary>
    [SetUp]
    public void SetUp() => _clone = StackClone.Create(Module);

    /// <summary>Removes the clone.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>A new file takes the old one's place whole, and nothing else is left in the folder.</summary>
    [Test]
    public void AWrite_ReplacesTheOldFile_AndLeavesNothingBeside()
    {
        string file = Path.Combine(_clone.Elsewhere, "secrets.env");
        File.WriteAllText(file, "OLD=1\n");

        var run = Call("param($File) Write-SecretsFile $File \"NEW=2`n\"", file);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(File.ReadAllText(file), Is.EqualTo("NEW=2\n"));
            Assert.That(Directory.GetFileSystemEntries(_clone.Elsewhere), Has.Length.EqualTo(1));
        });
    }

    /// <summary>A write that can't take the place fails, and leaves what was there and no temporary file.</summary>
    [Test]
    public void AWriteThatCantTakeThePlace_Fails_AndLeavesNoTemporaryFile()
    {
        string inTheWay = Path.Combine(_clone.Elsewhere, "secrets.env");
        Directory.CreateDirectory(inTheWay);

        var run = Call("param($File) Write-SecretsFile $File \"NEW=2`n\"", inTheWay);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(inTheWay, Does.Exist);
            Assert.That(Directory.GetFileSystemEntries(_clone.Elsewhere), Has.Length.EqualTo(1));
        });
    }

    /// <summary>
    /// Only the stack's folder and what its compose file reads pass the guard, by their exact names; the folder only
    /// the door hands compose is found, though compose reads it.
    /// </summary>
    [Test]
    public void OnlyTheFolderAndWhatComposeReads_PassTheGuard()
    {
        string env = Path.Combine(_clone.Elsewhere, ".env");
        File.WriteAllLines(env,
        [
            "SECRETS_FOLDER=/a", "secrets_folder=/c", "SECRETS_FOLDER_2=/d", "API_PORT=5082", "api_port=1",
            "STACK_SECRETS_FOLDER=/e", "MONGO_URL=x", "# TOKEN=commented"
        ]);

        var run = Call("param($File) (Find-UnknownName $File 'compose.yml' 'SECRETS_FOLDER') -join ','", env);

        Assert.That(run.Output.Trim(),
            Is.EqualTo("secrets_folder,SECRETS_FOLDER_2,api_port,STACK_SECRETS_FOLDER,MONGO_URL"), run.Error);
    }

    /// <summary>
    /// A setting is read as compose reads it: quotes taken off, a comment cut, a missing one nothing.
    /// </summary>
    [TestCase("FOLDER=\"/x y\"", "/x y")]
    [TestCase("FOLDER=/x # where", "/x")]
    [TestCase("OTHER=/x", "")]
    [TestCase("FOLDER=", "")]
    public void ASetting_IsReadAsComposeReadsIt(string line, string value)
    {
        string env = Path.Combine(_clone.Elsewhere, ".env");
        File.WriteAllLines(env, ["# FOLDER=/commented", line]);

        var run = Call("param($File) \"[$(Read-EnvSetting $File 'FOLDER')]\"", env);

        Assert.That(run.Output.Trim(), Is.EqualTo($"[{value}]"), run.Error);
    }

    /// <summary>Making the folder and writing the file print nothing, so stdout stays compose's.</summary>
    [Test]
    public void MakingTheFolderAndWritingTheFile_PrintNothing()
    {
        string folder = Path.Combine(_clone.Elsewhere, "secrets");

        var run = Call(
            "param($Folder) New-SecretsFolder $Folder; Write-SecretsFile (Join-Path $Folder 'secrets.env') \"A=1`n\"",
            folder);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Is.Empty);
        });
    }

    /// <summary>Docker listing no running container is the one answer that says nothing is mounted.</summary>
    [Test]
    public void NoRunningContainer_MountsNothing()
    {
        var run = Call("param($Unused) @(Get-MountedFolder).Count", "");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output.Trim(), Is.EqualTo("0"));
        });
    }

    /// <summary>
    /// A docker that can't list the running containers, or can't describe them, stops the check, naming docker,
    /// since what they mount is unknown then.
    /// </summary>
    [TestCase(1, 0)]
    [TestCase(0, 1)]
    public void ADockerThatCantAnswer_StopsTheCheck(int listExit, int describeExit)
    {
        _clone.FakeDocker(0, mounted: _clone.Elsewhere, listExit: listExit, describeExit: describeExit);

        var run = Call("param($Unused) Get-MountedFolder | Out-Null", "");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("docker"));
        });
    }

    /// <summary>No docker to ask stops the check too, naming docker, rather than reading as nothing running.</summary>
    [Test]
    public void NoDocker_StopsTheCheck()
    {
        var run = Call("param($Unused) $env:PATH = ''; Get-MountedFolder | Out-Null", "");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("docker"));
        });
    }

    /// <summary>
    /// A link that leads nowhere this machine can follow, as one made inside a Linux container looks on Windows, is
    /// named as one the scan can't follow, so the walk never goes into it.
    /// </summary>
    [Test]
    public void ALinkWithNoTarget_IsNamedAsOneTheScanCantFollow()
    {
        string link = "[pscustomobject]@{ Name = 'dirlink'; FullName = '/x/dirlink'; LinkTarget = $null }";

        var run = Call($"param($Unused) Find-LinkSecret ({link}) @('/x')", "");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output, Does.Contain("can't follow"));
        });
    }

    /// <summary>Runs a few lines with the module imported, the test's value passed in as an argument.</summary>
    private ScriptRun Call(string body, string argument)
    {
        _clone.WriteLines(Probe, ImportThen(body));
        return _clone.RunScript(Probe, argument);
    }

    /// <summary>The probe's lines: its parameter first, then the module imported, then the call.</summary>
    private static string ImportThen(string code)
    {
        int end = code.IndexOf(')') + 1;
        string import = $"Import-Module (Join-Path $PSScriptRoot '{Module}') -Force";
        return $"{code[..end]}\n$ErrorActionPreference = 'Stop'\n{import}\n{code[end..].TrimStart()}";
    }
}
