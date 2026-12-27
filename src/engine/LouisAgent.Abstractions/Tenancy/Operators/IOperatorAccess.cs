using System.Security.Claims;

namespace LouisAgent.Abstractions.Tenancy.Operators;

/// <summary>
/// Says whether a signed-in person runs this host. A program with accounts asks it before every route that is the
/// operator's, and no key stands in for the answer.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public interface IOperatorAccess
{
    /// <summary>
    /// Whether this person is the operator here and now: the settings name them, the product is one for the operator,
    /// and the second step of this sign-in still counts.
    /// </summary>
    /// <param name="product">The product's id, as the request's address names it.</param>
    /// <param name="person">The person, as their sign-in says who they are.</param>
    /// <param name="secondStep">What the sign-in's notes say of its second step; none when it had none.</param>
    Task<bool> IsOperatorAsync(string product, ClaimsPrincipal person, string? secondStep);
}
