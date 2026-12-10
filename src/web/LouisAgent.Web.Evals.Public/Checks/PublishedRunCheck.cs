using System.Reflection;
using System.Text.Json;
using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Json;

namespace LouisAgent.Web.Evals.Public.Checks;

/// <summary>
/// Reads every field of a run before it is published with a site, and hands back every problem it finds, each with
/// the field it is in: a key, an e-mail address outside example.com, a path on someone's machine, or a flip's note.
/// </summary>
/// <remarks>
/// It reads the run as its JSON, the shape the published file has, so every string in it is read, a field added to
/// the run later too, and each problem's place is the path a person finds it at in the file. What it can't judge, a
/// person reads before the file is copied.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
public static class PublishedRunCheck
{
    /// <summary>How many characters a key's secret part has at least; shorter is a word, not a key.</summary>
    public const int ShortestKey = 16;

    /// <summary>The domain set aside for examples, whose addresses anyone may read.</summary>
    public const string ExampleDomain = "example.com";

    /// <summary>The starts of the keys a run could hold: Anthropic's, GitHub's, and a bearer token.</summary>
    private static readonly string[] KeyStarts = ["sk-ant-", "ghp_", "Bearer "];

    /// <summary>The name of a setting that holds a key.</summary>
    private const string KeySetting = "ApiKey";

    /// <summary>Where a Windows user's own folders start, after the drive's letter, either way of slashing.</summary>
    private static readonly string[] WindowsUserFolders = [@":\Users\", ":/Users/"];

    /// <summary>Where a Linux user's own folders start.</summary>
    private const string LinuxUserFolders = "/home/";

    /// <summary>A mark's flip, as the run's JSON names it.</summary>
    private static readonly string FlipName = JsonName<Mark>(nameof(Mark.Flip));

    /// <summary>A flip's note, as the run's JSON names it.</summary>
    private static readonly string NoteName = JsonName<Flip>(nameof(Flip.Note));

    /// <summary>Everything in the run that keeps it from being published; none for a run a stranger may read.</summary>
    public static IReadOnlyList<PublishProblem> FindProblems(EvalRun run)
    {
        var problems = new List<PublishProblem>();
        Read(JsonSerializer.SerializeToElement(run, RunJson.Options), "", problems);
        return problems;
    }

    /// <summary>Reads one value of the run's JSON at its path, and everything inside it.</summary>
    private static void Read(JsonElement value, string where, List<PublishProblem> problems)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var field in value.EnumerateObject())
                    Read(field.Value, where.Length == 0 ? field.Name : $"{where}.{field.Name}", problems);
                break;
            case JsonValueKind.Array:
                int at = 0;
                foreach (var item in value.EnumerateArray()) Read(item, $"{where}[{at++}]", problems);
                break;
            case JsonValueKind.String:
                problems.AddRange(FindIn(value.GetString()!, where).Select(kind => new PublishProblem(kind, where)));
                break;
        }
    }

    /// <summary>Each kind of problem one string of the run holds.</summary>
    private static IEnumerable<PublishProblemKind> FindIn(string text, string where)
    {
        if (IsAFlipsNote(where)) yield return PublishProblemKind.FlipNote;
        if (HoldsAKey(text)) yield return PublishProblemKind.Key;
        if (HoldsAnEmailAddress(text)) yield return PublishProblemKind.EmailAddress;
        if (HoldsAMachinePath(text)) yield return PublishProblemKind.MachinePath;
    }

    /// <summary>A note a person wrote on a flip: a flip says only that the judge was overruled.</summary>
    private static bool IsAFlipsNote(string where) =>
        where.EndsWith($".{FlipName}.{NoteName}", StringComparison.Ordinal);

    /// <summary>A known key's start, or the key setting given a value, followed by a secret long enough.</summary>
    private static bool HoldsAKey(string text) =>
        KeyStarts.Any(start => FollowsWithASecret(text, start, separated: false)) ||
        FollowsWithASecret(text, KeySetting, separated: true);

    /// <summary>
    /// Whether, somewhere in the text, <paramref name="start"/> is followed by a secret; a setting's name first by a
    /// colon or an equals sign, with quotes and spaces around it.
    /// </summary>
    private static bool FollowsWithASecret(string text, string start, bool separated)
    {
        for (int at = text.IndexOf(start, StringComparison.OrdinalIgnoreCase); at >= 0;
             at = text.IndexOf(start, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            int secret = at + start.Length;
            if (separated) secret = SkipSeparator(text, secret);
            if (secret >= 0 && CountWhile(text, secret, IsKeyCharacter) >= ShortestKey) return true;
        }

        return false;
    }

    /// <summary>Where a setting's value starts after its colon or equals sign; none when there is neither.</summary>
    private static int SkipSeparator(string text, int at)
    {
        int end = at + CountWhile(text, at, c => c is '"' or '\'' or ':' or '=' or ' ');
        bool hasOne = text.AsSpan(at, end - at).IndexOfAny(':', '=') >= 0;
        return hasOne ? end : -1;
    }

    /// <summary>A character a key or a token is written with.</summary>
    private static bool IsKeyCharacter(char c) =>
        char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '~' or '+' or '/' or '=';

    /// <summary>An address with a name, an at sign and a domain ending in letters, not example.com's.</summary>
    private static bool HoldsAnEmailAddress(string text)
    {
        for (int at = text.IndexOf('@'); at >= 0; at = text.IndexOf('@', at + 1))
        {
            bool hasAName = at > 0 && IsAddressCharacter(text[at - 1]);
            string domain = text.Substring(at + 1, CountWhile(text, at + 1, IsDomainCharacter)).TrimEnd('.');
            if (hasAName && IsAMailDomain(domain) && !IsAnExample(domain)) return true;
        }

        return false;
    }

    /// <summary>A domain mail goes to: named parts, the last one letters only.</summary>
    private static bool IsAMailDomain(string domain)
    {
        int dot = domain.LastIndexOf('.');
        return dot > 0 && domain.Length - dot > 2 && domain[(dot + 1)..].All(char.IsAsciiLetter);
    }

    /// <summary>The example domain, or a name under it.</summary>
    private static bool IsAnExample(string domain) =>
        domain.Equals(ExampleDomain, StringComparison.OrdinalIgnoreCase) ||
        domain.EndsWith($".{ExampleDomain}", StringComparison.OrdinalIgnoreCase);

    /// <summary>A character of an address's name.</summary>
    private static bool IsAddressCharacter(char c) =>
        char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '%' or '+' or '-';

    /// <summary>A character of a domain.</summary>
    private static bool IsDomainCharacter(char c) => char.IsAsciiLetterOrDigit(c) || c is '.' or '-';

    /// <summary>
    /// A user's own folder on Windows or Linux, also as a tool's JSON escapes it; a web address's own /home/ is not
    /// one.
    /// </summary>
    private static bool HoldsAMachinePath(string text)
    {
        string unescaped = text.Replace(@"\\", @"\");
        if (WindowsUserFolders.Any(folder => unescaped.Contains(folder, StringComparison.OrdinalIgnoreCase)))
            return true;

        for (int at = text.IndexOf(LinuxUserFolders, StringComparison.Ordinal); at >= 0;
             at = text.IndexOf(LinuxUserFolders, at + 1, StringComparison.Ordinal))
        {
            // Inside a web address, /home/ follows the host's or a folder's name, which a user's folder never does.
            bool startsAPath = at == 0 || (!IsDomainCharacter(text[at - 1]) && text[at - 1] != '_');
            if (startsAPath && GoesPastTheUsersName(text, at + LinuxUserFolders.Length)) return true;
        }

        return false;
    }

    /// <summary>
    /// A user's name, then a slash and a folder or a file in it, not a page's number. A leaked folder goes on past the
    /// user's name, and a user's name can't be told from a site's place by its spelling.
    /// </summary>
    private static bool GoesPastTheUsersName(string text, int name)
    {
        int slash = name + CountWhile(text, name, IsAddressCharacter);
        if (slash == name || slash >= text.Length || text[slash] != '/') return false;

        int inside = CountWhile(text, slash + 1, IsAddressCharacter);
        return inside > 0 && !text.Substring(slash + 1, inside).All(char.IsAsciiDigit);
    }

    /// <summary>How many characters from <paramref name="at"/> on are of the kind asked.</summary>
    private static int CountWhile(string text, int at, Func<char, bool> isOfTheKind)
    {
        int end = at;
        while (end < text.Length && isOfTheKind(text[end])) end++;
        return end - at;
    }

    /// <summary>A record's member as the run's JSON names it, asked of the run's own options.</summary>
    private static string JsonName<T>(string member) =>
        RunJson.Options.GetTypeInfo(typeof(T)).Properties
            .Single(property => (property.AttributeProvider as MemberInfo)?.Name == member).Name;
}
