using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Messages;
using LouisAgent.Core.Config.Messages.Holes.Llm;
using LouisAgent.Core.Config.Messages.Holes.Pairs;
using LouisAgent.Core.Config.Models;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Config.Settings.Llm;

/// <summary>
/// The checks of the models' settings: each profile's name a plain lower-case word, since a chat and a lookup agent
/// name it; each profile's alias a plain word and no two profiles on one pair, since a session names a model by its
/// pair; the host's profile among them; and each profile's settings ones that can work. A host with any of them wrong
/// doesn't start, and says which profile and why.
/// </summary>
internal sealed class LlmSettingsChecks : IValidateOptions<LlmSettings>
{
    /// <summary>Every failure in the settings, or success when there is none.</summary>
    public ValidateOptionsResult Validate(string? name, LlmSettings options)
    {
        var failures = NamesNotPlain(options).Concat(AliasesNotPlain(options)).Concat(PairsTaken(options))
            .Concat(options.Profiles.SelectMany(ProfileFailures)).ToList();
        if (options.Profile.Length > 0 && !options.Profiles.ContainsKey(options.Profile))
        {
            string available = options.Profiles.Count == 0 ? "none" : string.Join(", ", options.Profiles.Keys);
            var unknown = new LlmProfileUnknownHoles(options.Profile, available);
            failures.Add(MessageText.Format(ConfigErrorMessage.LlmProfileUnknown, unknown));
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>A failure for each profile whose name isn't a plain lower-case word.</summary>
    private static IEnumerable<string> NamesNotPlain(LlmSettings options) =>
        options.Profiles.Keys.Where(profile => !IsPlainName(profile))
            .Select(profile => new LlmProfileNameInvalidHoles(profile))
            .Select(notPlain => MessageText.Format(ConfigErrorMessage.LlmProfileNameInvalid, notPlain));

    /// <summary>A failure for each profile whose alias is missing or isn't a plain lower-case word.</summary>
    private static IEnumerable<string> AliasesNotPlain(LlmSettings options) =>
        options.Profiles.Where(profile => !IsPlainName(profile.Value.Alias))
            .Select(profile => new LlmProfileAliasInvalidHoles(profile.Key))
            .Select(notPlain => MessageText.Format(ConfigErrorMessage.LlmProfileAliasInvalid, notPlain));

    /// <summary>A failure for each pair that two profiles share, naming the first two.</summary>
    private static IEnumerable<string> PairsTaken(LlmSettings options) =>
        options.Profiles.Where(profile => IsPlainName(profile.Value.Alias))
            .GroupBy(profile => ModelPair.Of(profile.Value), profile => profile.Key)
            .Where(sharing => sharing.Count() > 1)
            .Select(sharing => new LlmPairTakenHoles(sharing.First(), sharing.Skip(1).First(), sharing.Key.Text))
            .Select(taken => MessageText.Format(ConfigErrorMessage.LlmPairTaken, taken));

    /// <summary>What can't work in one profile: a value out of its range, or a word its setting doesn't take.</summary>
    private static IEnumerable<string> ProfileFailures(KeyValuePair<string, LlmOptions> profile)
    {
        var ranges = new LlmOptionsValidator().Validate(profile.Key, profile.Value);
        var reasons = (ranges.Failures ?? []).Concat(WordsNotTaken(profile.Value));
        return reasons.Select(reason => new LlmProfileInvalidHoles(profile.Key, reason))
            .Select(invalid => MessageText.Format(ConfigErrorMessage.LlmProfileInvalid, invalid));
    }

    /// <summary>Why each of a profile's words can't be read, found by reading it as the host will.</summary>
    private static IEnumerable<string> WordsNotTaken(LlmOptions profile)
    {
        Action[] reads =
        [
            () => profile.ResolveCache(),
            () => profile.ResolveCacheTtl()
        ];
        foreach (var read in reads)
        {
            string? reason = ReasonIfRefused(read);
            if (reason is not null) yield return reason;
        }
    }

    /// <summary>The reason a read is refused with, or none when it reads.</summary>
    private static string? ReasonIfRefused(Action read)
    {
        try
        {
            read();
            return null;
        }
        catch (ArgumentException refused)
        {
            return refused.Message;
        }
    }

    /// <summary>
    /// A profile's name: lower-case letters, digits and dashes, such as <c>ollama-triage</c>; never <c>Ollama</c>.
    /// </summary>
    private static bool IsPlainName(string name) =>
        name.Length > 0 && name.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');
}
