using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Settings;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Messages;
using LouisAgent.Core.Config.Messages.Holes.Llm;
using Microsoft.Extensions.AI;
// The data annotations' Range, the one the options validator reads.
using SettingRange = System.ComponentModel.DataAnnotations.RangeAttribute;

namespace LouisAgent.Core.Config;

/// <summary>
/// One model profile, a section of <c>Llm:Profiles</c>: which provider and model to talk to, and how. Switching
/// backends is changing its provider and model.
/// </summary>
public sealed class LlmOptions
{
    /// <summary>Anthropic's API, the default provider.</summary>
    public const string Anthropic = "anthropic";

    /// <summary>A model Ollama runs, on this machine or another.</summary>
    public const string Ollama = "ollama";

    /// <summary>Any server that speaks OpenAI's chat API at an endpoint given.</summary>
    public const string OpenAiCompatible = "openai-compatible";

    // Models known to reject tool definitions or to answer with tool-call JSON as text (qwen2); everything else is
    // assumed to support them unless overridden.
    private static readonly string[] KnownNoToolsPrefixes =
        ["llama2", "codellama", "deepseek-r1", "deepseek-coder", "qwen2"];

    /// <summary>The provider: anthropic, ollama or openai-compatible.</summary>
    public string Provider { get; set; } = Anthropic;

    /// <summary>The model, by the provider's own name for it.</summary>
    public string Model { get; set; } = "claude-haiku-5-5";

    /// <summary>
    /// The host's own word for this model, such as <c>haiku</c>: what a session names it by, with an effort. Lower-case
    /// letters, digits and dashes, and never shared by two profiles at one effort.
    /// </summary>
    public string Alias { get; set; } = "";

    /// <summary>The provider's address; none takes the provider's own.</summary>
    public string? Endpoint { get; set; }

    /// <summary>The provider's key, a secret, never logged (see <see cref="ToString"/>).</summary>
    public string? ApiKey { get; set; }

    /// <summary>The Anthropic workspace to bill to, needed when the key isn't scoped to one.</summary>
    public string? WorkspaceId { get; set; }

    /// <summary>Whether the model takes tools; none works it out from the provider and the model.</summary>
    public bool? SupportsTools { get; set; }

    /// <summary>
    /// How hard the model reasons before it answers: off, low, medium or high; none is medium on Anthropic and off on
    /// the others.
    /// </summary>
    public ThinkingEffort? Thinking { get; set; }

    /// <summary>The effort the model runs at: the one set, else medium on Anthropic and off elsewhere.</summary>
    public ThinkingEffort ResolveEffort() => Thinking ??
                                             (Provider.Equals(Anthropic, StringComparison.OrdinalIgnoreCase)
                                                 ? ThinkingEffort.Medium
                                                 : ThinkingEffort.Off);

    /// <summary>How hard the model should reason before answering, as Microsoft.Extensions.AI says it; none is off.</summary>
    public ReasoningEffort? ResolveThinking() => ResolveEffort() switch
    {
        ThinkingEffort.Low => ReasoningEffort.Low,
        ThinkingEffort.Medium => ReasoningEffort.Medium,
        ThinkingEffort.High => ReasoningEffort.High,
        _ => null
    };

    /// <summary>
    /// Whether requests are marked for the provider's prompt cache: on or off, on when none is given. Only a provider
    /// with a caching strategy acts on it.
    /// </summary>
    public string? Cache { get; set; }

    /// <summary>Whether to mark requests for the provider's prompt cache.</summary>
    public bool ResolveCache() => (Cache ?? "on").ToLowerInvariant() switch
    {
        "on" or "true" => true,
        "off" or "false" => false,
        var other => throw UnknownCache(other)
    };

    /// <summary>
    /// How long the cached prefix (the tools and the system prompt) lives: 5m or 1h, 5m when none is given, chosen
    /// from the measured gaps between requests that share it; the conversation's own entry always lives 5 minutes.
    /// </summary>
    public string? CacheTtl { get; set; }

    /// <summary>The prefix's cache lifetime.</summary>
    public CacheLifetime ResolveCacheTtl() => (CacheTtl ?? "5m").ToLowerInvariant() switch
    {
        "5m" => CacheLifetime.FiveMinutes,
        "1h" => CacheLifetime.OneHour,
        var other => throw UnknownCacheTtl(other)
    };

    /// <summary>How many more times a busy moment is asked again when none is given: the SDK's own two.</summary>
    public const int DefaultMaxRetries = 2;

    /// <summary>
    /// How many more times a busy moment is asked again, by the SDK before a stream and by the engine inside one; 0
    /// asks once.
    /// </summary>
    [SettingRange(0, int.MaxValue)]
    public int MaxRetries { get; set; } = DefaultMaxRetries;

    /// <summary>
    /// How long one request to the model may take, for a provider that honours it (Ollama). A local model on a small
    /// GPU writes about five tokens a second, so one reply can take minutes; HttpClient's default 100 seconds cancelled
    /// replies Ollama was still writing.
    /// </summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Whether the model gets tools: as given, else not for an Ollama model known to refuse them, else yes.
    /// </summary>
    public bool ResolveSupportsTools()
    {
        if (SupportsTools is { } given) return given;
        if (!Provider.Equals(Ollama, StringComparison.OrdinalIgnoreCase)) return true;
        return !KnownNoToolsPrefixes.Any(prefix => Model.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The profile as the log shows it: provider, model, address, and whether a key is set.</summary>
    public override string ToString()
    {
        string endpoint = Endpoint ?? "default";
        string key = string.IsNullOrEmpty(ApiKey) ? "unset" : "set";
        return $"{Provider}:{Model} (endpoint={endpoint}, apiKey={key})";
    }

    /// <summary>A cache setting we don't know stops the host, saying which.</summary>
    private static ArgumentException UnknownCache(string word)
    {
        var unknown = new UnknownCacheSettingHoles(word);
        return new ArgumentException(MessageText.Format(ConfigErrorMessage.UnknownCacheSetting, unknown));
    }

    /// <summary>A cache lifetime we don't know stops the host, saying which.</summary>
    private static ArgumentException UnknownCacheTtl(string word)
    {
        var unknown = new UnknownCacheTtlHoles(word);
        return new ArgumentException(MessageText.Format(ConfigErrorMessage.UnknownCacheTtl, unknown));
    }
}
