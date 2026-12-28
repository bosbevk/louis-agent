using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Products;
using LouisAgent.Accounts.Store.Faults;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.Store;

/// <summary>
/// Identity's user store, where a new account also joins the open tenant of the product it was made at, so Identity's
/// own register route puts people in the right tenant without knowing tenants exist. Without a product it refuses.
/// </summary>
/// <remarks>
/// A subclass of <see cref="UserStore{TUser}"/> that overrides the call where the tenant matters, the one that turns
/// the second step's code off and the saves two requests can meet in (Template Method, Identity's own extension
/// point): finding a person, the managers, the endpoints and the rest of the store stay Identity's, across the whole
/// table.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed class AccountUserStore(AccountsDbContext db, CurrentProduct product, TimeProvider? time = null)
    : UserStore<AccountUser>(db)
{
    /// <summary>
    /// Saves a new account, stamped with the time unless the caller set it, and its membership in the same save, so
    /// there is never one without the other. At a product with no open tenant it joins none.
    /// </summary>
    public override Task<IdentityResult> CreateAsync(AccountUser user, CancellationToken cancellationToken = default)
    {
        if (!product.IsSet)
            throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.ProductNotResolved));

        if (user.CreatedAt == default) user.CreatedAt = (time ?? TimeProvider.System).GetUtcNow();
        if (product.OpenTenant is { } tenant) db.Memberships.Add(new Membership(user.Id, tenant));
        return SaveAsync(() => base.CreateAsync(user, cancellationToken),
            ErrorDescriber.DuplicateUserName(user.UserName!), ErrorDescriber.DuplicateEmail(user.Email!));
    }

    /// <summary>Saves an account and what goes with it, such as a passkey just added to it.</summary>
    public override Task<IdentityResult> UpdateAsync(AccountUser user, CancellationToken cancellationToken = default) =>
        SaveAsync(() => base.UpdateAsync(user, cancellationToken), ErrorDescriber.ConcurrencyFailure());

    /// <summary>
    /// Turns the second step's code on or off. Off takes the app's key and the recovery codes off the account in the
    /// same save, whatever the caller asked, and Identity makes new ones when the code is set up again.
    /// </summary>
    public override async Task SetTwoFactorEnabledAsync(AccountUser user, bool enabled,
        CancellationToken cancellationToken = default)
    {
        await base.SetTwoFactorEnabledAsync(user, enabled, cancellationToken);
        if (enabled) return;

        // To Identity this is an account that never set the code up: no code is right for it, of either kind.
        await SetAuthenticatorKeyAsync(user, null!, cancellationToken);
        await ReplaceCodesAsync(user, [], cancellationToken);
    }

    /// <summary>
    /// Puts a passkey on the account. One this request already read is only ever updated, so the save fails when it
    /// was taken off meanwhile, and a sign-in never brings it back.
    /// </summary>
    public override Task AddOrUpdatePasskeyAsync(AccountUser user, UserPasskeyInfo passkey,
        CancellationToken cancellationToken)
    {
        var read = db.UserPasskeys.Local.FirstOrDefault(one => one.CredentialId.SequenceEqual(passkey.CredentialId));
        if (read is null) return base.AddOrUpdatePasskeyAsync(user, passkey, cancellationToken);

        // The four that change after a passkey was made, as Identity updates them.
        read.Data.Name = passkey.Name;
        read.Data.SignCount = passkey.SignCount;
        read.Data.IsBackedUp = passkey.IsBackedUp;
        read.Data.IsUserVerified = passkey.IsUserVerified;
        db.UserPasskeys.Update(read);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Identity asks whether an address is free and saves after; when somebody else's save came between the two, the
    /// result is these errors, as if they had been first all along.
    /// </summary>
    private static async Task<IdentityResult> SaveAsync(Func<Task<IdentityResult>> save, params IdentityError[] taken)
    {
        try
        {
            return await save();
        }
        catch (DbUpdateException error) when (DatabaseFault.IsDuplicate(error))
        {
            return IdentityResult.Failed(taken);
        }
    }
}
