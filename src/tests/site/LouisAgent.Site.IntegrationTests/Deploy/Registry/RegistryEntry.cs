using System.Text.Json.Serialization;

namespace LouisAgent.Site.IntegrationTests.Deploy.Registry;

/// <summary>
/// One line of what the registry lists, a tag or a manifest, with the names Azure's command line gives them. Every
/// part can be left out, as an answer cut short would.
/// </summary>
public sealed record RegistryEntry(string? Digest, DateTime? CreatedTime, DateTime? LastUpdateTime)
{
    /// <summary>The tag's name, for a tag.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    /// <summary>The tags on it, for a manifest that has any.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Tags { get; init; }

    /// <summary>What may be done to it, everything unless it is locked.</summary>
    public Attributes? ChangeableAttributes { get; init; } = new(true, true);

    /// <summary>The two switches a lock turns off, either of which is one.</summary>
    public sealed record Attributes(bool DeleteEnabled, bool WriteEnabled);
}
