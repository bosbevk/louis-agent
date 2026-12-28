namespace LouisAgent.Abstractions.Tenancy;

/// <summary>
/// Which product an address names. An address says only which product is asked for, never whose data may be read, and
/// once a product is named an address on no product's list opens nothing.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0010-folders-by-concern.md">ADR 0010: folders by concern</seealso>
public sealed class ProductHosts
{
    /// <summary>The prefix a site's www address carries, which never picks a different product.</summary>
    private const string Www = "www.";

    /// <summary>Each listed address, tidied, with its product's id.</summary>
    private readonly IReadOnlyDictionary<string, string> _addresses;

    private ProductHosts(IReadOnlyDictionary<string, ProductOptions> products,
        IReadOnlyDictionary<string, string> addresses)
    {
        Products = products;
        _addresses = addresses;
    }

    /// <summary>
    /// The products the settings name, each by its id, so whoever looked an address up can read what its product says.
    /// </summary>
    public IReadOnlyDictionary<string, ProductOptions> Products { get; }

    /// <summary>
    /// The lookup over the products the settings name; settings that can't be right throw, each problem by its key.
    /// </summary>
    public static ProductHosts Of(IReadOnlyDictionary<string, ProductOptions>? products)
    {
        var named = products ?? new Dictionary<string, ProductOptions>();
        var problems = ProductChecks.Problems(named);
        if (problems.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, problems));

        var listed = named.SelectMany(product => product.Value.Hosts.Select(host => (Host: Tidy(host), product.Key)));
        var addresses = listed.Distinct().ToDictionary(entry => entry.Host, entry => entry.Key);
        return new ProductHosts(named, addresses);
    }

    /// <summary>Whether no product is named at all.</summary>
    public bool IsEmpty => _addresses.Count == 0;

    /// <summary>The id of the product at this address; none for an address on no product's list.</summary>
    public string? ProductOf(string? host) => _addresses.GetValueOrDefault(Tidy(host));

    /// <summary>Whether the address opens nothing: a product is named, and none lists this one.</summary>
    public bool Refuses(string? host) => !IsEmpty && ProductOf(host) is null;

    /// <summary>
    /// A host in the one form it is compared in: lower case, no port, no leading <c>www.</c>; empty stays empty.
    /// </summary>
    public static string Tidy(string? host)
    {
        string name = (host ?? "").Trim().ToLowerInvariant();

        // The port is the same site. A colon inside an IPv6 address's brackets isn't a port; one after them is.
        int colon = name.LastIndexOf(':');
        if (colon > name.LastIndexOf(']')) name = name[..colon];

        return name.StartsWith(Www, StringComparison.Ordinal) ? name[Www.Length..] : name;
    }
}
