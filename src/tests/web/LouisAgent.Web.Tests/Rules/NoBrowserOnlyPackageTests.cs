using System.Text.Json;
using System.Xml.Linq;

namespace LouisAgent.Web.Tests.Rules;

/// <summary>
/// The shared web runs in a browser and in a phone app's web view, so nothing under <c>src/web</c> or <c>packs/web</c>
/// takes Microsoft's browser-only package, by name or through another package. A website names it itself.
/// </summary>
public class NoBrowserOnlyPackageTests
{
    private const string BrowserOnlyPackage = "Microsoft.AspNetCore.Components.WebAssembly";

    /// <summary>Every project file of the shared web and the packs' web views.</summary>
    private static List<string> Projects() =>
    [
        .. new[] { "src/web", "packs/web" }
            .Select(folder => Path.Combine(TestPaths.RepoRoot, folder))
            .SelectMany(Directory.EnumerateDirectories)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.csproj"))
            .Order(StringComparer.Ordinal)
    ];

    /// <summary>Whether the project file asks for the package itself.</summary>
    private static bool Names(string project) =>
        XDocument.Load(project)
            .Descendants("PackageReference")
            .Any(reference => string.Equals((string?)reference.Attribute("Include"), BrowserOnlyPackage,
                StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether the last restore brought the package in, however it got there.</summary>
    private static bool Restored(string project)
    {
        string assets = Path.Combine(Path.GetDirectoryName(project)!, "obj", "project.assets.json");
        Assert.That(assets, Does.Exist, "Restore the solution first: this rule reads what each project restored.");

        using var document = JsonDocument.Parse(File.ReadAllText(assets));
        return document.RootElement.GetProperty("libraries")
            .EnumerateObject()
            .Any(library => library.Name.StartsWith(BrowserOnlyPackage + "/", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>No shared project asks for the package.</summary>
    [Test]
    public void NoSharedProject_NamesTheBrowserOnlyPackage() =>
        Assert.That(Projects().Where(Names).Select(Path.GetFileNameWithoutExtension), Is.Empty);

    /// <summary>No shared project gets the package through a package or a project it references.</summary>
    [Test]
    public void NoSharedProject_RestoresTheBrowserOnlyPackage() =>
        Assert.That(Projects().Where(Restored).Select(Path.GetFileNameWithoutExtension), Is.Empty);
}
