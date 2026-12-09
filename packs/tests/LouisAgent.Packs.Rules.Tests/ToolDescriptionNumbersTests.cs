using System.Globalization;
using System.Reflection;
using LouisAgent.Packs.Docs.Tools;
using LouisAgent.Packs.DotNet;
using LouisAgent.Packs.Files;
using LouisAgent.Packs.Files.Documents;
using LouisAgent.Packs.Git;
using LouisAgent.Packs.Shell;
using LouisAgent.Packs.Site.Tools.Cards;
using LouisAgent.Packs.Site.Tools.Forms;
using LouisAgent.Packs.Web;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Packs.Rules.Tests;

/// <summary>
/// Every number a tool's texts state is true. A "default N" is that parameter's own default, a cap is the tool's
/// named constant, read here from the constant itself, and any other number is an example listed with its reason. A
/// cap is the tool's own working, so a constant changed without its words, or words changed without the constant,
/// fails here.
/// </summary>
public class ToolDescriptionNumbersTests
{
    /// <summary>A megabyte, as the tools write a size: 1,048,576 bytes is "1 MB".</summary>
    private const long Megabyte = 1024 * 1024;

    /// <summary>Each tool with its texts the model reads: its description and each parameter's.</summary>
    private sealed record ToolTexts(string Name, MethodInfo Method, string Texts);

    /// <summary>The caps each tool's texts state, each read from the constant the tool works by.</summary>
    private static readonly Dictionary<string, long[]> Caps = new()
    {
        ["DotNetTools.DotNetBuild"] =
        [
            Whole(typeof(DotNetTools), "MostErrorsShown"),
            Whole(typeof(DotNetTools), "MostWarningsShown"), Minutes(typeof(DotNetTools), "BuildTimeout")
        ],
        ["DotNetTools.DotNetRestore"] = [Minutes(typeof(DotNetTools), "BuildTimeout")],
        ["DotNetTools.DotNetClean"] = [Minutes(typeof(DotNetTools), "BuildTimeout")],
        ["DotNetTools.DotNetTest"] =
        [
            Whole(typeof(DotNetTools), "MostFailuresShown"),
            Minutes(typeof(DotNetTools), "TestTimeout")
        ],
        ["DotNetTools.DotNetRun"] = [Whole(typeof(DotNetTools), "MostSeconds")],
        ["WorkspaceFileTools.ReadWorkspaceFile"] = [Whole(typeof(WorkspaceFileTools), "LargestRead") / Megabyte],
        ["WorkspaceBrowseTools.ListWorkspaceFiles"] = [Whole(typeof(WorkspaceBrowseTools), "MostEntries")],
        ["WorkspaceBrowseTools.ListDirectoryTree"] = [Whole(typeof(WorkspaceBrowseTools), "DeepestTree")],
        ["WorkspaceSearchTools.SearchWorkspace"] =
        [
            SearchHit.MostShown,
            Whole(typeof(WorkspaceSearchTools), "LargestSearched") / Megabyte,
            Whole(typeof(WorkspaceSearchTools), "MostMatches")
        ],
        ["WorkspaceSearchTools.FindFiles"] = [Whole(typeof(WorkspaceSearchTools), "MostFiles")],
        ["DocumentTools.ReadDocument"] = [Whole(typeof(DocumentTools), "MostChars")],
        ["DocumentTools.ReadTable"] = [Whole(typeof(DocumentTools), "MostRows")],
        ["DocsTools.SearchDocs"] = [Whole(typeof(DocsTools), "MostMatches")],
        ["GitHistoryTools.FileHistory"] = [Whole(typeof(GitHistoryTools), "MostCommits")],
        ["GitHistoryTools.SearchCommits"] = [Whole(typeof(GitHistoryTools), "MostCommits")],
        ["BashTools.BashRun"] = [Whole(typeof(BashTools), "MaxOutputChars"), Whole(typeof(BashTools), "MostSeconds")],
        ["PowerShellTools.PowerShellRun"] =
        [
            Whole(typeof(PowerShellTools), "MaxOutputChars"),
            Whole(typeof(PowerShellTools), "MostSeconds")
        ],
        ["PythonTools.PythonRun"] =
        [
            Whole(typeof(PythonTools), "MaxOutputChars"),
            Whole(typeof(PythonTools), "MostSeconds")
        ],
        ["PythonTools.PythonInstallPackages"] = [Minutes(typeof(PythonTools), "InstallTimeout")],
        ["CardTools.Offer"] = [OfferCheck.LabelLength, OfferCheck.WhyLength],
        ["CardTools.ShowReceipt"] = [ReceiptCheck.TitleLength, ReceiptCheck.LineLength],
        ["CardTools.AskFor"] = [FormCheck.LabelLength],
        ["WebTools.WebSearch"] = [Whole(typeof(WebTools), "MostResults")],
        ["WebTools.ReadRenderedPage"] = [Whole(typeof(WebTools), "MostChars")],
        ["WebTools.FetchUrl"] = [Whole(typeof(WebTools), "MostChars")]
    };

    /// <summary>
    /// The numbers a tool's texts state that are no cap of its own: an example the model may copy, a version of a
    /// program, the low end of a range (a count is at least one), or advice on a size.
    /// </summary>
    private static readonly Dictionary<string, long[]> Examples = new()
    {
        // The two sums its description gives as examples, "500*3/2" and "1*2/3".
        ["CalculatorTools.Calculate"] = [500, 1],
        // The chunk a long file is written in, advice to the model, not a limit the tool keeps.
        ["WorkspaceFileTools.WriteWorkspaceFile"] = [300],
        ["WorkspaceFileTools.AppendToFile"] = [300],
        // Counts that start at one.
        ["WorkspaceBrowseTools.ListDirectoryTree"] = [1],
        ["WorkspaceSearchTools.SearchWorkspace"] = [1],
        ["DocumentTools.ReadTable"] = [1],
        ["DocsTools.SearchDocs"] = [1],
        ["GitHistoryTools.FileHistory"] = [1],
        ["WebTools.WebSearch"] = [1],
        // Its example dates, 2026-10-01 and '2 weeks ago', and a count that starts at one.
        ["GitHistoryTools.SearchCommits"] = [2026, 10, 1, 2],
        // PowerShell 7 by its version; exit code 1 is PowerShell's own for an uncaught error.
        ["PowerShellTools.PowerShellRun"] = [7, 1],
        ["PowerShellTools.PowerShellInfo"] = [7],
        // Python 3 by its version.
        ["PythonTools.PythonRun"] = [3],
        // The dates in its example fact, "Fri 14 to Sun 16 Nov".
        ["CardTools.ShowCard"] = [14, 16]
    };

    /// <summary>A "default N" in a parameter's text is that parameter's own default.</summary>
    [Test]
    public void EveryStatedDefault_IsTheParametersOwn()
    {
        var wrong =
            from tool in Tools()
            from parameter in tool.Method.GetParameters()
            let text = parameter.GetCustomAttribute<DescriptionAttribute>()?.Description ?? ""
            from stated in NumbersAfter(text, "default ")
            where !parameter.HasDefaultValue ||
                  Convert.ToInt64(parameter.DefaultValue, CultureInfo.InvariantCulture) != stated
            select $"{tool.Name}({parameter.Name}): says default {stated}";

        Assert.That(string.Join('\n', wrong), Is.Empty);
    }

    /// <summary>Every number a tool's texts state is a default, a cap from its constant, or a listed example.</summary>
    [Test]
    public void EveryNumber_IsADefaultACapOrAnExample()
    {
        var unaccounted =
            from tool in Tools()
            let known = Known(tool)
            from number in Numbers(tool.Texts)
            where !known.Contains(number)
            select $"{tool.Name}: {number}";

        Assert.That(string.Join('\n', unaccounted.Distinct()), Is.Empty);
    }

    /// <summary>
    /// Every cap and example listed here is stated by the tool it names, so a constant changed alone, or a tool
    /// renamed, fails rather than leaving a row that checks nothing.
    /// </summary>
    [Test]
    public void EveryListedNumber_IsStatedByItsTool()
    {
        var texts = Tools().ToDictionary(tool => tool.Name, tool => Numbers(tool.Texts).ToHashSet());
        var unstated =
            from row in Caps.Concat(Examples)
            from number in row.Value
            where !texts.TryGetValue(row.Key, out var stated) || !stated.Contains(number)
            select $"{row.Key}: {number}";

        Assert.That(string.Join('\n', unstated), Is.Empty);
    }

    /// <summary>Every tool of every pack, named "class.method", with its texts.</summary>
    private static IEnumerable<ToolTexts> Tools() =>
        from pack in EveryPack.All
        from toolset in pack.Toolsets
        from type in toolset.ToolTypes ?? []
        from method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        let described = method.GetCustomAttribute<DescriptionAttribute>()
        where described is not null
        let parameters = method.GetParameters()
            .Select(p => p.GetCustomAttribute<DescriptionAttribute>()?.Description ?? "")
        select new ToolTexts($"{type.Name}.{method.Name}", method,
            string.Join('\n', parameters.Prepend(described.Description)));

    /// <summary>The numbers a tool's texts may state: its parameters' defaults, its caps and its examples.</summary>
    private static HashSet<long> Known(ToolTexts tool)
    {
        var defaults = tool.Method.GetParameters()
            .Where(p => p.HasDefaultValue && p.DefaultValue is int or long)
            .Select(p => Convert.ToInt64(p.DefaultValue, CultureInfo.InvariantCulture));
        var caps = Caps.GetValueOrDefault(tool.Name, []);
        var examples = Examples.GetValueOrDefault(tool.Name, []);
        return [.. defaults, .. caps, .. examples];
    }

    /// <summary>
    /// The whole numbers a text states, as a person writes them ("12,000", "1-100"). A number that is part of a word,
    /// a path, a version or a piece of code is left out: the 8 of UTF-8, the 0 of stash@{0}, the 5.1 of a version.
    /// </summary>
    private static IEnumerable<long> Numbers(string text)
    {
        int at = 0;
        while (at < text.Length)
        {
            if (!char.IsAsciiDigit(text[at]))
            {
                at++;
                continue;
            }

            int end = at;
            while (end < text.Length && (char.IsAsciiDigit(text[end]) || IsSeparatorInside(text, end))) end++;
            bool joined = IsJoined(text, at);
            bool dotted = end + 1 < text.Length && text[end] == '.' && char.IsAsciiDigit(text[end + 1]);
            while (dotted && end < text.Length && (char.IsAsciiDigit(text[end]) || text[end] == '.')) end++;
            if (!joined && !dotted) yield return Parse(text[at..end]);
            at = end;
        }
    }

    /// <summary>The numbers right after these words, as in "default 60".</summary>
    private static IEnumerable<long> NumbersAfter(string text, string words)
    {
        for (int at = text.IndexOf(words, StringComparison.Ordinal);
             at >= 0;
             at = text.IndexOf(words, at + words.Length, StringComparison.Ordinal))
        {
            foreach (long number in Numbers(text[(at + words.Length)..]).Take(1)) yield return number;
        }
    }

    /// <summary>
    /// Whether the digit here is part of a word, a path or code: it follows a letter, a digit or a mark of code, or a
    /// dash or a tilde that follows a letter (UTF-8, HEAD~1). After a space or a digit, a dash is a range and a
    /// tilde means "about".
    /// </summary>
    private static bool IsJoined(string text, int at)
    {
        if (at == 0) return false;
        char before = text[at - 1];
        if (char.IsAsciiLetterOrDigit(before) || "._/@${[*=>".Contains(before)) return true;
        return before is '-' or '~' && at > 1 && char.IsAsciiLetter(text[at - 2]);
    }

    /// <summary>A comma or an underscore between digits, as in 12,000 or 12_000.</summary>
    private static bool IsSeparatorInside(string text, int at) =>
        text[at] is ',' or '_' && at > 0 && at + 1 < text.Length && char.IsAsciiDigit(text[at - 1]) &&
        char.IsAsciiDigit(text[at + 1]);

    /// <summary>A number as written, its separators dropped.</summary>
    private static long Parse(string written) =>
        long.Parse(written.Replace(",", "").Replace("_", ""), CultureInfo.InvariantCulture);

    /// <summary>A whole-number constant of a tool, private or not, read by its name.</summary>
    private static long Whole(Type tool, string name) =>
        Convert.ToInt64(Field(tool, name).GetValue(null), CultureInfo.InvariantCulture);

    /// <summary>A time limit of a tool, in the whole minutes its description states.</summary>
    private static long Minutes(Type tool, string name) =>
        (long)((TimeSpan)Field(tool, name).GetValue(null)!).TotalMinutes;

    /// <summary>A tool's static field by its name; a rename fails here, naming what is missing.</summary>
    private static FieldInfo Field(Type tool, string name) =>
        tool.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) ??
        throw new MissingFieldException(tool.Name, name);
}
