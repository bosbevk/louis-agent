namespace LouisAgent.Abstractions.Tenancy.Routes;

/// <summary>
/// Who may call a route on a host with accounts, as the route itself says it; a route may name several. A host without
/// accounts doesn't read it.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
[Flags]
public enum RouteCallers
{
    /// <summary>The route says nothing, so it answers only the operator.</summary>
    None = 0,

    /// <summary>Anyone, signed in or not.</summary>
    Anyone = 1,

    /// <summary>Whoever is signed in, for what is their own account's and no customer's.</summary>
    SignedIn = 2,

    /// <summary>
    /// A person in the tenant they chose, which has the product at this address; at an operator's product, the operator
    /// alone.
    /// </summary>
    Member = 4,

    /// <summary>Whoever runs the host, at the address of an operator's product.</summary>
    Operator = 8,

    /// <summary>The agent's key with nobody beside it: another program of the host's own.</summary>
    Key = 16,
}
