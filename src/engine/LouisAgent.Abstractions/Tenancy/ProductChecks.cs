using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tenancy.Messages;
using LouisAgent.Abstractions.Tenancy.Messages.Holes;

namespace LouisAgent.Abstractions.Tenancy;

/// <summary>The rules the products' settings keep, each broken one said by the key that breaks it.</summary>
internal static class ProductChecks
{
    /// <summary>Every way these products can't be right; empty when they can.</summary>
    public static IReadOnlyList<string> Problems(IReadOnlyDictionary<string, ProductOptions> products) =>
    [
        .. products.SelectMany(product => OfAddresses(product.Key, product.Value)),
        .. products.SelectMany(product => OfTenants(product.Key, product.Value)),
        .. products.SelectMany(product => OfLongIds(product.Key, product.Value)),
        .. OfOperatorsTenants(products),
        .. OfSharedAddresses(products),
    ];

    /// <summary>A product is named plainly and reached at one address or more, each a host name alone.</summary>
    private static IEnumerable<string> OfAddresses(string id, ProductOptions product)
    {
        var named = new ProductHoles(id);
        if (!IsPlain(id)) yield return MessageText.Format(ProductErrorMessage.IdNotPlain, named);
        if (product.Hosts.Count == 0) yield return MessageText.Format(ProductErrorMessage.NoAddress, named);
        foreach (string host in product.Hosts.Where(host => !IsHostName(host)))
        {
            var written = new ProductHostHoles(id, host);
            yield return MessageText.Format(ProductErrorMessage.NotAHostName, written);
        }
    }

    /// <summary>An operator's product names its tenant; a customers' one may name only an open tenant.</summary>
    private static IEnumerable<string> OfTenants(string id, ProductOptions product)
    {
        var named = new ProductHoles(id);
        bool isOperators = product.Audience == ProductAudience.Operator;
        if (isOperators && product.Tenant is null)
            yield return MessageText.Format(ProductErrorMessage.OperatorNeedsTenant, named);
        if (isOperators && product.OpenTenant is not null)
            yield return MessageText.Format(ProductErrorMessage.OperatorWithOpenTenant, named);
        if (!isOperators && product.Tenant is not null)
            yield return MessageText.Format(ProductErrorMessage.CustomersWithTenant, named);

        (string Setting, string? Name)[] tenants =
            [(nameof(ProductOptions.Tenant), product.Tenant), (nameof(ProductOptions.OpenTenant), product.OpenTenant)];
        foreach (var (setting, name) in tenants)
        {
            if (name is null || IsPlain(name)) continue;
            var written = new ProductTenantHoles(id, setting, name);
            yield return MessageText.Format(ProductErrorMessage.TenantNotPlain, written);
        }
    }

    /// <summary>A product's id and its tenants' each fit where the accounts' database keeps them.</summary>
    private static IEnumerable<string> OfLongIds(string id, ProductOptions product)
    {
        string setting = $"{ProductOptions.Section}:{id}";
        (string Setting, string? Id)[] ids =
        [
            (setting, id),
            ($"{setting}:{nameof(ProductOptions.Tenant)}", product.Tenant),
            ($"{setting}:{nameof(ProductOptions.OpenTenant)}", product.OpenTenant)
        ];
        return ids.Where(named => named.Id?.Length > ProductOptions.LongestId)
            .Select(named => new ProductLongIdHoles(named.Setting, named.Id!.Length, ProductOptions.LongestId))
            .Select(tooLong => MessageText.Format(ProductErrorMessage.IdTooLong, tooLong));
    }

    /// <summary>An operator's product's tenant is nobody's open tenant: a new account would join it.</summary>
    private static IEnumerable<string> OfOperatorsTenants(IReadOnlyDictionary<string, ProductOptions> products)
    {
        var operators = products.Where(product => product.Value.Audience == ProductAudience.Operator).ToList();
        foreach (var (id, product) in products.Where(product => product.Value.Audience == ProductAudience.Customers))
        {
            if (product.OpenTenant is not { } open) continue;
            foreach (var owner in operators.Where(own => own.Value.Tenant == open))
            {
                var both = new ProductSharedTenantHoles(id, owner.Key, open);
                yield return MessageText.Format(ProductErrorMessage.OpenTenantIsOperators, both);
            }
        }
    }

    /// <summary>One address names one product, however each writes it.</summary>
    private static IEnumerable<string> OfSharedAddresses(IReadOnlyDictionary<string, ProductOptions> products)
    {
        var listed = products.SelectMany(product => product.Value.Hosts.Where(IsHostName)
            .Select(host => (Host: ProductHosts.Tidy(host), Id: product.Key))).Distinct();
        foreach (var shared in listed.GroupBy(entry => entry.Host).Where(entries => entries.Count() > 1))
        {
            var both = new ProductSharedHostHoles(shared.First().Id, shared.Last().Id, shared.Key);
            yield return MessageText.Format(ProductErrorMessage.SharedAddress, both);
        }
    }

    /// <summary>A host name alone: no scheme, path, wildcard or trailing dot, an IPv6 address in brackets.</summary>
    private static bool IsHostName(string written)
    {
        string name = ProductHosts.Tidy(written);
        bool isBare = !written.Contains('/') && !name.EndsWith('.') && (name.StartsWith('[') || !name.Contains(':'));
        return isBare && Uri.CheckHostName(name) != UriHostNameType.Unknown;
    }

    /// <summary>Lower-case letters, digits and dashes, so an id reads the same in settings and in a row.</summary>
    private static bool IsPlain(string name) =>
        name.Length > 0 && name.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');
}
