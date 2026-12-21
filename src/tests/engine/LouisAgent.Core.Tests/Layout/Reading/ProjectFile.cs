using System.Xml;
using System.Xml.Linq;
using LouisAgent.Core.Tests.RepeatedNames.Scanning;

namespace LouisAgent.Core.Tests.Layout.Reading;

/// <summary>
/// A project file read as XML: the projects and packages it references and the usings it gives every file. An item
/// counts by its element, whatever its quotes or the order of its attributes, and a comment is no element, so a
/// reference written inside one never counts.
/// </summary>
/// <remarks>
/// A Gateway: the one place that knows a project file is XML. The rules ask its <see cref="Dependency"/> records,
/// so a rule reads the same whether a dependency came from a project file or from code, and a change in how MSBuild
/// writes an item is one change here.
/// </remarks>
/// <param name="Where">The project file's path, as a failure names it.</param>
/// <param name="Dependencies">
/// Every reference and every <c>Using</c> item, the build files' above the project's own.
/// </param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public sealed record ProjectFile(string Where, IReadOnlyList<Dependency> Dependencies)
{
    /// <summary>The build files MSBuild imports from the nearest folder above a project that holds each.</summary>
    private static readonly string[] BuildFiles = ["Directory.Build.props", "Directory.Build.targets"];

    /// <summary>The projects it references, each by its name.</summary>
    public IEnumerable<Dependency> References =>
        Dependencies.Where(dependency => dependency.Kind == DependencyKind.ProjectReference);

    /// <summary>The usings it gives every file of the project.</summary>
    public IEnumerable<Dependency> Usings =>
        Dependencies.Where(dependency => dependency.Kind == DependencyKind.ProjectUsing);

    /// <summary>
    /// Reads a project file's text; an item that only updates or removes has no Include and is left out.
    /// </summary>
    public static ProjectFile Parse(string xml, string where) => Parse(xml, where, folder: null);

    /// <summary>The projects it references, by the files they are in, from the repo's root.</summary>
    public IEnumerable<string> ReferencedFiles => References.Select(reference => reference.File).OfType<string>();

    /// <summary>
    /// Reads a project file's text; given the folder it is in, each reference also says the file it points at.
    /// </summary>
    private static ProjectFile Parse(string xml, string where, string? folder)
    {
        var document = XDocument.Parse(xml, LoadOptions.SetLineInfo);
        var dependencies = document.Descendants()
            .Select(item => DependencyOf(item, where, folder))
            .OfType<Dependency>()
            .ToList();
        return new ProjectFile(where, dependencies);
    }

    /// <summary>
    /// Reads a project file on disk, with the nearest build files above it, which MSBuild imports into it. No
    /// condition is evaluated, so an item counts whatever its condition says; a rule about a project's own items reads
    /// it with <see cref="Parse(string, string)"/>.
    /// </summary>
    public static ProjectFile For(string path)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var own = Parse(File.ReadAllText(path), SourceTree.Relative(path), folder);
        var above = BuildFiles
            .Select(name => Nearest(folder, name))
            .OfType<string>()
            .SelectMany(file => Parse(File.ReadAllText(file), SourceTree.Relative(file), Path.GetDirectoryName(file))
                .Dependencies);
        return own with { Dependencies = [.. above, .. own.Dependencies] };
    }

    /// <summary>The dependency an item names, by its element, or none for any other element.</summary>
    private static Dependency? DependencyOf(XElement item, string where, string? folder)
    {
        if (item.Attribute("Include")?.Value is not { Length: > 0 } include) return null;
        string line = $"{where}:{((IXmlLineInfo)item).LineNumber}";
        return item.Name.LocalName switch
        {
            "ProjectReference" => new Dependency(ProjectName(include), DependencyKind.ProjectReference, line,
                FileFrom(folder, include))
            { IsPrivate = KeepsAllAssetsPrivate(item) },
            "PackageReference" => new Dependency(include, DependencyKind.PackageReference, line),
            "Using" => new Dependency(include, DependencyKind.ProjectUsing, line),
            _ => null,
        };
    }

    /// <summary>
    /// Whether an item's <c>PrivateAssets</c> is <c>all</c>, written as an attribute or as an element inside it, as
    /// MSBuild takes either.
    /// </summary>
    private static bool KeepsAllAssetsPrivate(XElement item)
    {
        string? assets = item.Attribute("PrivateAssets")?.Value
                         ?? item.Elements().FirstOrDefault(child => child.Name.LocalName == "PrivateAssets")?.Value;
        return string.Equals(assets?.Trim(), "all", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A referenced project's name, its file's name without <c>.csproj</c>, read the same on Linux, where a backslash
    /// isn't a folder separator.
    /// </summary>
    private static string ProjectName(string include) => Path.GetFileNameWithoutExtension(include.Replace('\\', '/'));

    /// <summary>
    /// The file a reference points at, from the repo's root, followed from the project's folder however the include
    /// climbs; none when the folder isn't known.
    /// </summary>
    private static string? FileFrom(string? folder, string include) =>
        folder is null ? null : SourceTree.Relative(Path.GetFullPath(Path.Combine(folder, include.Replace('\\', '/'))));

    /// <summary>
    /// The nearest file of that name in the folder or one above it, as MSBuild looks for a build file.
    /// </summary>
    private static string? Nearest(string? folder, string name)
    {
        for (; folder is not null; folder = Path.GetDirectoryName(folder))
            if (File.Exists(Path.Combine(folder, name)))
                return Path.Combine(folder, name);
        return null;
    }
}
