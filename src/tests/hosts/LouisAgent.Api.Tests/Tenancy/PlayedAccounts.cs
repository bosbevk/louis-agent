using LouisAgent.Abstractions.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Api.Tests.Tenancy;

/// <summary>
/// The host's accounts as a test plays them: one person, in one tenant, and every question the gate asked of them. No
/// database stands behind it.
/// </summary>
/// <param name="person">The one account it knows.</param>
/// <param name="tenant">The tenant that account is in; none, and it is in none.</param>
internal sealed class PlayedAccounts(string person, string? tenant) : ITenantAccess
{
    /// <summary>The one product a host with these accounts serves.</summary>
    public const string Product = "one";

    /// <summary>One question: for which product, about whom, and what they chose.</summary>
    public sealed record Question(string Product, string Person, string? Chosen);

    /// <summary>What it was asked, in order.</summary>
    public List<Question> Asked { get; } = [];

    /// <inheritdoc />
    public Task<TenantScope?> FindScopeAsync(string product, string who, string? chosen,
        CancellationToken cancellationToken = default)
    {
        Asked.Add(new Question(product, who, chosen));
        return Task.FromResult(who == person && tenant is not null ? new TenantScope(product, tenant, who) : null);
    }

    /// <summary>Puts the accounts in a host, with the product at this machine's own names.</summary>
    public void AddTo(IServiceCollection services)
    {
        var product = new ProductOptions { Hosts = ["localhost", "127.0.0.1"], OpenTenant = "open" };
        services.Replace(ServiceDescriptor.Singleton(ProductHosts.Of(new Dictionary<string, ProductOptions>
        {
            [Product] = product
        })));
        services.AddSingleton<ITenantAccess>(this);
    }
}
