using System.Runtime.CompilerServices;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Audit.Verification;
using LouisAgent.Core.Config.Limits;

namespace LouisAgent.Core.Tests.Audit.Records;

/// <summary>
/// A folder of this format's lines, one of every kind, frozen like the contract: a store of this build opens a copy
/// and the verifier finds it intact, so a change that stops this build reading what it wrote shows here.
/// </summary>
public class FormatFixtureTests
{
    private string _audit = "";

    /// <summary>A copy of the fixture in an audit folder of the test's own, as its format's folder.</summary>
    [SetUp]
    public void CopyTheFixture()
    {
        _audit = Directory.CreateTempSubdirectory("audit-fixture-").FullName;
        string format = Directory.CreateDirectory(AuditFormat.FolderIn(_audit)).FullName;
        foreach (string file in Directory.GetFiles(Beside($"{AuditFormat.Folder}.fixture")))
            File.Copy(file, Path.Combine(format, Path.GetFileName(file)));
    }

    /// <summary>Takes the copy away.</summary>
    [TearDown]
    public void RemoveTheCopy() => Directory.Delete(_audit, recursive: true);

    /// <summary>The fixture verifies intact, and once a store opens it, it does still, its claim added.</summary>
    [Test]
    public async Task TheFixture_OpensAndVerifies()
    {
        AuditVerdict before = AuditVerifier.Verify(_audit);
        var store = AuditFileStore.Create(_audit, new OsFileLock(), new OsFolderSync(), TimeProvider.System,
            new HostLimits());

        int ended = await new ChainedAuditSink(store).OpenAsync(CancellationToken.None);

        AuditVerdict after = AuditVerifier.Verify(_audit);
        Assert.Multiple(() =>
        {
            Assert.That((before.Lines, before.IsIntact), Is.EqualTo((4L, true)));
            Assert.That((ended, after.Lines, after.IsIntact), Is.EqualTo((0, 5L, true)));
        });
    }

    /// <summary>A folder beside this test's source.</summary>
    private static string Beside(string name, [CallerFilePath] string caller = "") =>
        Path.Combine(Path.GetDirectoryName(caller)!, name);
}
