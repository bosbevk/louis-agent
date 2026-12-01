using LouisAgent.Composition.Packs.Settings;

namespace LouisAgent.Packs.Leads;

/// <summary>
/// The leads pack's settings, read from the host's <c>Packs:Leads</c> section: where a lead goes, who it comes from,
/// and the key that sends it for real. Without <c>To</c> the pack stays off; without the key the lead goes to the log.
/// </summary>
/// <remarks>
/// A pack's settings type: the builder binds it from its section when the pack is asked for by its type. A blank
/// value counts as none, and a blank sender keeps the default.
/// </remarks>
public sealed class LeadsOptions : IPackOptions<LeadsOptions>
{
    /// <summary>The sender when none is set: the site's guide.</summary>
    private const string DefaultFrom = "guide@louis-agent.dev";

    private string? _to;
    private string _from = DefaultFrom;
    private string? _apiKey;

    /// <summary>The section the settings are read from.</summary>
    public static string Section => "Packs:Leads";

    /// <summary>The setting that turns the toolset on: the owner's address.</summary>
    public const string ToSetting = "Packs:Leads:To";

    /// <summary>Where a lead goes.</summary>
    public string? To
    {
        get => _to;
        set => _to = Clean(value);
    }

    /// <summary>Who the mail comes from; a verified sender on the owner's domain.</summary>
    public string From
    {
        get => _from;
        set => _from = Clean(value) ?? DefaultFrom;
    }

    /// <summary>Resend's key that sends for real, a secret; unset, nothing is sent.</summary>
    public string? ApiKey
    {
        get => _apiKey;
        set => _apiKey = Clean(value);
    }

    /// <summary>A setting's value, or none when it is blank.</summary>
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
