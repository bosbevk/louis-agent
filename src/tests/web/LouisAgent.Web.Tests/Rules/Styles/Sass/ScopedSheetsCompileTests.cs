using System.Text.Json;
using LouisAgent.Testing;

namespace LouisAgent.Web.Tests.Rules.Styles.Sass;

/// <summary>
/// A component's own sheet is compiled only from the folders the Sass compiler's settings name, its defaults when
/// they name none. A sheet anywhere else is never compiled, so its component draws without its look on a clean build,
/// while a stale copy on one disk hides it. Every project beside a <c>sasscompiler.json</c> is read, so a new folder
/// of components comes under the rule by itself.
/// </summary>
/// <seealso href="https://github.com/koenvzeijl/AspNetCore.SassCompiler">AspNetCore.SassCompiler: ScopedCssFolders</seealso>
public class ScopedSheetsCompileTests
{
    private static readonly string[] Areas = ["src/web", "src/site", "packs/web", "demos"];

    /// <summary>The folders the compiler reads when the settings name none, as its README gives them.</summary>
    private static readonly string[] DefaultFolders = ["Views", "Pages", "Shared", "Components"];

    /// <summary>The part of the settings this rule reads.</summary>
    /// <param name="ScopedCssFolders">The folders whose sheets are compiled; none means the compiler's own.</param>
    private sealed record SassSettings(IReadOnlyList<string>? ScopedCssFolders);

    /// <summary>Every project folder that holds Sass settings.</summary>
    private static IEnumerable<string> ProjectsWithSassSettings() =>
        Areas.Select(area => Path.Combine(TestPaths.RepoRoot, area))
            .Where(Directory.Exists)
            .SelectMany(area => Directory.EnumerateFiles(area, "sasscompiler.json", SearchOption.AllDirectories))
            .Where(settings => !settings.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Select(settings => Path.GetDirectoryName(settings)!);

    /// <summary>The project's sheets that sit in no folder the compiler reads, by their path in the project.</summary>
    private static IEnumerable<string> UncompiledSheetsIn(string project)
    {
        string json = File.ReadAllText(Path.Combine(project, "sasscompiler.json"));
        var settings = JsonSerializer.Deserialize<SassSettings>(json);
        var folders = settings?.ScopedCssFolders ?? DefaultFolders;
        return Directory.EnumerateFiles(project, "*.razor.scss", SearchOption.AllDirectories)
            .Select(sheet => Path.GetRelativePath(project, sheet).Replace('\\', '/'))
            .Where(sheet => !sheet.StartsWith("obj/", StringComparison.Ordinal))
            .Where(sheet => !folders.Any(folder => sheet.StartsWith(folder + "/", StringComparison.Ordinal)));
    }

    [Test]
    public void EveryComponentSheet_IsInAFolderTheCompilerReads()
    {
        var uncompiled = ProjectsWithSassSettings()
            .SelectMany(project => UncompiledSheetsIn(project).Select(sheet => $"{Path.GetFileName(project)}/{sheet}"))
            .ToList();

        Assert.That(ProjectsWithSassSettings(), Is.Not.Empty,
            "No project with Sass settings was found, so this test would prove nothing.");
        Assert.That(uncompiled, Is.Empty, "name the folder in the project's sasscompiler.json ScopedCssFolders");
    }
}
