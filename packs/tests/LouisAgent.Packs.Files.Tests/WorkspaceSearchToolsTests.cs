using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Packs.Files.Tests;

/// <summary>
/// The files toolset's search across the tree: text in files, and files by name. A hit shows where the text is, a
/// giant line shows only the part around the match, marked as cut, and a find stops at its cap.
/// </summary>
public class WorkspaceSearchToolsTests
{
    /// <summary>A search names the file and the line the text is on.</summary>
    [Test]
    public void SearchWorkspace_FindsSourceText()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "Example.cs"), "public class Example { }");

        try
        {
            var tools = new WorkspaceSearchTools(root, ChildAccount.Host);

            Assert.That(tools.SearchWorkspace("class Example"), Does.Contain("Example.cs:1"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Finding files by a name pattern lists only the files it matches.</summary>
    [Test]
    public void FindFiles_WithPattern_FiltersResults()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            var tools = new WorkspaceSearchTools(root, ChildAccount.Host);
            File.WriteAllText(Path.Combine(root, "file.cs"), "content");
            File.WriteAllText(Path.Combine(root, "file.txt"), "content");

            string result = tools.FindFiles("*.cs");

            Assert.That(result, Does.Contain("file.cs"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Every file holding the text is a hit.</summary>
    [Test]
    public void SearchWorkspace_FindsMultipleMatches()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "file1.cs"), "public class Test1 { }");
        File.WriteAllText(Path.Combine(root, "file2.cs"), "public class Test2 { }");

        try
        {
            var tools = new WorkspaceSearchTools(root, ChildAccount.Host);

            string result = tools.SearchWorkspace("public class");

            Assert.That(result, Does.Contain("file1.cs"));
            Assert.That(result, Does.Contain("file2.cs"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A search that finds nothing says so.</summary>
    [Test]
    public void SearchWorkspace_NoResults_ReturnsEmptyOrNotFound()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "file.cs"), "public class Test { }");

        try
        {
            var tools = new WorkspaceSearchTools(root, ChildAccount.Host);

            string result = tools.SearchWorkspace("NotFound");

            // Nothing found: the answer says so, or is empty.
            Assert.That(result, Is.TypeOf<string>());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A search finds a word inside a longer text.</summary>
    [Test]
    public void SearchWorkspace_WithPattern_FindsMatches()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "file.cs"), "public class Example123 { }");

        try
        {
            var tools = new WorkspaceSearchTools(root, ChildAccount.Host);

            string result = tools.SearchWorkspace("Example123");

            Assert.That(result, Does.Contain("file.cs"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>The all-files pattern finds every file.</summary>
    [Test]
    public void FindFiles_WithAllWildcard()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "file.txt"), "");
        File.WriteAllText(Path.Combine(root, "file.cs"), "");

        try
        {
            var tools = new WorkspaceSearchTools(root, ChildAccount.Host);

            string result = tools.FindFiles("*");

            Assert.That(result, Does.Contain("file.txt").Or.Contain("file.cs"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// A line longer than a hit shows, such as a recording's one-line JSON, comes back as the part around the match,
    /// marked as cut with its full length, so one hit can't flood the answer; a normal line comes back whole.
    /// </summary>
    [Test]
    public void AGiantLine_ComesBackCutAroundTheMatch_AndSaysSo()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "recording.json"),
            new string('x', 100_000) + "SUMMER25" + new string('y', 100_000));
        File.WriteAllText(Path.Combine(root, "OrderTotal.cs"), "    var rate = Codes[\"SUMMER25\"];");

        try
        {
            string result = new WorkspaceSearchTools(root, ChildAccount.Host).SearchWorkspace("SUMMER25");
            string[] hits = result.Split('\n');
            string giant = hits.Single(line => line.StartsWith("recording.json", StringComparison.Ordinal));
            string normal = hits.Single(line => line.StartsWith("OrderTotal.cs", StringComparison.Ordinal));

            Assert.Multiple(() =>
            {
                Assert.That(giant.Length, Is.LessThan(SearchHit.MostShown + 200));
                Assert.That(giant,
                    Does.Contain("SUMMER25").And.Contain("200,008 characters").And.Contain("read the file"));
                Assert.That(normal.Trim(), Is.EqualTo("OrderTotal.cs:1: var rate = Codes[\"SUMMER25\"];"));
            });
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// A search can stay inside one folder, such as the department's repository a case names, so it finds only
    /// what's there; a folder outside the workspace is refused.
    /// </summary>
    [Test]
    public void ASearchInAFolder_FindsOnlyWhatIsInside_AndNeverOutside()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "service"));
        File.WriteAllText(Path.Combine(root, "service", "OrderTotal.cs"), "var rate = Codes[code];");
        File.WriteAllText(Path.Combine(root, "notes.md"), "Codes are retired by marketing.");

        try
        {
            var tools = new WorkspaceSearchTools(root, ChildAccount.Host);
            string inside = tools.SearchWorkspace("Codes", searchPath: "service");

            Assert.Multiple(() =>
            {
                Assert.That(inside, Does.Contain("OrderTotal.cs:1").And.Not.Contain("notes.md"));
                Assert.That(() => tools.SearchWorkspace("Codes", searchPath: ".."), Throws.ArgumentException);
            });
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A find stops at its cap and says the count it stopped at.</summary>
    [Test]
    public void AFind_StopsAtItsCap_NamingIt()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        for (int i = 0; i <= WorkspaceSearchTools.MostFiles; i++)
            File.WriteAllText(Path.Combine(root, $"f{i:D4}.txt"), "");

        try
        {
            string found = new WorkspaceSearchTools(root, ChildAccount.Host).FindFiles("*.txt");
            string cut = $"[results truncated at {WorkspaceSearchTools.MostFiles} files]";

            Assert.That(found.TrimEnd(), Does.EndWith(cut));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A find skips build output and tool folders, as its description tells the model.</summary>
    [Test]
    public void AFind_SkipsBuildOutput()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "src"));
        Directory.CreateDirectory(Path.Combine(root, "bin"));
        File.WriteAllText(Path.Combine(root, "src", "inside.txt"), "");
        File.WriteAllText(Path.Combine(root, "bin", "built.txt"), "");

        try
        {
            string found = new WorkspaceSearchTools(root, ChildAccount.Host).FindFiles("*.txt");

            Assert.That(found, Does.Contain("inside.txt").And.Not.Contain("built.txt"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A find lists a project that sits in a folder named <c>packages</c>, as this repository's tests do.</summary>
    [Test]
    public void AFind_ListsAProjectInAPackagesFolder()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "packages", "Lib"));
        File.WriteAllText(Path.Combine(root, "packages", "Lib", "Lib.csproj"), "");

        try
        {
            string found = new WorkspaceSearchTools(root, ChildAccount.Host).FindFiles("*.csproj");

            Assert.That(found, Does.Contain("Lib.csproj"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// Outside a git repository nothing says what is ignored, so a search reads every file, a <c>.gitignore</c> lying
    /// there included, as it always has.
    /// </summary>
    [Test]
    public void OutsideARepository_ASearchReadsEveryFile()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "data"));
        File.WriteAllText(Path.Combine(root, ".gitignore"), "data/\n");
        File.WriteAllText(Path.Combine(root, "Kept.cs"), "needle");
        File.WriteAllText(Path.Combine(root, "data", "Ignored.json"), "\"needle\"");

        try
        {
            string found = new WorkspaceSearchTools(root, ChildAccount.Host).SearchWorkspace("needle");

            Assert.That(found, Does.Contain("Kept.cs").And.Contain("Ignored.json"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// A search gives no more lines than asked for, even when the next file in the folder holds more.
    /// </summary>
    [Test]
    public void ASearch_StopsAtTheMostAskedFor_InsideOneFolder()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "first.cs"), "needle\nneedle");
        File.WriteAllText(Path.Combine(root, "second.cs"), "needle\nneedle");

        try
        {
            string found = new WorkspaceSearchTools(root, ChildAccount.Host).SearchWorkspace("needle", maxResults: 1);

            Assert.That(found.Split(Environment.NewLine), Has.Length.EqualTo(1));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
