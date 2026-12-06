using LouisAgent.Core.Llm.ToolChoice;

namespace LouisAgent.Core.Anthropic.ToolChoice;

/// <summary>
/// How a Claude model is asked for the tool its answer owes: made to call it on the models Anthropic lists as taking
/// that, and left to choose on every other, with the tools sent as they are.
/// </summary>
/// <remarks>
/// A list of the models that may be forced, not of those that refuse: a model it doesn't name, a new one too, is
/// left to choose, which every model takes, so the worst a missing name costs is a request more, never a refusal.
/// </remarks>
public static class AnthropicOwedToolChoice
{
    /// <summary>The models Anthropic lists as taking a forced tool.</summary>
    private static readonly string[] Forceable = ["claude-haiku-5-5", "claude-opus-5", "claude-sonnet-5"];

    /// <summary>The length of the date a model's dated id ends with, as in <c>-20261001</c>.</summary>
    private const int DateLength = 8;

    /// <summary>The way this model is asked.</summary>
    public static IOwedToolChoice For(string? model) =>
        model is not null && Forceable.Any(id => Names(model, id))
            ? ForcedToolChoice.Instance
            : AutoToolChoice.Instance;

    /// <summary>
    /// Whether the model is this one, by its id alone or dated; <c>claude-opus-5-5</c> is not <c>claude-opus-5</c>.
    /// </summary>
    private static bool Names(string model, string id)
    {
        if (model == id) return true;
        if (!model.StartsWith($"{id}-", StringComparison.Ordinal)) return false;
        string rest = model[(id.Length + 1)..];
        return rest.Length == DateLength && rest.All(char.IsAsciiDigit);
    }
}
