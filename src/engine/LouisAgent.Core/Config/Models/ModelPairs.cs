using System.Diagnostics.CodeAnalysis;

namespace LouisAgent.Core.Config.Models;

/// <summary>
/// The pairs a host offers, one for each profile it lists once it names one of its own, and which of them the host
/// runs itself.
/// </summary>
public sealed class ModelPairs
{
    private readonly Dictionary<string, ModelPair> _byProfile;
    private readonly Dictionary<ModelPair, string> _byPair;

    private ModelPairs(Dictionary<string, ModelPair> byProfile, ModelPair? defaultPair)
    {
        _byProfile = byProfile;
        _byPair = byProfile.ToDictionary(entry => entry.Value, entry => entry.Key);
        Default = defaultPair;
    }

    /// <summary>What a person reads where a pair would stand and there is none.</summary>
    public const string NoPair = "none";

    /// <summary>The pairs of a host that offers none.</summary>
    public static ModelPairs None { get; } = From(new LlmSettings());

    /// <summary>The pair of the profile the host runs; none when it names no profile.</summary>
    public ModelPair? Default { get; }

    /// <summary>
    /// The pairs of these settings' profiles. A host that names no profile of its own offers none, even with profiles
    /// listed.
    /// </summary>
    public static ModelPairs From(LlmSettings settings)
    {
        if (settings.Profile.Length == 0) return new ModelPairs([], null);
        var byProfile = settings.Profiles.ToDictionary(entry => entry.Key, entry => ModelPair.Of(entry.Value));
        return new ModelPairs(byProfile, byProfile[settings.Profile]);
    }

    /// <summary>Whether a session asking for this pair runs on the host's own: it names the default, or none.</summary>
    public bool IsDefault([NotNullWhen(false)] ModelPair? pair) => pair is null || pair == Default;

    /// <summary>Every pair the host offers, one for each profile.</summary>
    public IReadOnlyCollection<ModelPair> All => _byProfile.Values;

    /// <summary>Whether a session on this pair can run here: on the host's own, or on a pair it lists.</summary>
    public bool Offers(ModelPair? pair) => IsDefault(pair) || TryResolve(pair, out _);

    /// <summary>The profile a pair names, when the host has it.</summary>
    public bool TryResolve(ModelPair pair, out string? profile) => _byPair.TryGetValue(pair, out profile);

    /// <summary>The pair a profile has; the start check guarantees a lookup agent's profile is there.</summary>
    public ModelPair PairOf(string profile) => _byProfile[profile];

    /// <summary>
    /// The pairs as a list for a person, the default marked; <see cref="NoPair"/> when the host has none.
    /// </summary>
    public string Text => _byProfile.Count == 0
        ? NoPair
        : string.Join(", ", _byProfile.Values.Select(pair => pair == Default ? $"{pair.Text} (default)" : pair.Text));
}
