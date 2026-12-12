using LouisAgent.Choices;
using LouisAgent.Core.Config.Choices;

namespace LouisAgent.Core.Config.Models;

/// <summary>
/// A model word and an effort word, such as <c>haiku at low</c>: how a session names the model it runs on.
/// </summary>
public sealed record ModelPair(string Model, ThinkingEffort Effort)
{
    /// <summary>The pair as people say it, such as <c>haiku at low</c>.</summary>
    public string Text => $"{Model} at {Effort.Wire()}";

    /// <summary>The effort words a pair may name, as a list for a person: <c>off, low, medium, high</c>.</summary>
    public static string Efforts => string.Join(", ", SettingChoice.Names<ThinkingEffort>());

    /// <summary>Reads a pair from its two words; half a pair, a blank word or an effort that isn't one is no pair.</summary>
    public static bool TryParse(string? model, string? effort, out ModelPair? pair)
    {
        pair = null;
        if (string.IsNullOrWhiteSpace(model) || string.IsNullOrWhiteSpace(effort)) return false;
        if (!SettingChoice.TryParse(effort, out ThinkingEffort? read) || read is null) return false;

        pair = new ModelPair(model.Trim(), read.Value);
        return true;
    }

    /// <summary>The pair a profile runs on: its alias and the effort it resolves to.</summary>
    public static ModelPair Of(LlmOptions profile) => new(profile.Alias, profile.ResolveEffort());
}
