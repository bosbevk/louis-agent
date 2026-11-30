namespace LouisAgent.Web.Tests.Rules;

/// <summary>
/// The sites built on the framework's web, found on disk, so a new site comes under the rule without anyone listing it.
/// </summary>
internal static class FrameworkWebSites
{
    /// <summary>
    /// Every Blazor WebAssembly app under a demo's <c>web</c> folder, and under <c>src/site</c>, that references
    /// <c>LouisAgent.Web</c>. A plain library there that uses the framework, such as the one that reads what we are
    /// busy with, serves no page, so it is no site.
    /// </summary>
    public static IReadOnlyList<string> Folders() =>
    [
        .. TestPaths.Demos()
            .Select(demo => $"{demo}/web")
            .Append(Path.Combine(TestPaths.RepoRoot, "src", "site"))
            .Where(Directory.Exists)
            .SelectMany(Directory.EnumerateDirectories)
            .Where(IsASiteOnTheFramework)
            .Order()
    ];

    /// <summary>A site's own name, from its folder: <c>LouisAgent.Starter</c> is <c>starter</c>.</summary>
    public static string NameOf(string folder) => ProjectNames.ShortName(Path.GetFileName(folder), ProjectNames.Prefix);

    /// <summary>A site is a Blazor WebAssembly app whose project file points at the framework's.</summary>
    private static bool IsASiteOnTheFramework(string folder) =>
        Directory.EnumerateFiles(folder, "*.csproj")
            .Select(File.ReadAllText)
            .Any(project => project.Contains(BlazorAppSdk) && project.Contains(FrameworkProject));

    /// <summary>The SDK a Blazor WebAssembly app's project file names.</summary>
    private const string BlazorAppSdk = "Microsoft.NET.Sdk.BlazorWebAssembly";

    /// <summary>The framework's web, as a project file that references it names it.</summary>
    private const string FrameworkProject = "LouisAgent.Web.csproj";
}
