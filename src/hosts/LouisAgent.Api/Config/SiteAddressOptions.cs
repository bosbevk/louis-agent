namespace LouisAgent.Api.Config;

/// <summary>
/// Where a site lives, <c>Api:SiteAddress:Address</c>: every page names it as the original's host, and a page asked
/// for on any other host is sent there. Without it, a site answers on whatever address it was asked at, as a
/// developer's localhost needs. Only a whole https address with no path is a site's; anything else stops the host as it
/// starts, naming the key, so a typo can't send every visitor somewhere odd.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0109-a-page-is-served-as-html.md">ADR 0109: a page is served as HTML</seealso>
public sealed class SiteAddressOptions
{
    /// <summary>The key that names the site's address, as a host's configuration names it.</summary>
    public const string AddressKey = "Api:SiteAddress:Address";

    /// <summary>The site's address, ending in a slash; none answers on whatever address it was asked at.</summary>
    public Uri? Address { get; set; }

    /// <summary>No address: the site answers on whatever address it was asked at.</summary>
    public static SiteAddressOptions None => new();

    /// <summary>Whether the address is a site's: whole, https, with nothing after the host but a slash.</summary>
    public bool IsASitesAddress => Address is null
                                   || (Address.IsAbsoluteUri && Address.Scheme == Uri.UriSchemeHttps
                                                             && Address.AbsolutePath == "/");
}
