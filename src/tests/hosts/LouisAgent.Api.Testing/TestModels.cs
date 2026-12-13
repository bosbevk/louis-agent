using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Hosting.SessionLlms;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Testing;

/// <summary>
/// The models a test host runs when a test names them: Anthropic's haiku as its own, at the effort the test gives, and
/// a local qwen at off beside it, each profile with its alias.
/// </summary>
internal static class TestModels
{
    /// <summary>A host that runs haiku, at low unless the test says otherwise, and also offers qwen at off.</summary>
    public static LlmSettings HaikuAndQwen(ThinkingEffort haiku = ThinkingEffort.Low)
    {
        var own = new LlmOptions
        {
            Alias = "haiku",
            Thinking = haiku
        };
        var local = new LlmOptions
        {
            Provider = LlmOptions.Ollama,
            Alias = "qwen"
        };
        return new LlmSettings
        {
            Profile = "anthropic",
            Profiles = new Dictionary<string, LlmOptions>
            {
                ["anthropic"] = own,
                ["ollama"] = local
            }
        };
    }

    /// <summary>
    /// Every profile of these settings as a model a chat may name, each answering with the test's model.
    /// </summary>
    public static IReadOnlyList<SessionLlm> SessionLlmsOf(LlmSettings llm, IChatClient model) =>
        [.. llm.Profiles.Keys.Select(name => new SessionLlm(name, model))];
}
