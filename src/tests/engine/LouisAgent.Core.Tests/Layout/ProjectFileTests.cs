using LouisAgent.Core.Tests.Layout.Reading;

namespace LouisAgent.Core.Tests.Layout;

/// <summary>
/// The project reader finds every reference and every <c>Using</c> item however it is written, and nothing that only
/// looks like one. Each project file is text in the test, never a loose file the build would pick up.
/// </summary>
public class ProjectFileTests
{
    /// <summary>
    /// A reference in double quotes, in single quotes, and with an attribute before its Include all count.
    /// </summary>
    [Test]
    public void AReference_CountsHoweverItIsQuoted_OrWhereverItsIncludeSits()
    {
        var project = ProjectFile.Parse(
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="..\LouisAgent.Abstractions\LouisAgent.Abstractions.csproj" />
                <ProjectReference Include='..\..\packs\LouisAgent.Packs.Web\LouisAgent.Packs.Web.csproj' />
                <ProjectReference PrivateAssets="all" Include="../LouisAgent.Choices/LouisAgent.Choices.csproj" />
              </ItemGroup>
            </Project>
            """, "A.csproj");

        Assert.That(project.References.Select(reference => reference.Target),
            Is.EqualTo(new[] { "LouisAgent.Abstractions", "LouisAgent.Packs.Web", "LouisAgent.Choices" }));
    }

    /// <summary>
    /// A reference whose assets stay in its project says so, whether <c>PrivateAssets</c> is an attribute or an
    /// element, and one with other assets kept private or none doesn't.
    /// </summary>
    [Test]
    public void AReferenceWithPrivateAssetsAll_SaysItIsPrivate_HoweverItIsWritten()
    {
        var project = ProjectFile.Parse(
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="..\A\A.csproj" PrivateAssets="All" />
                <ProjectReference Include="..\B\B.csproj">
                  <PrivateAssets>all</PrivateAssets>
                </ProjectReference>
                <ProjectReference Include="..\C\C.csproj" PrivateAssets="analyzers" />
                <ProjectReference Include="..\D\D.csproj" />
              </ItemGroup>
            </Project>
            """, "A.csproj");

        Assert.That(project.References.Where(reference => reference.IsPrivate).Select(reference => reference.Target),
            Is.EqualTo(new[] { "A", "B" }));
    }

    /// <summary>A reference inside a comment, or an item that only updates or removes, is no dependency.</summary>
    [Test]
    public void ACommentAndAnUpdate_AreNoReference()
    {
        var project = ProjectFile.Parse(
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <!-- <ProjectReference Include="..\LouisAgent.Packs.Web\LouisAgent.Packs.Web.csproj" /> -->
              <ItemGroup>
                <ProjectReference Update="..\LouisAgent.Packs.Git\LouisAgent.Packs.Git.csproj" />
                <Using Remove="LouisAgent.Packs.Docs" />
              </ItemGroup>
            </Project>
            """, "A.csproj");

        Assert.That(project.Dependencies, Is.Empty);
    }

    /// <summary>
    /// A package counts by its id, and every Using item, an alias or a static one too, by its namespace.
    /// </summary>
    [Test]
    public void APackage_AndEveryUsingItem_Count()
    {
        var project = ProjectFile.Parse(
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="NUnit" Version="4.4.0" />
                <Using Include="LouisAgent.Packs.Web" />
                <Using Include="LouisAgent.Packs.Git" Alias="Git" />
                <Using Include="LouisAgent.Packs.Docs.DocTools" Static="true" />
              </ItemGroup>
            </Project>
            """, "A.csproj");

        Assert.Multiple(() =>
        {
            Assert.That(project.Dependencies.Single(d => d.Kind == DependencyKind.PackageReference).Target,
                Is.EqualTo("NUnit"));
            Assert.That(project.Usings.Select(u => u.Target),
                Is.EqualTo(new[] { "LouisAgent.Packs.Web", "LouisAgent.Packs.Git", "LouisAgent.Packs.Docs.DocTools" }));
        });
    }

    /// <summary>A failure says the file and the line the dependency is written on.</summary>
    [Test]
    public void ADependency_SaysItsFileAndLine()
    {
        var project = ProjectFile.Parse(
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="..\LouisAgent.Choices\LouisAgent.Choices.csproj" />
              </ItemGroup>
            </Project>
            """, "src/A/A.csproj");

        Assert.That(project.References.Single().Where, Is.EqualTo("src/A/A.csproj:3"));
    }

    /// <summary>
    /// A <c>Using</c> in the nearest <c>Directory.Build.props</c> above a project reaches it, as MSBuild imports that
    /// file into every project under it.
    /// </summary>
    [Test]
    public void AUsingInTheBuildPropsAbove_ReachesTheProject()
    {
        string root = Directory.CreateTempSubdirectory("project-file-").FullName;
        try
        {
            string folder = Directory.CreateDirectory(Path.Combine(root, "src", "A")).FullName;
            File.WriteAllText(Path.Combine(root, "Directory.Build.props"),
                """<Project><ItemGroup><Using Include="LouisAgent.Packs.Web" /></ItemGroup></Project>""");
            File.WriteAllText(Path.Combine(folder, "A.csproj"), """<Project Sdk="Microsoft.NET.Sdk" />""");

            var project = ProjectFile.For(Path.Combine(folder, "A.csproj"));

            Assert.That(project.Usings.Select(u => u.Target), Is.EqualTo(new[] { "LouisAgent.Packs.Web" }));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// A project read from disk says where each reference points, from the repo's root, however the include climbs up
    /// to it and whichever slash it uses.
    /// </summary>
    [Test]
    public void AReferenceReadFromDisk_SaysTheFileItPointsAt()
    {
        string root = Directory.CreateTempSubdirectory("project-file-").FullName;
        try
        {
            string folder = Directory.CreateDirectory(Path.Combine(root, "src", "A")).FullName;
            File.WriteAllText(Path.Combine(folder, "A.csproj"),
                """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup><ProjectReference Include="..\..\packs\B\B.csproj" /></ItemGroup>
                </Project>
                """);

            var project = ProjectFile.For(Path.Combine(folder, "A.csproj"));

            Assert.That(project.References.Single().File, Does.EndWith("/packs/B/B.csproj"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// A namespace reaches itself and what is under it, on a dot, and nothing that only starts the same.
    /// </summary>
    [TestCase("LouisAgent.Packs", true)]
    [TestCase("LouisAgent.Packs.Web", true)]
    [TestCase("LouisAgent.Pack", false)]
    [TestCase("LouisAgent.Packs.Web.Tools", false)]
    public void ADependency_ReachesANamespace_OnADot(string prefix, bool reaches)
    {
        var used = new Dependency("LouisAgent.Packs.Web", DependencyKind.Using, "A.cs:1");

        Assert.That(used.Reaches(prefix), Is.EqualTo(reaches));
    }

    /// <summary>
    /// A name names a word when one of its dotted parts is that word, and not when a part only starts with it.
    /// </summary>
    [TestCase("LouisAgent.Evals.Contracts", "Evals", true)]
    [TestCase("LouisAgent.Packs.Web.Checks", "Checks", true)]
    [TestCase("LouisAgent.EvalReplay", "Evals", false)]
    [TestCase("LouisAgent.EvalsExtra", "Evals", false)]
    public void ADependency_NamesAWord_AsOneOfItsParts(string target, string part, bool names)
    {
        var used = new Dependency(target, DependencyKind.ProjectReference, "A.csproj:3");

        Assert.That(used.Names(part), Is.EqualTo(names));
    }

    /// <summary>
    /// The folder a name reaches under a root is the first name after it, and none outside or at the root.
    /// </summary>
    [TestCase("LouisAgent.Core.Prompting.Roles", "Prompting")]
    [TestCase("LouisAgent.Core.Config", "Config")]
    [TestCase("LouisAgent.Core", null)]
    [TestCase("LouisAgent.CoreExtra.Config", null)]
    public void ADependency_SaysTheFolderItReachesUnderARoot(string target, string? folder)
    {
        var used = new Dependency(target, DependencyKind.Using, "A.cs:1");

        Assert.That(used.FolderUnder("LouisAgent.Core"), Is.EqualTo(folder));
    }
}
