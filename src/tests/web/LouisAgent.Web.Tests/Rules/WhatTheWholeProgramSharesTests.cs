using LouisAgent.Testing.Repository;

namespace LouisAgent.Web.Tests.Rules;

/// <summary>
/// What the shared web, the packs' views and the sites keep for the whole program is this list and nothing more, so
/// whoever adds to it asks first whether two people may share it.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
public class WhatTheWholeProgramSharesTests
{
    /// <summary>One thing two people may share: the file that registers it, and the words that do.</summary>
    private sealed record Shared(string File, string Registration)
    {
        /// <summary>Whether this line of code is the one it names.</summary>
        public bool Names(CodeLine line) =>
            line.File == File && line.Code.Contains(Registration, StringComparison.Ordinal);
    }

    /// <summary>One line of code, and the file it is in.</summary>
    private sealed record CodeLine(string File, string Code);

    /// <summary>Where a site names its areas.</summary>
    private const string Builder = "src/web/LouisAgent.Web/Components/Areas/SiteAreasBuilder.cs";

    /// <summary>The area of the public evals.</summary>
    private const string PublicEvals = "src/web/LouisAgent.Web.Evals.Public/PublicEvalsArea.cs";

    /// <summary>Words, addresses, lists and a clock: the same for everyone, and nothing of a person.</summary>
    private static readonly Shared[] MayBeShared =
    [
        new(Builder, "TryAddSingleton(packViews)"),
        new(Builder, "TryAddSingleton(overview)"),
        new(Builder, "TryAddSingleton(demos)"),
        new(Builder, "TryAddSingleton(suggestions)"),
        new(Builder, "TryAddSingleton(opening)"),
        new(Builder, "TryAddSingleton(byClock)"),
        new(Builder, "TryAddSingleton(named)"),
        new(Builder, "TryAddSingleton(new SiteFrames("),
        new(Builder, "TryAddSingleton(areas)"),
        new(Builder, "TryAddSingleton(pages)"),
        new("src/web/LouisAgent.Web/Components/Areas/SiteAreasServices.cs", "TryAddSingleton(new ChatText())"),
        new("src/web/LouisAgent.Web.Accounts/Client/AccountServices.cs", "TryAddSingleton(new AccountText())"),
        new("src/web/LouisAgent.Web.Docs/DocsArea.cs", "AddSingleton(address)"),
        new("src/web/LouisAgent.Web.Evals/EvalsArea.cs", "TryAddSingleton(TimeProvider.System)"),
        new(PublicEvals, "TryAddSingleton<PublicRunAddresses>()"),
        new(PublicEvals, "TryAddSingleton(site)"),
        new("src/web/LouisAgent.Web.Framework/FrameworkArea.cs", "AddSingleton(contents(FrameworkContents.All))"),
        new("src/web/LouisAgent.Web.Places/PlacesArea.cs", "TryAddSingleton(provider =>")
    ];

    /// <summary>The web libraries, the packs' views and every site.</summary>
    private static IEnumerable<string> ListFolders() =>
        new[] { "src/web", "packs/web" }
            .Select(folder => Path.Combine(TestPaths.RepoRoot, folder))
            .Concat(FrameworkWebSites.Folders());

    /// <summary>A folder's lines of C#, the comments left out.</summary>
    private static List<CodeLine> ReadCode(string folder) =>
    [
        .. RepositoryWalk.EnumerateFiles(folder, "*.cs")
            .SelectMany(file => File.ReadLines(file)
                .Select(line => new CodeLine(
                    Path.GetRelativePath(TestPaths.RepoRoot, file).Replace(Path.DirectorySeparatorChar, '/'),
                    line.Trim())))
            .Where(line => !line.Code.StartsWith("//", StringComparison.Ordinal))
    ];

    /// <summary>Each line that keeps something for the whole program is one entry, and each entry one line.</summary>
    [Test]
    public void WhatIsKeptForTheWholeProgram_IsThisList()
    {
        var read = ListFolders().Select(folder => (Folder: folder, Code: ReadCode(folder))).ToList();
        var kept = read.SelectMany(from => from.Code)
            .Where(line => line.Code.Contains("Singleton", StringComparison.Ordinal))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(read.Where(from => from.Code.Count == 0).Select(from => from.Folder), Is.Empty,
                "a folder gave no code to read");
            Assert.That(kept.Where(line => MayBeShared.Count(shared => shared.Names(line)) != 1), Is.Empty,
                "May two people share it? If not, register it with AddScoped. If so, add it to the list");
            Assert.That(MayBeShared.Where(shared => kept.Count(shared.Names) != 1), Is.Empty,
                "each entry is one line of code: take off the ones that are gone");
        });
    }
}
