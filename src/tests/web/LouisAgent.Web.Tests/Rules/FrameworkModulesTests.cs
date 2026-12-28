using System.Text.RegularExpressions;
using LouisAgent.Web.Scripts;

namespace LouisAgent.Web.Tests.Rules;

/// <summary>
/// The framework's scripts are modules: what a class names is served and exports what it calls, nothing reaches for the
/// window, and a site's page lists nothing of ours but first-paint.js and the carried files under <c>lib/</c> that it
/// may. Each rule also checks that it found something to read, so none passes by reading nothing.
/// </summary>
public partial class FrameworkModulesTests
{
    private static readonly string Web = Path.Combine(TestPaths.RepoRoot, "src/web");

    /// <summary>The library that holds the framework's own scripts.</summary>
    private const string FrameworkLibrary = "LouisAgent.Web";

    /// <summary>Other makers' scripts the library carries, which a site's page may list. None is a module.</summary>
    private static readonly string[] CarriedScripts =
    [
        "lib/bootstrap/bootstrap.bundle.min.js",
        "lib/highlight/highlight.min.js",
        "lib/highlight/languages/powershell.min.js",
        "lib/highlight/languages/dockerfile.min.js"
    ];

    /// <summary>The browser's own two storages: a site's, and one tab's.</summary>
    private static readonly string[] BrowserStorages = ["localStorage.", "sessionStorage."];

    /// <summary>The libraries whose classes import the framework's modules.</summary>
    private static readonly string[] Libraries = [FrameworkLibrary, $"{FrameworkLibrary}.Accounts"];

    /// <summary>Every class that may call the browser: the libraries' and the packs' web views (ADR 0086).</summary>
    private static IEnumerable<string> Callers() =>
        Libraries.Select(library => Path.Combine(Web, library))
            .Concat(Directory.EnumerateDirectories(Path.Combine(TestPaths.RepoRoot, "packs/web")))
            .SelectMany(Sources);

    /// <summary>The address a library's files are served under.</summary>
    private static string ContentAddress(string library) => $"./_content/{library}/";

    /// <summary>The modules a source writes out in full, each by its library and its file there.</summary>
    private static IEnumerable<(string Library, string File)> ReadWrittenPaths(string source) =>
        Libraries.SelectMany(library => source.Split($"\"{ContentAddress(library)}").Skip(1)
            .Select(rest => (Library: library, File: rest.Split('"')[0]))
            .Where(path => path.File.EndsWith(".js", StringComparison.Ordinal)));

    /// <summary>The scripts a source's public constants name, each by the constant, its library and its file.</summary>
    private static IEnumerable<(string Name, string Library, string File)> ReadConstantPaths(string source, string own)
    {
        foreach (string declared in source.Split("public const string ").Skip(1))
        {
            // The declaration ends at its semicolon, and its value is the quoted text in it.
            string[] parts = declared.Split(';')[0].Split('"');
            if (parts.Length < 2 || !parts[1].EndsWith(".js", StringComparison.Ordinal)) continue;

            // A value built on the file's Content prefix names no library: it is the file's own.
            string name = parts[0].Split('=')[0].Trim();
            string value = parts[1].Replace("{Content}", "", StringComparison.Ordinal);
            string? named = Libraries.FirstOrDefault(library =>
                value.StartsWith(ContentAddress(library), StringComparison.Ordinal));
            yield return named is null ? (name, own, value) : (name, named, value[ContentAddress(named).Length..]);
        }
    }

    /// <summary>
    /// A function being invoked on a module: matches <c>InvokeVoidAsync("focus"</c> and gives <c>focus</c>.
    /// </summary>
    [GeneratedRegex("Invoke(?:Void)?Async(?:<[^>]+>)?\\(\"([A-Za-z]+)\"", RegexOptions.NonBacktracking)]
    private static partial Regex Invoked();

    /// <summary>A global being invoked: matches <c>InvokeVoidAsync("louisChat.renderCode"</c>.</summary>
    [GeneratedRegex("Invoke(?:Void)?Async(?:<[^>]+>)?\\(\"([A-Za-z]+\\.[A-Za-z]+)\"", RegexOptions.NonBacktracking)]
    private static partial Regex InvokedGlobal();

    /// <summary>A module's export: matches <c>export function focus(</c> and <c>export const focus =</c>.</summary>
    [GeneratedRegex("export (?:async )?(?:function|const|let) ([A-Za-z]+)", RegexOptions.NonBacktracking)]
    private static partial Regex Exported();

    /// <summary>A script writing a global: matches <c>window.chatUi =</c>.</summary>
    [GeneratedRegex("window\\.[A-Za-z]+\\s*=", RegexOptions.NonBacktracking)]
    private static partial Regex WritesWindow();

    /// <summary>A path a class names, as a file on disk.</summary>
    private static string OnDisk(string library, string path) => Path.Combine(Web, library,
        path.StartsWith("js/", StringComparison.Ordinal) ? "wwwroot/" + path : path);

    /// <summary>A project's C# files, the build's own left out.</summary>
    private static IEnumerable<string> Sources(string project) =>
        Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));

    /// <summary>Every module a class names, by constant or written out, is a file on disk.</summary>
    [Test]
    public void EveryModuleAClassNames_IsOnDisk()
    {
        var paths = PathsByName();
        var named = Callers()
            .SelectMany(file => NamedDirectly(File.ReadAllText(file), paths))
            .Distinct()
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(named, Is.Not.Empty, "no class was found to name a module");
            Assert.That(named.Where(path => !File.Exists(path)), Is.Empty);
        });
    }

    /// <summary>
    /// The two path readers read a path under the content address the library really has, which no class writes out
    /// for the other rules to try them on.
    /// </summary>
    [Test]
    public void ThePathReaders_ReadAPathAsTheLibraryWritesIt()
    {
        var written = ReadWrittenPaths($"\"{FrameworkScripts.Dialogs}\"");
        var constant = ReadConstantPaths($"public const string Dialogs = \"{FrameworkScripts.Dialogs}\";", "none");

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(new[] { (FrameworkLibrary, "js/dialogs.js") }), "a path written out");
            Assert.That(constant, Is.EqualTo(new[] { ("Dialogs", FrameworkLibrary, "js/dialogs.js") }),
                "a path constant");
        });
    }

    /// <summary>
    /// Every module <see cref="FrameworkScripts"/> names is read by this file's rules and is a file on disk, so a
    /// component moved to another folder can't leave its script's path behind.
    /// </summary>
    [Test]
    public void EveryScriptTheFrameworkNames_IsReadAndOnDisk()
    {
        int constants = typeof(FrameworkScripts).GetFields()
            .Count(field => field is { IsLiteral: true } && field.FieldType == typeof(string)
                                                          && ((string)field.GetRawConstantValue()!).EndsWith(".js",
                                                              StringComparison.Ordinal));
        var read = PathsByName()
            .Where(path => path.Key.StartsWith($"{nameof(FrameworkScripts)}.", StringComparison.Ordinal))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(constants, Is.Positive, "no path constant was found");
            Assert.That(read, Has.Count.EqualTo(constants), "each path constant is read by the rules");
            Assert.That(read.Where(path => !File.Exists(path.Value)).Select(path => path.Key), Is.Empty);
        });
    }

    /// <summary>
    /// Every module a class names is one the library serves: a script under its <c>wwwroot/js</c>, or one named for the
    /// component it sits beside (<c>X.razor.js</c>). Under any other name it is on disk but the page fails to load it.
    /// </summary>
    [Test]
    public void EveryModuleAClassNames_IsOneTheLibraryServes()
    {
        // The paths written out in a class, and those FrameworkScripts builds from its content path.
        string content = ContentAddress(FrameworkLibrary);
        var named = typeof(FrameworkScripts).GetFields()
            .Where(field => field is { IsLiteral: true } && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .Where(path => path.StartsWith(content, StringComparison.Ordinal))
            .Where(path => path.EndsWith(".js", StringComparison.Ordinal))
            .Select(path => path[content.Length..]);
        var written = Callers()
            .SelectMany(file => ReadWrittenPaths(File.ReadAllText(file)).Select(path => path.File));
        var all = named.Concat(written).Distinct().ToList();

        var unserved = all
            .Where(path => !path.StartsWith("js/", StringComparison.Ordinal)
                           && !path.EndsWith(".razor.js", StringComparison.Ordinal))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(all, Is.Not.Empty, "no module path was found");
            Assert.That(unserved, Is.Empty);
        });
    }

    /// <summary>
    /// Every function a class invokes on a module is exported by a module that class names. A class names its modules
    /// through <see cref="FrameworkScripts"/> (or its library's own paths), so the paths are read from that class
    /// and the names from the calls.
    /// </summary>
    [Test]
    public void EveryFunctionAClassInvokes_IsExportedByAModuleItNames()
    {
        var paths = PathsByName();
        var problems = new List<string>();
        int checkedCalls = 0;
        foreach (string file in Callers())
        {
            string source = File.ReadAllText(file);
            var modules = ModulesNamed(source, paths).ToList();
            if (modules.Count == 0) continue;
            var exported = modules
                .SelectMany(module => Exported().Matches(File.ReadAllText(module)).Select(m => m.Groups[1].Value))
                .ToHashSet();
            var invoked = Invoked().Matches(source).Select(m => m.Groups[1].Value).Distinct().ToList();
            checkedCalls += invoked.Count;
            string where = Path.GetRelativePath(Web, file);
            string named = string.Join(", ", modules.Select(m => Path.GetFileName(m)));
            problems.AddRange(invoked.Where(name => !exported.Contains(name))
                .Select(name => $"{where}: {name} is not exported by {named}"));
        }

        Assert.Multiple(() =>
        {
            Assert.That(checkedCalls, Is.Positive, "no call on a module was found");
            Assert.That(problems, Is.Empty);
        });
    }

    /// <summary>
    /// No class calls a global of ours on the window: a module beside it, or the framework's. The browser's own storage
    /// is the browser's, not a script, and a class may call it as it is.
    /// </summary>
    [Test]
    public void NoClassInTheWebOrAPack_CallsAGlobal()
    {
        var sources = Callers().ToList();
        var callers = sources
            .SelectMany(file => InvokedGlobal().Matches(File.ReadAllText(file))
                .Select(m => m.Groups[1].Value)
                .Where(name => !BrowserStorages.Any(own => name.StartsWith(own, StringComparison.Ordinal)))
                .Select(name => $"{Path.GetRelativePath(TestPaths.RepoRoot, file)}: {name}"))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(sources, Is.Not.Empty, "no class was found to read");
            Assert.That(callers, Is.Empty);
        });
    }

    /// <summary>Only first-paint.js, which runs before anything draws, writes to the window.</summary>
    [Test]
    public void NoFrameworkModule_WritesToTheWindow_ButFirstPaint()
    {
        var scripts = Libraries
            .SelectMany(library =>
                Directory.EnumerateFiles(Path.Combine(Web, library), "*.js", SearchOption.AllDirectories))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") &&
                           !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}lib{Path.DirectorySeparatorChar}"))
            .ToList();
        var writers = scripts
            .Where(file => Path.GetFileName(file) != "first-paint.js" && WritesWindow().IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(Web, file))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(scripts, Is.Not.Empty, "no script was found to read");
            Assert.That(writers, Is.Empty);
        });
    }

    /// <summary>
    /// A site's page lists nothing of ours but first-paint.js and the carried scripts; the modules load themselves.
    /// </summary>
    [Test]
    public void ASitesPage_ListsOnlyFirstPaint_OfOurs()
    {
        const string firstPaint = "js/first-paint.js";
        var pages = FrameworkWebSites.Folders()
            .Where(folder => File.Exists(Path.Combine(folder, "wwwroot", "index.html")))
            .Select(folder => (Site: Path.GetFileName(folder), Scripts: ListOurScripts(folder)))
            .ToList();
        var others = pages.SelectMany(page => page.Scripts
            .Where(line => !line.Contains(firstPaint, StringComparison.Ordinal))
            .Where(line => !CarriedScripts.Any(script => line.Contains($"/{script}\"", StringComparison.Ordinal)))
            .Select(line => $"{page.Site}: {line}"));

        Assert.Multiple(() =>
        {
            Assert.That(pages, Is.Not.Empty, "no site's page was found");
            Assert.That(pages.Where(page => !page.Scripts.Any(line => line.Contains(firstPaint))).Select(p => p.Site),
                Is.Empty, "each page's first-paint line is read");
            Assert.That(others, Is.Empty);
        });
    }

    /// <summary>The lines of a site's page that list a script of one of the framework's projects.</summary>
    private static List<string> ListOurScripts(string site) =>
        File.ReadLines(Path.Combine(site, "wwwroot", "index.html"))
            .Where(line => line.Contains($"_content/{ProjectNames.Prefix}", StringComparison.Ordinal) &&
                           line.Contains("<script", StringComparison.Ordinal))
            .Select(line => line.Trim())
            .ToList();

    /// <summary>
    /// What the browser keeps goes by a neutral name, the same for the first paint and for the settings.
    /// </summary>
    [TestCase("wwwroot/js/preferences.js")]
    [TestCase("wwwroot/js/first-paint.js")]
    [TestCase("Components/Chat/Shell/ChatShell.razor.js")]
    public void WhatTheBrowserKeeps_GoesByANeutralName(string file) =>
        Assert.That(File.ReadAllText(Path.Combine(Web, FrameworkLibrary, file)),
            Does.Contain("\"chat.").And.Not.Contain("\"puls."));

    /// <summary>
    /// The script holds no words for the person: it says what went wrong, and the site's words say it.
    /// </summary>
    [Test]
    public void ThePreferences_NameAProblem_RatherThanSayingIt()
    {
        string script = File.ReadAllText(Path.Combine(Web, FrameworkLibrary, "wwwroot/js/preferences.js"));

        Assert.That(script, Does.Contain("\"denied\"").And.Contain("error: \"no-browser\""));
        Assert.That(script, Does.Not.Contain("accept-language=af"), "the place's language is the site's");
    }

    /// <summary>
    /// The constants of <see cref="FrameworkScripts"/> and the account library's, by name, as the classes use them.
    /// </summary>
    private static Dictionary<string, string> PathsByName()
    {
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string file in Libraries.Select(library => Path.Combine(Web, library)).SelectMany(Sources)
                     .Where(file => Path.GetFileName(file).EndsWith("Scripts.cs", StringComparison.Ordinal)))
        {
            string own = Path.GetRelativePath(Web, file).Split(Path.DirectorySeparatorChar)[0];
            foreach (var constant in ReadConstantPaths(File.ReadAllText(file), own))
                paths[$"{Path.GetFileNameWithoutExtension(file)}.{constant.Name}"] =
                    OnDisk(constant.Library, constant.File);
        }

        return paths;
    }

    /// <summary>
    /// The modules a source names, by constant (<c>FrameworkScripts.Dialogs</c>) or by path; a class that holds
    /// several for another (<c>ChatModules</c>) lends it the ones it names.
    /// </summary>
    private static IEnumerable<string> ModulesNamed(string source, Dictionary<string, string> paths) =>
        NamedDirectly(source, paths)
            .Concat(Holders().Where(h => source.Contains(h.Key, StringComparison.Ordinal))
                .SelectMany(h => NamedDirectly(h.Value, paths)))
            .Distinct();

    /// <summary>
    /// The modules a source names itself, by constant or by path; a holder's own are read this way, once.
    /// </summary>
    private static IEnumerable<string> NamedDirectly(string source, Dictionary<string, string> paths) =>
        paths.Where(p => source.Contains(p.Key, StringComparison.Ordinal)).Select(p => p.Value)
            .Concat(ReadWrittenPaths(source).Select(path => OnDisk(path.Library, path.File)));

    /// <summary>The classes that hold modules for another, by name (<c>ChatModules</c>), with their source.</summary>
    private static Dictionary<string, string> Holders() =>
        Libraries.Select(library => Path.Combine(Web, library)).SelectMany(Sources)
            .Where(file => Path.GetFileName(file).EndsWith("Modules.cs", StringComparison.Ordinal))
            .ToDictionary(file => Path.GetFileNameWithoutExtension(file), File.ReadAllText, StringComparer.Ordinal);
}
