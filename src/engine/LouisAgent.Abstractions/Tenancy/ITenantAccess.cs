namespace LouisAgent.Abstractions.Tenancy;

/// <summary>
/// Says for which customer a person may use a product now. A program that serves people asks it on every request, and a
/// tenant somebody names is only ever a question to it.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public interface ITenantAccess
{
    /// <summary>
    /// Whose work this person's request is: the tenant they chose, or, when they chose none, the only one they have
    /// for this product. None when that tenant isn't theirs to use now, or nobody can say which it is.
    /// </summary>
    /// <param name="product">The product's id, as the request's address names it.</param>
    /// <param name="person">The person's account id.</param>
    /// <param name="chosen">The tenant their sign-in remembers; none when they never chose.</param>
    /// <param name="cancellationToken">Stops asking.</param>
    Task<TenantScope?> FindScopeAsync(string product, string person, string? chosen,
        CancellationToken cancellationToken = default);
}
