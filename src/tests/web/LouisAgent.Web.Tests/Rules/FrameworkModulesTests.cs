using System.Text.RegularExpressions;
using LouisAgent.Web.Scripts;

namespace LouisAgent.Web.Tests.Rules;

/// <summary>
/// The framework's scripts are modules beside their components (CL31): every path a framework class imports is a file
/// on disk, every function it invokes on a module is exported there, no class in the framework's web or a pack's calls
/// a global, no framework script but first-paint.js writes to the window, and a site's page lists nothing of ours but
/// first-paint.js. The rule it replaces only looked for two globals, and missed the download that one site defined
/// for everyone and the file viewer that kept calling a function the modules had dropped.
/// </summary>
public partial class FrameworkModulesTests
{
    private static readonly string Web = Path.Combine(TestPaths.RepoRoot, "src/web");

    /// <summary>The libraries whose classes import the framework's modules.</summary>
    private static readonly string[] Libraries =
        ["LouisAgent.Web", "LouisAgent.Web.Accounts"];

    /// <summary>Every class that may call the browser: the libraries' and the packs' web views (ADR 0086).</summary>
    private static IEnumerable<string> Callers() =>
        Libraries.Select(library => Path.Combine(Web, library))
            .Concat(Directory.EnumerateDirectories(Path.Combine(TestPaths.RepoRoot, "packs/web")))
            .SelectMany(Sources);

    /// <summary>A module's path as a class names it: <c>./_content/LouisAgent.Web/js/dialogs.js</c>.</summary>
    [GeneratedRegex("\"\\./_content/(louis-agent\\.web(?:\\.\\w+)?)/([A-Za-z0-9_./-]+\\.js)\"",
        RegexOptions.NonBacktracking)]
    private static partial Regex ModulePath();

    /// <summary>
    /// A function being invoked on a module: matches <c>InvokeVoidAsync("focus"</c> and gives <c>focus</c>.
    /// </summary>
    [GeneratedRegex("Invoke(?:Void)?Async(?:<[^>]+>)?\\(\"([A-Za-z]+)\"", RegexOptions.NonBacktracking)]
    private static partial Regex Invoked();

    /// <summary>
    /// A global being invoked, as the old scripts were: matches <c>InvokeVoidAsync("louisChat.renderCode"</c>.
    /// </summary>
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

    /// <summary>Every module a class names is a file on disk.</summary>
    [Test]
    public void EveryModuleAClassNames_IsOnDisk()
    {
        var missing = Callers()
            .SelectMany(file =>
                ModulePath().Matches(File.ReadAllText(file)).Select(m => (m.Groups[1].Value, m.Groups[2].Value)))
            .Distinct()
            .Where(path => !File.Exists(OnDisk(path.Item1, path.Item2)))
            .ToList();

        Assert.That(missing, Is.Empty);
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
        var read = PathsByName().Where(path => path.Key.StartsWith("FrameworkScripts.", StringComparison.Ordinal))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(read, Has.Count.EqualTo(constants), "each path constant is read by the rules");
            Assert.That(read.Where(path => !File.Exists(path.Value)).Select(path => path.Key), Is.Empty);
        });
    }

    /// <summary>
    /// F154: every module a class names is one the library serves: a script under its <c>wwwroot/js</c>, or one named
    /// for the component it sits beside (<c>X.razor.js</c>). A script beside a component under any other name is on
    /// disk but never served, and the page fails to load it.
    /// </summary>
    [Test]
    public void EveryModuleAClassNames_IsOneTheLibraryServes()
    {
        // The paths written out in a class, and those FrameworkScripts builds from its content path.
        const string content = "./_content/LouisAgent.Web/";
        var named = typeof(FrameworkScripts).GetFields()
            .Where(field => field is { IsLiteral: true } && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .Where(path => path.StartsWith(content, StringComparison.Ordinal))
            .Where(path => path.EndsWith(".js", StringComparison.Ordinal))
            .Select(path => path[content.Length..]);
        var written = Callers()
            .SelectMany(file => ModulePath().Matches(File.ReadAllText(file)).Select(m => m.Groups[2].Value));

        var unserved = named.Concat(written).Distinct()
            .Where(path => !path.StartsWith("js/", StringComparison.Ordinal)
                           && !path.EndsWith(".razor.js", StringComparison.Ordinal))
            .ToList();

        Assert.That(unserved, Is.Empty);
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
        foreach (string file in Callers())
        {
            string source = File.ReadAllText(file);
            var modules = ModulesNamed(source, paths).ToList();
            if (modules.Count == 0) continue;
            var exported = modules
                .SelectMany(module => Exported().Matches(File.ReadAllText(module)).Select(m => m.Groups[1].Value))
                .ToHashSet();
            string where = Path.GetRelativePath(Web, file);
            string named = string.Join(", ", modules.Select(m => Path.GetFileName(m)));
            problems.AddRange(Invoked().Matches(source).Select(m => m.Groups[1].Value).Distinct()
                .Where(name => !exported.Contains(name))
                .Select(name => $"{where}: {name} is not exported by {named}"));
        }

        Assert.That(problems, Is.Empty);
    }

    /// <summary>
    /// No class calls a global of ours on the window, as the old scripts were called: a module beside it, or the
    /// framework's. The browser's own storage is the browser's, not a script, and a class may call it as it is.
    /// </summary>
    [Test]
    public void NoClassInTheWebOrAPack_CallsAGlobal()
    {
        var callers = Callers()
            .SelectMany(file => InvokedGlobal().Matches(File.ReadAllText(file))
                .Select(m => m.Groups[1].Value)
                .Where(name => !name.StartsWith("localStorage.", StringComparison.Ordinal))
                .Select(name => $"{Path.GetRelativePath(TestPaths.RepoRoot, file)}: {name}"))
            .ToList();

        Assert.That(callers, Is.Empty);
    }

    /// <summary>Only first-paint.js, which runs before anything draws, writes to the window.</summary>
    [Test]
    public void NoFrameworkModule_WritesToTheWindow_ButFirstPaint()
    {
        var writers = Libraries
            .SelectMany(library =>
                Directory.EnumerateFiles(Path.Combine(Web, library), "*.js", SearchOption.AllDirectories))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") &&
                           !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(file => Path.GetFileName(file) != "first-paint.js" && WritesWindow().IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(Web, file))
            .ToList();

        Assert.That(writers, Is.Empty);
    }

    /// <summary>A site's page lists nothing of ours but first-paint.js; the modules load themselves.</summary>
    [Test]
    public void ASitesPage_ListsOnlyFirstPaint_OfOurs()
    {
        var listed = FrameworkWebSites.Folders()
            .Select(folder => Path.Combine(folder, "wwwroot", "index.html"))
            .Where(File.Exists)
            .SelectMany(page => File.ReadLines(page).Where(line =>
                    line.Contains("_content/louis-agent.", StringComparison.Ordinal) &&
                    line.Contains("<script", StringComparison.Ordinal))
                .Select(line =>
                    $"{Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(page)))}: {line.Trim()}"))
            .Where(line => !line.Contains("js/first-paint.js", StringComparison.Ordinal))
            .ToList();

        Assert.That(listed, Is.Empty);
    }

    /// <summary>
    /// What the browser keeps goes by a neutral name, the same for the first paint and for the settings.
    /// </summary>
    [TestCase("wwwroot/js/preferences.js")]
    [TestCase("wwwroot/js/first-paint.js")]
    [TestCase("Components/Chat/Shell/ChatShell.razor.js")]
    public void WhatTheBrowserKeeps_GoesByANeutralName(string file) =>
        Assert.That(File.ReadAllText(Path.Combine(Web, "LouisAgent.Web", file)),
            Does.Contain("\"chat.").And.Not.Contain("\"puls."));

    /// <summary>
    /// The script holds no words for the person: it says what went wrong, and the site's words say it.
    /// </summary>
    [Test]
    public void ThePreferences_NameAProblem_RatherThanSayingIt()
    {
        string script = File.ReadAllText(Path.Combine(Web, "LouisAgent.Web", "wwwroot/js/preferences.js"));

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
            // A constant built on the library's Content prefix names no library: it is the file's own.
            string own = Path.GetRelativePath(Web, file).Split(Path.DirectorySeparatorChar)[0];
            foreach (Match m in ConstantPath().Matches(File.ReadAllText(file)))
                paths[$"{Path.GetFileNameWithoutExtension(file)}.{m.Groups[1].Value}"] =
                    OnDisk(m.Groups[2].Success ? m.Groups[2].Value : own, m.Groups[3].Value);
        }

        return paths;
    }

    /// <summary>
    /// A path constant: matches <c>public const string Dialogs = $"{Content}js/dialogs.js";</c> and a path written out
    /// whole; doesn't match <c>private const string Content = "./_content/LouisAgent.Web/";</c>, which names no script.
    /// </summary>
    [GeneratedRegex(
        "public const string (\\w+) = (?:\\$\"\\{Content\\}|\")(?:\\./_content/(louis-agent\\.web(?:\\.\\w+)?)/)?([A-Za-z0-9_./-]+\\.js)\";",
        RegexOptions.NonBacktracking)]
    private static partial Regex ConstantPath();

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
            .Concat(ModulePath().Matches(source).Select(m => OnDisk(m.Groups[1].Value, m.Groups[2].Value)));

    /// <summary>The classes that hold modules for another, by name (<c>ChatModules</c>), with their source.</summary>
    private static Dictionary<string, string> Holders() =>
        Libraries.Select(library => Path.Combine(Web, library)).SelectMany(Sources)
            .Where(file => Path.GetFileName(file).EndsWith("Modules.cs", StringComparison.Ordinal))
            .ToDictionary(file => Path.GetFileNameWithoutExtension(file), File.ReadAllText, StringComparer.Ordinal);
}
