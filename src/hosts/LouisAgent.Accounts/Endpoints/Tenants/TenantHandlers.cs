using System.Security.Claims;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.Tenants;
using LouisAgent.Accounts.Products;
using LouisAgent.Accounts.Tenants;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LouisAgent.Accounts.Endpoints.Tenants;

/// <summary>
/// Which of a person's own tenants they work in at the product they reached: the list to choose from, and the choice.
/// A tenant that isn't theirs here now isn't found, whatever the reason.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0051-flat-conditionals-and-named-endpoints.md">ADR 0051: flat conditionals and named endpoints</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public static class TenantHandlers
{
    /// <summary>The person's own for this product, by name, each saying whether they are in it now.</summary>
    public static async Task<Results<JsonHttpResult<TenantChoicesReply>, UnauthorizedHttpResult>> List(
        HttpContext context, CurrentProduct product, TenantAccess access)
    {
        string? person = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (person is null) return TypedResults.Unauthorized();

        string? remembered = await ChosenTenant.ReadAsync(context);
        var current = await access.FindScopeAsync(product.Id, person, remembered, context.RequestAborted);
        var own = await access.ListAsync(product.Id, person, context.RequestAborted);
        var choices = own.Select(tenant => new TenantChoice(tenant.Id, tenant.Name, tenant.Id == current?.Tenant));
        return TypedResults.Json(new TenantChoicesReply([.. choices]), AccountJson.Web);
    }

    /// <summary>Works in this tenant from the next call on, when it is one of the person's own here.</summary>
    public static async Task<Results<NoContent, UnauthorizedHttpResult, NotFound>> Choose(HttpContext context,
        ChooseTenantBody body, CurrentProduct product, TenantAccess access)
    {
        string? person = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (person is null) return TypedResults.Unauthorized();

        // No name is no choice; without this it would be taken for the only one they have.
        if (string.IsNullOrWhiteSpace(body.Id)) return TypedResults.NotFound();
        var scope = await access.FindScopeAsync(product.Id, person, body.Id, context.RequestAborted);
        if (scope is null) return TypedResults.NotFound();

        await ChosenTenant.KeepAsync(context, scope.Tenant);
        return TypedResults.NoContent();
    }
}
