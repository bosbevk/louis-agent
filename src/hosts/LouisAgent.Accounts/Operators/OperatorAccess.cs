using System.Security.Claims;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Abstractions.Tenancy.Operators;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.Operators;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace LouisAgent.Accounts.Operators;

/// <summary>
/// Whether a person runs this host, asked anew for each request: only the settings name one, only at the address of a
/// product for the operator, and only a second step they still have opens anything. A membership, an owner's too,
/// counts for nothing here.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed class OperatorAccess(
    SignInManager<AccountUser> signIn,
    ProductHosts products,
    AccountsOptions options,
    TimeProvider time) : IOperatorAccess
{
    /// <inheritdoc />
    public async Task<bool> IsOperatorAsync(string product, ClaimsPrincipal person, string? secondStep) =>
        await FindStateAsync(product, person, secondStep) == OperatorState.Ready;

    /// <summary>
    /// How far an operator is with their sign-in at this product; none for everybody else, and for the operator at a
    /// customers' product.
    /// </summary>
    public async Task<OperatorState?> FindStateAsync(string product, ClaimsPrincipal person, string? secondStep)
    {
        if (products.Products.GetValueOrDefault(product)?.Audience != ProductAudience.Operator) return null;
        if (signIn.UserManager.GetUserId(person) is not { } id || !options.OperatorIds.Contains(id)) return null;

        return await IsSecondStepGoodAsync(person, SecondStepMark.Parse(secondStep))
            ? OperatorState.Ready
            : OperatorState.SecondStepNeeded;
    }

    /// <summary>
    /// The operator, when this sign-in may change their second step: it did one, or used a recovery code, no longer
    /// ago than the settings allow for each. None when it did neither, or when the account's password or code was
    /// changed elsewhere.
    /// </summary>
    internal async Task<AccountUser?> FindWhoMayChangeAsync(ClaimsPrincipal person, AuthenticationProperties? notes)
    {
        if (await signIn.ValidateSecurityStampAsync(person) is not { } user) return null;

        // The code may be off by now, turned off in this very sign-in; a passkey still has to be there.
        var step = SecondStepMark.Parse(notes?.GetString(SignInNotes.SecondStep));
        bool isStepGood = step is not null && step.IsFresh(time.GetUtcNow(), options.LongestSecondStep) &&
                          (step.Passkey is null || await HasPasskeyAsync(user, step.Passkey));
        var recovery = SecondStepMark.Parse(notes?.GetString(SignInNotes.Recovery));
        bool isOnTheWayBack = recovery?.IsFresh(time.GetUtcNow(), options.LongestRecovery) == true;
        return isStepGood || isOnTheWayBack ? user : null;
    }

    /// <summary>Whether the second step is a recent one, by a way that is still on the account as it is now.</summary>
    private async Task<bool> IsSecondStepGoodAsync(ClaimsPrincipal person, SecondStepMark? step)
    {
        if (step is null || !step.IsFresh(time.GetUtcNow(), options.LongestSecondStep)) return false;

        // The account's stamp changes with its password and its code, and Identity itself looks at it now and then.
        if (await signIn.ValidateSecurityStampAsync(person) is not { } user) return false;
        return step.Passkey is null ? user.TwoFactorEnabled : await HasPasskeyAsync(user, step.Passkey);
    }

    /// <summary>Whether this passkey is on the account now.</summary>
    private async Task<bool> HasPasskeyAsync(AccountUser user, byte[] passkey) =>
        await signIn.UserManager.GetPasskeyAsync(user, passkey) is not null;
}
