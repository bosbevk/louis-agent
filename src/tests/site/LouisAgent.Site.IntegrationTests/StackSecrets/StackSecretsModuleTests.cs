using System.Runtime.Versioning;
using LouisAgent.Testing;
using LouisAgent.Testing.Secrets;
using LouisAgent.Testing.Secrets.StandIns;

namespace LouisAgent.Site.IntegrationTests.StackSecrets;

/// <summary>
/// The module every stack script shares: it writes a secrets file whole or not at all, lets only the folders' own
/// names past the secret-name guard, reads a .env as compose does, and writes nothing to stdout, which a stack's start
/// keeps for compose.
/// </summary>
[Category("Integration")]
public class StackSecretsModuleTests
{
    private const string Module = "src/tools/StackSecrets";

    /// <summary>The script each test writes, which imports the module and calls it with the test's arguments.</summary>
    private const string Probe = "probe.ps1";

    /// <summary>This test's clone, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>A fresh clone for each test.</summary>
    [SetUp]
    public void SetUp() => _clone = StackClone.Create(Module);

    /// <summary>A folder the test locked, opened again before the clone is removed.</summary>
    private string? _locked;

    /// <summary>Opens a locked folder again, then removes the clone.</summary>
    [TearDown]
    public void TearDown()
    {
        // One instance runs every test, so the field is cleared for the next.
        if (_locked is not null && !OperatingSystem.IsWindows())
            File.SetUnixFileMode(_locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        _locked = null;
        _clone.Dispose();
    }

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

    /// <summary>
    /// A volume backed by a host folder is a host folder mounted, so one over the secrets folder stops the check,
    /// naming the volume, whatever else its options say: a bind ignores the type it is given.
    /// </summary>
    [TestCase("bind", "none")]
    [TestCase("rbind", "none")]
    [TestCase("bind,ro", "none")]
    [TestCase("ro,rbind", "none")]
    [TestCase("bind", "tmpfs")]
    public void AVolumeBoundOverTheFolder_StopsTheCheck(string o, string type)
    {
        var volume = StandInVolume.BoundTo("named", _clone.Elsewhere, o, type);
        _clone.FakeDocker([StandInMount.Of("named")], [volume]);

        var run = CheckMounts();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("is inside").And.Contain("named"));
        });
    }

    /// <summary>A volume bound to a folder that doesn't hold the secrets folder lets the check through.</summary>
    [TestCase("bind")]
    [TestCase("rbind")]
    [TestCase("bind,ro")]
    [TestCase("ro,rbind")]
    public void AVolumeBoundElsewhere_LetsTheCheckThrough(string o)
    {
        _clone.FakeDocker([StandInMount.Of("v")], [StandInVolume.BoundTo("v", _clone.Home, o)]);

        var run = CheckMounts();

        Assert.That(run.ExitCode, Is.Zero, run.Error);
    }

    /// <summary>
    /// A volume with no host folder of yours behind it, a plain one, one only given a size or one kept in memory,
    /// lets the check through.
    /// </summary>
    [TestCase("plain")]
    [TestCase("size")]
    [TestCase("tmpfs")]
    public void AVolumeThatHoldsNoneOfTheFolder_LetsTheCheckThrough(string kind)
    {
        var volume = kind switch
        {
            "plain" => new StandInVolume("v", null),
            "size" => new StandInVolume("v", new Dictionary<string, string> { ["size"] = "1g" }),
            "tmpfs" => new StandInVolume("v", new Dictionary<string, string>
            {
                ["type"] = "tmpfs",
                ["device"] = "tmpfs"
            }),
            _ => new StandInVolume("v", null)
        };
        _clone.FakeDocker([StandInMount.Of("v")], [volume]);

        var run = CheckMounts();

        Assert.That(run.ExitCode, Is.Zero, run.Error);
    }

    /// <summary>
    /// A volume whose host folder can't be compared stops the check, naming it: a device written another way than
    /// a plain path, a share or a disk mounted by another type, and any driver but Docker's own local one.
    /// </summary>
    [TestCase("share")]
    [TestCase("relative")]
    [TestCase("nfs")]
    [TestCase("ext4")]
    [TestCase("driver")]
    public void AVolumeTheCheckCantCompare_StopsIt(string kind)
    {
        var volume = kind switch
        {
            "share" => StandInVolume.BoundTo("odd", @"\\host\share\x"),
            "relative" => StandInVolume.BoundTo("odd", "relative/x"),
            "nfs" => new StandInVolume("odd", new Dictionary<string, string>
            {
                ["type"] = "nfs",
                ["o"] = "addr=10.0.0.1,rw",
                ["device"] = ":/export"
            }),
            "ext4" => new StandInVolume("odd", new Dictionary<string, string>
            {
                ["type"] = "ext4",
                ["device"] = "/dev/sdb1"
            }),
            _ => new StandInVolume("odd", null) { Driver = "local-persist" }
        };
        string driver = kind == "driver" ? "local-persist" : "local";
        _clone.FakeDocker([StandInMount.Of("odd", driver)], [volume]);

        var run = CheckMounts();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("odd"));
        });
    }

    /// <summary>
    /// A mount of a kind with no host folder, memory or an image, lets the check through; a pipe, a cluster's volume
    /// or a kind the check doesn't know stops it, naming the kind.
    /// </summary>
    [TestCase("tmpfs", true)]
    [TestCase("image", true)]
    [TestCase("npipe", false)]
    [TestCase("cluster", false)]
    [TestCase("something-new", false)]
    public void AMountOfAnotherKind_IsKnownOrStopsTheCheck(string type, bool passes)
    {
        _clone.FakeDocker([new StandInMount(type, "")], []);

        var run = CheckMounts();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, passes ? Is.Zero : Is.Not.Zero, run.Error);
            if (!passes) Assert.That(run.Said, Does.Contain(type));
        });
    }

    /// <summary>A docker that can't describe the volumes stops the check, naming docker.</summary>
    [Test]
    public void ADockerThatCantDescribeTheVolumes_StopsTheCheck()
    {
        var answers = new StandInAnswers { VolumeExit = 1 };
        _clone.FakeDocker([StandInMount.Of("v")], [new StandInVolume("v", null)], answers);

        var run = CheckMounts();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("docker"));
        });
    }

    /// <summary>
    /// Docker Desktop's forms for a Windows folder, a volume's device too, are read as that folder: the whole drive
    /// the secrets folder is on stops the check, and another folder of that drive lets it through.
    /// </summary>
    [TestCase("/run/desktop/mnt/host/", "", false)]
    [TestCase("/host_mnt/", "", false)]
    [TestCase("/mnt/host/", "", false)]
    [TestCase("/run/desktop/mnt/host/", "/no-secrets-here", true)]
    [TestCase("/host_mnt/", "/no-secrets-here", true)]
    [TestCase("/mnt/host/", "/no-secrets-here", true)]
    [Platform(Include = "Win", Reason = "Docker Desktop's paths for a Windows drive are Windows'.")]
    public void AVolumeBoundInDesktopsForm_IsReadAsTheWindowsFolder(string form, string under, bool passes)
    {
        string drive = char.ToLowerInvariant(Path.GetPathRoot(_clone.Elsewhere)![0]).ToString();
        _clone.FakeDocker([StandInMount.Of("drive")], [StandInVolume.BoundTo("drive", $"{form}{drive}{under}")]);

        var run = CheckMounts();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, passes ? Is.Zero : Is.Not.Zero, run.Error);
            if (!passes) Assert.That(run.Said, Does.Contain("is inside"));
        });
    }

    /// <summary>
    /// On a Linux host a plain volume lives in a host folder, so one whose folder holds the secrets folder stops the
    /// check.
    /// </summary>
    [Test]
    [Platform(Exclude = "Win", Reason = "Docker Desktop keeps a plain volume inside its own machine.")]
    public void OnLinux_APlainVolumeOverTheFolder_StopsTheCheck()
    {
        var volume = new StandInVolume("v", null) { Mountpoint = _clone.Elsewhere };
        _clone.FakeDocker([StandInMount.Of("v")], [volume]);

        var run = CheckMounts();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("is inside"));
        });
    }

    /// <summary>
    /// A path under a folder the person may not look into resolves to itself, as Docker's own root-only volumes
    /// folder does, since no folder of theirs can lie behind it.
    /// </summary>
    [Test]
    [Platform(Exclude = "Win", Reason = "A folder no one may look into is made with a Unix mode.")]
    [UnsupportedOSPlatform("windows")]
    public void APathUnderALockedFolder_ResolvesToItself()
    {
        string inside = Path.Combine(Locked(), "volumes", "v", "_data");

        var run = Call("param($Path) Resolve-RealPath $Path", inside);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output.Trim(), Is.EqualTo(inside));
        });
    }

    /// <summary>
    /// A link before the locked folder is still followed, as a Docker data folder moved to another disk is.
    /// </summary>
    [Test]
    [Platform(Exclude = "Win", Reason = "A folder no one may look into is made with a Unix mode.")]
    [UnsupportedOSPlatform("windows")]
    public void ALinkToALockedFolder_IsFollowed_AndTheRestKept()
    {
        string locked = Locked();
        string moved = Path.Combine(_clone.Home, "moved");
        _clone.MakeLink(moved, locked);

        var run = Call("param($Path) Resolve-RealPath $Path", Path.Combine(moved, "volumes", "v"));

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(run.Output.Trim(), Is.EqualTo(Path.Combine(locked, "volumes", "v")));
        });
    }

    /// <summary>A plain volume kept under a folder the person may not look into lets the check through.</summary>
    [Test]
    [Platform(Exclude = "Win", Reason = "A folder no one may look into is made with a Unix mode.")]
    [UnsupportedOSPlatform("windows")]
    public void APlainVolumeUnderALockedFolder_LetsTheCheckThrough()
    {
        var volume = new StandInVolume("v", null) { Mountpoint = Path.Combine(Locked(), "volumes", "v", "_data") };
        _clone.FakeDocker([StandInMount.Of("v")], [volume]);

        var run = CheckMounts();

        Assert.That(run.ExitCode, Is.Zero, run.Error);
    }

    /// <summary>A folder of the test's own that no one but root may look into, as Docker's data folder is.</summary>
    [UnsupportedOSPlatform("windows")]
    private string Locked()
    {
        Outside.Tool(Environment.UserName != "root", "root looks into every folder, so none is locked to it");
        _locked = Path.Combine(_clone.Home, "docker");
        Directory.CreateDirectory(Path.Combine(_locked, "volumes"));
        File.SetUnixFileMode(_locked, UnixFileMode.None);
        return _locked;
    }

    /// <summary>The mount check of a secrets folder under the test's own folder elsewhere.</summary>
    private ScriptRun CheckMounts() =>
        Call("param($Folder) Assert-NotMounted 'SECRETS_FOLDER' $Folder", Path.Combine(_clone.Elsewhere, "secrets"));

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
