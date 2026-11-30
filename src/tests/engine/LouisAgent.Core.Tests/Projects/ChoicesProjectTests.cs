using LouisAgent.Core.Tests.Layout.Reading;
using LouisAgent.Core.Tests.RepeatedNames.Scanning;

namespace LouisAgent.Core.Tests.Projects;

/// <summary>
/// The one parser for a name that is an enum member lives in its own project, so a pack, an identity, an eval set, a
/// host or the browser can all use it. That only holds while it references nothing: not a project of ours (it would
/// drag the rest of the solution after it) and not a package (it would make a stranger's pack carry it). Core
/// references it, so packs, identities and eval sets get it through core.
/// </summary>
public class ChoicesProjectTests
{
    /// <summary>
    /// A project file's own items, from its path under the repo; what the shared build files add to every packable
    /// project, the build-only versioning, is not the project's.
    /// </summary>
    private static ProjectFile Project(params string[] parts)
    {
        string path = Path.Combine([TestPaths.RepoRoot, .. parts]);
        return ProjectFile.Parse(File.ReadAllText(path), SourceTree.Relative(path));
    }

    /// <summary>The project references nothing.</summary>
    [Test]
    public void TheChoicesProject_ReferencesNothing()
    {
        var references = Project("src", "engine", "LouisAgent.Choices", "LouisAgent.Choices.csproj").Dependencies
            .Where(dependency => dependency.Kind is DependencyKind.ProjectReference or DependencyKind.PackageReference)
            .Select(dependency => dependency.ToString());

        Assert.That(references, Is.Empty,
            "a project that everyone can use references nothing in the solution and no package");
    }

    /// <summary>Core references it, so packs and identities get it through core.</summary>
    [Test]
    public void Core_ReferencesIt_SoPacksAndIdentitiesGetItThroughCore()
    {
        Assert.That(Project("src", "engine", "LouisAgent.Core", "LouisAgent.Core.csproj").References
            .Select(reference => reference.Target), Does.Contain("LouisAgent.Choices"));
    }

    /// <summary>The browser side references it directly, since it can't reach core.</summary>
    [Test]
    public void TheBrowserSide_ReferencesItDirectly_SinceItCannotReachCore()
    {
        Assert.That(Project("src/web/LouisAgent.Web", "LouisAgent.Web.csproj").References
            .Select(reference => reference.Target), Does.Contain("LouisAgent.Choices"));
    }
}
