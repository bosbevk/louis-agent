using System.Security.Claims;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Abstractions.Tenancy.Operators;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Api.Tests.Tenancy;

/// <summary>
/// A host's accounts as a test plays them, with a customers' product and the operator's: Ann is a customer, Olive runs
/// the host and is a customer too, and Mia is in the operator's tenant without running anything.
/// </summary>
internal sealed class PlayedTenants : ITenantAccess, IOperatorAccess
{
    public const string Ann = "ann";
    public const string Olive = "olive";
    public const string Mia = "mia";

    /// <summary>The address of the customers' product, and of the operator's.</summary>
    public const string CustomersAddress = "customers.example.test";
    public const string OperatorsAddress = "workshop.example.test";

    private const string Customers = "customers";
    private const string Workshop = "workshop";

    /// <summary>Who is in which tenant for which product.</summary>
    private static readonly TenantScope[] Memberships =
    [
        new(Customers, "acme", Ann), new(Customers, "acme", Olive),
        new(Workshop, "operator", Olive), new(Workshop, "operator", Mia)
    ];

    /// <inheritdoc />
    public Task<TenantScope?> FindScopeAsync(string product, string person, string? chosen,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Memberships.FirstOrDefault(own => own.Product == product && own.Person == person));

    /// <inheritdoc />
    public Task<bool> IsOperatorAsync(string product, ClaimsPrincipal person, string? secondStep) =>
        Task.FromResult(product == Workshop && person.FindFirstValue(ClaimTypes.NameIdentifier) == Olive);

    /// <summary>Puts the accounts and the two products in a host.</summary>
    public static void AddTo(IServiceCollection services)
    {
        var played = new PlayedTenants();
        services.Replace(ServiceDescriptor.Singleton(ProductHosts.Of(new Dictionary<string, ProductOptions>
        {
            [Customers] = new() { Hosts = [CustomersAddress] },
            [Workshop] = new() { Hosts = [OperatorsAddress], Audience = ProductAudience.Operator, Tenant = "operator" }
        })));
        services.AddSingleton<ITenantAccess>(played);
        services.AddSingleton<IOperatorAccess>(played);
    }
}
