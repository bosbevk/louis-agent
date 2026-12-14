using LouisAgent.Core.Hosting.Audit;

namespace LouisAgent.Core.Tests.Hosting.Audit;

/// <summary>
/// A folder lies inside another when its full path is that folder or goes on under it, spelled as the OS compares
/// names, whether it is made yet or not; a sibling whose name only starts the same is outside.
/// </summary>
public class ResolvedFolderTests
{
    private string _base = null!;
    private string _work = null!;

    /// <summary>A folder of the test's own, holding a workspace named work.</summary>
    [SetUp]
    public void MakeTheWorkspace()
    {
        _base = Directory.CreateTempSubdirectory("resolved-folder-").FullName;
        _work = Directory.CreateDirectory(Path.Combine(_base, "work")).FullName;
    }

    /// <summary>Takes the test's folder away.</summary>
    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_base, recursive: true);

    /// <summary>A folder under the workspace lies inside it.</summary>
    [Test]
    public void AFolderUnderTheWorkspace_IsInside() =>
        Assert.That(InsideWork(Directory.CreateDirectory(Path.Combine(_work, "audit")).FullName), Is.True);

    /// <summary>The workspace itself counts as inside, so a record kept in it is refused too.</summary>
    [Test]
    public void TheWorkspaceItself_IsInside() => Assert.That(InsideWork(_work), Is.True);

    /// <summary>A sibling whose name starts with the workspace's is a folder of its own, outside it.</summary>
    [Test]
    public void ASiblingThatSharesTheNamesStart_IsOutside() =>
        Assert.That(InsideWork(Directory.CreateDirectory(Path.Combine(_base, "work-audit")).FullName), Is.False);

    /// <summary>A path that climbs out and back in with .. is the folder it lands on, inside the workspace.</summary>
    [Test]
    public void APathWithDotDotThatLandsInside_IsInside()
    {
        string climbing = Path.Combine(_base, "elsewhere", "..", "work", "audit");

        Assert.Multiple(() =>
        {
            Assert.That(ResolvedFolder.Of(climbing).FullPath, Is.EqualTo(Path.Combine(_work, "audit")));
            Assert.That(InsideWork(climbing), Is.True);
        });
    }

    /// <summary>A folder not made yet is judged by where it would be made, inside the workspace.</summary>
    [Test]
    public void AFolderNotMadeYet_UnderTheWorkspace_IsInside() =>
        Assert.That(InsideWork(Path.Combine(_work, "not", "made", "yet")), Is.True);

    /// <summary>Where the OS ignores case and takes either separator, another spelling of the workspace is it.</summary>
    [Test]
    public void ADifferentCaseAndTheOtherSeparator_AreInside_WhereTheOsIgnoresCase()
    {
        Assume.That(OperatingSystem.IsWindows(), Is.True, "Windows ignores case and takes / as well as \\");

        Assert.That(InsideWork($"{_work.ToUpperInvariant()}/audit"), Is.True);
    }

    /// <summary>Where the OS tells cases apart, a folder named in another case is another folder, outside.</summary>
    [Test]
    public void ADifferentCase_IsOutside_WhereTheOsTellsCasesApart()
    {
        Assume.That(OperatingSystem.IsWindows(), Is.False, "Linux tells cases apart");

        Assert.That(InsideWork(Path.Combine(_base, "WORK", "audit")), Is.False);
    }

    /// <summary>Whether the folder lies inside the workspace.</summary>
    private bool InsideWork(string folder) => ResolvedFolder.Of(folder).IsInside(ResolvedFolder.Of(_work));
}
