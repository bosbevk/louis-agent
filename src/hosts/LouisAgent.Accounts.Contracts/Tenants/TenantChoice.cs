namespace LouisAgent.Accounts.Contracts.Tenants;

/// <summary>
/// A tenant the signed-in person may work in at this product: its id, the name they know it by, and whether it is the
/// one they are in now.
/// </summary>
public sealed record TenantChoice(string Id, string Name, bool Chosen);

/// <summary>
/// What <c>GET /account/tenants</c> answers: the person's own for this product, by name, a paused one left out.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
public sealed record TenantChoicesReply(IReadOnlyList<TenantChoice> Tenants);

/// <summary>What the browser sends to <c>PUT /account/tenant</c>: the id of the one to work in from now on.</summary>
public sealed record ChooseTenantBody(string Id);
