using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Headers;

namespace LouisAgent.Packs.Rules.Tests.Prompts;

/// <summary>
/// A prompt never says a rule twice: no two files that go into the same prompt share a run of ten words, and no file
/// repeats one of its own. A rule said in two places drifts apart, and the model obeys the louder one. It catches a
/// rule copied, not one reworded, so it backs each identity's own tests and never stands in for them.
/// </summary>
public class EachRuleIsSaidOnceTests
{
    /// <summary>How many words in a row make a rule said twice.</summary>
    private const int RunLength = 10;

    /// <summary>
    /// Every prompt an agent of this repository is given, each as the files it is made of: a mode's voice with its
    /// identity's skills and the principles, a subagent's voice with the principles, a lookup agent's with its base
    /// and the principles. A model's own file stands in place of its base, never beside it.
    /// </summary>
    [Test]
    public void NoPrompt_SaysARuleTwice()
    {
        var prompts = RepoPrompts.All().ToDictionary(p => p.Path, p => Words(p.Path, p.Text));
        var groups = Groups(prompts.Keys.ToList()).ToList();

        var repeats = groups.SelectMany(group => Repeats(group, prompts)).Distinct().ToList();

        Assert.That(groups, Has.Count.GreaterThan(5), "the prompts were found");
        Assert.That(repeats, Is.Empty, $"say each rule once, where it belongs:{Environment.NewLine}"
                                      + string.Join(Environment.NewLine, repeats));
    }

    /// <summary>Each set of files that go into one prompt, by their paths.</summary>
    private static IEnumerable<IReadOnlyList<string>> Groups(IReadOnlyList<string> paths)
    {
        string principles = $"{PromptFolder.Shared.Wire()}/principles.md";
        string agents = $"{PromptFolder.Agents.Wire()}/";
        var identities = paths.Where(path => path.StartsWith(agents, StringComparison.Ordinal))
            .Select(path => path.Split('/')[1]).Distinct();

        foreach (string identity in identities)
        {
            string root = $"{agents}{identity}/";
            var own = paths.Where(path => path.StartsWith(root, StringComparison.Ordinal)).ToList();
            var models = own.Where(SkillFiles.IsVariant).Select(ModelOf).Distinct().Prepend(null).ToList();
            var skills = own.Where(path => path.StartsWith(SkillFiles.SkillsOf(identity), StringComparison.Ordinal)
                                           && !SkillFiles.IsVariant(path)).ToList();
            var voices = own.Where(path => !SkillFiles.IsVariant(path) && path.Count(c => c == '/') == 2
                                           && Path.GetFileName(path) != PromptFileName.Lookup.Wire()).ToList();

            foreach (string? model in models)
            {
                string Pick(string file) => model is not null && own.Contains(SkillFiles.VariantOf(file, model))
                    ? SkillFiles.VariantOf(file, model)
                    : file;

                foreach (string voice in voices)
                    yield return [principles, Pick(voice), .. skills.Select(Pick)];

                foreach (string voice in VoicesUnder(own, $"{root}{PromptFolder.Subagents.Wire()}/"))
                    yield return [principles, Pick(voice)];

                foreach (string voice in VoicesUnder(own, $"{root}{PromptFolder.Lookups.Wire()}/"))
                    yield return [principles, Pick($"{root}{PromptFileName.Lookup.Wire()}"), Pick(voice)];
            }
        }
    }

    /// <summary>The base voices in one folder of subagents or lookup agents.</summary>
    private static IEnumerable<string> VoicesUnder(IReadOnlyList<string> own, string folder) =>
        own.Where(path => path.StartsWith(folder, StringComparison.Ordinal) && !SkillFiles.IsVariant(path));

    /// <summary>The model a model's own file is for: <c>qwen3.5</c> for <c>voice.qwen3.5.md</c>.</summary>
    private static string ModelOf(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        return name[(name.IndexOf('.') + 1)..];
    }

    /// <summary>
    /// The runs one prompt says twice: within a file, or in two of its files, each named with the first run found.
    /// </summary>
    private static IEnumerable<string> Repeats(IReadOnlyList<string> group, IReadOnlyDictionary<string, string[]> words)
    {
        var present = group.Where(words.ContainsKey).Distinct().ToList();
        var runs = present.ToDictionary(path => path, path => Runs(words[path]).ToList());

        foreach (string path in present)
        {
            string? twice = runs[path].GroupBy(run => run).FirstOrDefault(same => same.Count() > 1)?.Key;
            if (twice is not null) yield return $"{path} twice: \"{twice}\"";
        }

        for (int first = 0; first < present.Count; first++)
        {
            var seen = runs[present[first]].ToHashSet();
            for (int second = first + 1; second < present.Count; second++)
            {
                string? shared = runs[present[second]].FirstOrDefault(seen.Contains);
                if (shared is not null) yield return $"{present[first]} and {present[second]}: \"{shared}\"";
            }
        }
    }

    /// <summary>Every run of ten words in a row.</summary>
    private static IEnumerable<string> Runs(string[] words) =>
        Enumerable.Range(0, Math.Max(0, words.Length - RunLength + 1))
            .Select(at => string.Join(' ', words, at, RunLength));

    /// <summary>
    /// A prompt's words as the model reads them, lowercase and without the punctuation around them, its header,
    /// headings, links and references left out: a link repeated is no rule said twice.
    /// </summary>
    private static string[] Words(string path, string text)
    {
        var lines = PromptHeaders.Split(path, text).Body.Split('\n')
            .TakeWhile(line => line.TrimEnd() != References)
            .Where(line => !line.TrimStart().StartsWith('#'))
            .Select(WithoutLinks);

        return
        [
            .. string.Join(' ', lines).Split((char[])[' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries)
                .Select(word => word.Trim().Trim(Punctuation).ToLowerInvariant())
                .Where(word => word.Length > 0)
        ];
    }

    /// <summary>The heading of the docs a prompt rests on, its last part: links, and what each holds.</summary>
    private const string References = "## References";

    /// <summary>The marks a word may stand between, which say nothing of the rule.</summary>
    private static readonly char[] Punctuation =
        ['.', ',', ';', ':', '!', '?', '"', '\'', '(', ')', '*', '`', '_', '-'];

    /// <summary>A line with each Markdown link, <c>[text](address)</c>, taken out whole.</summary>
    private static string WithoutLinks(string line)
    {
        int open = line.IndexOf('[', StringComparison.Ordinal);
        int middle = open < 0 ? -1 : line.IndexOf("](", open, StringComparison.Ordinal);
        int close = middle < 0 ? -1 : line.IndexOf(')', middle);

        return close < 0 ? line : WithoutLinks($"{line[..open]} {line[(close + 1)..]}");
    }
}
