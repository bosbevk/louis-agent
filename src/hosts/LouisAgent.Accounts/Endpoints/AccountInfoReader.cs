using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Operators;
using LouisAgent.Accounts.Products;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace LouisAgent.Accounts.Endpoints;

/// <summary>
/// The account as the browser sees it, put together in one place, so every route that answers with it says the same of
/// the person's tenant and of the operator.
/// </summary>
public sealed class AccountInfoReader(
    UserManager<AccountUser> users,
    CurrentProduct product,
    ITenantAccess tenants,
    OperatorAccess operators)
{
    /// <summary>What there is to say of this person, in the sign-in the request came with.</summary>
    public async Task<AccountInfo> ReadAsync(HttpContext context, AccountUser user)
    {
        var notes = (await context.AuthenticateAsync(IdentityConstants.ApplicationScheme)).Properties;
        string? chosen = notes?.GetString(SignInNotes.Tenant);
        var scope = await tenants.FindScopeAsync(product.Id, user.Id, chosen, context.RequestAborted);
        var state = await operators.FindStateAsync(product.Id, context.User, notes?.GetString(SignInNotes.SecondStep));

        var logins = await users.GetLoginsAsync(user);
        return new AccountInfo(user.Id, scope?.Tenant, user.Email ?? "", user.DisplayName, user.EmailConfirmed,
            [.. logins.Select(login => login.LoginProvider)], await users.HasPasswordAsync(user), state);
    }
}
