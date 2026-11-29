namespace LouisAgent.Web.Controls.Widget.Door;

/// <summary>
/// One guide for the whole site (FX135, Louis: "the agentsession must be for the whole site"): every corner widget of
/// an identity takes the same <see cref="KeptGuide"/>, so a move to a page in another layout carries the talk on. A
/// demo's own window keeps its own session. Widgets that name no identity (a site with none of its own) share one too.
/// </summary>
/// <remarks>
/// Registry (Fowler, PoEAA): one small shared object every site registers, one per visitor, beside
/// <see cref="GuideDoor"/> (F185.2, Louis's pick "B", over a showroom-only keeper); a host that leaves it out gets a
/// widget that keeps its state to itself. Louis's pick "The widget may name none",
/// chosen over "A blank name" and "Give the site an identity" (F185.2): no identity is one key of
/// its own here, so a site with no identity needs neither a made-up name nor an agent it does not have.
/// </remarks>
public sealed class GuideKeeper
{
    /// <summary>The key of the guide that names no identity; no real name is empty.</summary>
    private const string NoIdentity = "";

    private readonly Dictionary<string, KeptGuide> _guides = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The guide of this identity (none, or a blank one, is the guide of no identity), kept from the first
    /// widget that asked.</summary>
    public KeptGuide For(string? identity)
    {
        string key = string.IsNullOrWhiteSpace(identity) ? NoIdentity : identity;
        if (!_guides.TryGetValue(key, out var guide)) _guides[key] = guide = new KeptGuide();
        return guide;
    }
}
