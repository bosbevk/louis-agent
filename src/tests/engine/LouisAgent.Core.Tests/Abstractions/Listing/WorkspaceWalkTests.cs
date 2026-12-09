using LouisAgent.Abstractions.Tools.Listing;

namespace LouisAgent.Core.Tests.Abstractions.Listing;

/// <summary>A walk of the workspace finds the files at every depth, and none in a folder the tools skip.</summary>
public class WorkspaceWalkTests
{
    /// <summary>Files in nested folders are found, and build output and tool folders are not gone into.</summary>
    [Test]
    public void AWalk_FindsEveryDepth_AndSkipsBuildOutput()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "src", "deep"));
        Directory.CreateDirectory(Path.Combine(root, "obj"));
        Directory.CreateDirectory(Path.Combine(root, ".git"));
        File.WriteAllText(Path.Combine(root, "top.cs"), "");
        File.WriteAllText(Path.Combine(root, "src", "deep", "below.cs"), "");
        File.WriteAllText(Path.Combine(root, "obj", "built.cs"), "");
        File.WriteAllText(Path.Combine(root, ".git", "HEAD"), "");

        try
        {
            var found = WorkspaceWalk.EnumerateFiles(root).Select(Path.GetFileName).Order();

            Assert.That(found, Is.EqualTo(new[] { "below.cs", "top.cs" }));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// A folder named <c>packages</c> is walked like any other, since source lives in one in a monorepo, and NuGet's
    /// own packages sit outside the workspace or in a folder git ignores.
    /// </summary>
    [Test]
    public void AWalk_GoesIntoAPackagesFolder()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "src", "packages", "Lib"));
        File.WriteAllText(Path.Combine(root, "src", "packages", "Lib", "Lib.csproj"), "");

        try
        {
            var found = WorkspaceWalk.EnumerateFiles(root).Select(Path.GetFileName);

            Assert.That(found, Is.EqualTo(new[] { "Lib.csproj" }));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A walk given its own folders to skip skips only those, and goes into the rest of the usual ones.</summary>
    [Test]
    public void AWalk_GivenItsOwnFolders_SkipsOnlyThose()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "packages", "Lib"));
        Directory.CreateDirectory(Path.Combine(root, "bin"));
        File.WriteAllText(Path.Combine(root, "packages", "Lib", "Lib.csproj"), "");
        File.WriteAllText(Path.Combine(root, "bin", "built.csproj"), "");

        try
        {
            var skipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bin" };
            var found = WorkspaceWalk.EnumerateFiles(root, skipped).Select(Path.GetFileName);

            Assert.That(found, Is.EqualTo(new[] { "Lib.csproj" }));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
