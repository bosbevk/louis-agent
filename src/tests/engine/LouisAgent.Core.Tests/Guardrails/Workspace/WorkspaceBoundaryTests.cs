using LouisAgent.Abstractions.Guardrails.Workspace;

namespace LouisAgent.Core.Tests.Guardrails.Workspace;

/// <summary>
/// The workspace boundary every file, script and dotnet tool and the API's workspace and git endpoints resolve paths
/// through: relative paths inside the root pass, and anything else is refused with its reason.
/// </summary>
public class WorkspaceBoundaryTests
{
    private string _root = null!;

    /// <summary>A fresh, empty workspace for each test.</summary>
    [SetUp]
    public void SetUp() => _root = Directory.CreateTempSubdirectory("boundary-").FullName;

    /// <summary>The workspace goes with the test.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    /// <summary>A boundary needs a root to keep paths inside.</summary>
    [Test]
    public void AnEmptyRoot_IsRejected()
    {
        Assert.That(() => new WorkspaceBoundary(" "), Throws.ArgumentException.With.Message.Contain("cannot be empty"));
    }

    /// <summary>A relative path comes back as its full path under the root.</summary>
    [Test]
    public void ARelativePath_ResolvesInsideTheRoot()
    {
        Assert.That(new WorkspaceBoundary(_root).Resolve("src/app.cs"),
            Is.EqualTo(Path.Combine(_root, "src", "app.cs")));
    }

    /// <summary>An absolute path is refused, even one inside the root.</summary>
    [Test]
    public void AnAbsolutePath_IsRejected()
    {
        Assert.That(() => new WorkspaceBoundary(_root).Resolve(Path.Combine(_root, "x.txt")),
            Throws.ArgumentException.With.Message.Contain("must be relative"));
    }

    /// <summary>A path that climbs above the root, however it gets there, is refused.</summary>
    [TestCase("..")]
    [TestCase("../outside.txt")]
    [TestCase("src/../../outside.txt")]
    public void APathAboveTheRoot_IsRejected(string path)
    {
        Assert.That(() => new WorkspaceBoundary(_root).Resolve(path),
            Throws.ArgumentException.With.Message.Contain("inside the workspace"));
    }

    /// <summary>
    /// A tool that answers with text asks instead of catching: the full path, or the refusal's words alone.
    /// </summary>
    [Test]
    public void TryResolve_GivesThePath_OrTheRefusal()
    {
        var boundary = new WorkspaceBoundary(_root);

        bool inside = boundary.TryResolve("src/app.cs", out string path, out string none);
        bool above = boundary.TryResolve("../outside.txt", out _, out string refusal);

        Assert.Multiple(() =>
        {
            Assert.That((inside, path, none), Is.EqualTo((true, Path.Combine(_root, "src", "app.cs"), "")));
            Assert.That((above, refusal), Is.EqualTo((false, "Path must stay inside the workspace.")));
        });
    }
}
