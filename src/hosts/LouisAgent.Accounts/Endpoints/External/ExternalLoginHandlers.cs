using System.Security.Claims;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Endpoints.Addresses;
using LouisAgent.Accounts.External;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Endpoints;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Store.Faults;
using LouisAgent.Accounts.Users;
using LouisAgent.Choices;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.Endpoints.External;

/// <summary>
/// Signing in through someone else: off to the provider, back with what it said, and the second step when the account
/// has one. A signed-in person links a provider the same way, unlinks it, and sets a first password here too.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0051-flat-conditionals-and-named-endpoints.md">ADR 0051: flat conditionals and named endpoints</seealso>
public static class ExternalLoginHandlers
{
    /// <summary>The route the provider comes back to, through Identity's external cookie.</summary>
    public const string CallbackPath = "/account/external/callback";

    /// <summary>
    /// Sends the browser to the provider. With <c>link=true</c> a signed-in person is linking the provider to their
    /// account, and the callback checks it's still them. When the provider can't be reached, nobody is sent off.
    /// </summary>
    public static async Task<Results<EmptyHttpResult, RedirectHttpResult, NotFound, UnauthorizedHttpResult>> Challenge(
        string provider, ClaimsPrincipal principal, SignInManager<AccountUser> signIn, UserManager<AccountUser> users,
        IReadOnlyList<IExternalProvider> providers, string? returnUrl = null, bool link = false)
    {
        if (!providers.Any(p => p.IsConfigured && p.Name.Wire() == provider)) return TypedResults.NotFound();
        string? userId = link ? users.GetUserId(principal) : null;
        if (link && userId is null) return TypedResults.Unauthorized();

        string back = $"{CallbackPath}?returnUrl={Uri.EscapeDataString(LocalPath.Of(returnUrl))}&link={link}";
        var properties = signIn.ConfigureExternalAuthenticationProperties(provider, back, userId);
        if (link) ProviderFailure.MarkAsLink(properties);
        try
        {
            // Sent off here and not by a result, so what the provider's handler throws first is still ours to answer.
            await signIn.Context.ChallengeAsync(provider, properties);
            return TypedResults.Empty;
        }
        catch (Exception error) when (ProviderFailure.IsUnreachable(error))
        {
            var unreachable = new ProviderUnreachableHoles(provider);
            signIn.Logger.Log(LogLevel.Error, AccountLogMessage.ProviderUnreachable, unreachable, error, "ACCOUNTS");
            return TypedResults.Redirect(link ? ProviderFailure.ProfilePage : SignInPage.Failed);
        }
    }

    /// <summary>
    /// What the provider said, turned into a sign-in, a new account, or a linked login. A browser lands here from the
    /// provider, so every answer is a redirect: to the page it came from, or to <see cref="SignInPage"/>.
    /// </summary>
    public static async Task<RedirectHttpResult> Callback(ClaimsPrincipal principal,
        SignInManager<AccountUser> signIn, UserManager<AccountUser> users, IReadOnlyList<IExternalProvider> providers,
        AccountsDbContext db, TimeProvider time, string? returnUrl = null, bool link = false)
    {
        string? userId = link ? users.GetUserId(principal) : null;
        var info = await signIn.GetExternalLoginInfoAsync(userId);
        // What the provider said is for this one answer, whichever it is.
        await signIn.Context.SignOutAsync(IdentityConstants.ExternalScheme);
        if (info is null) return TypedResults.Redirect(SignInPage.Failed);

        if (link) return await LinkAsync(info, principal, signIn, users);

        // Someone who signed in this way before: their account's own answer is the last word.
        var known = await users.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
        if (known is not null) return await SignInKnownAsync(info, returnUrl, signIn);

        // First time: only an email the provider proves goes any further. The accounts aren't looked at before that,
        // so the answer can't depend on them.
        if (!info.Principal.HasClaim(claim => claim.Type == ClaimTypes.Email))
            return TypedResults.Redirect(SignInPage.Failed);
        string? email = providers.FirstOrDefault(provider => provider.Name.Wire() == info.LoginProvider)
            ?.FindProvedEmail(info.Principal);
        if (email is null) return TypedResults.Redirect(SignInPage.Unproved(info.LoginProvider));
        var refusal = AddressLimit.RefusalOf(email, users.KeyNormalizer)
            ?? AddressLimit.RefusalOfNew(email, users.Options);
        if (refusal is not null) return TypedResults.Redirect(SignInPage.Failed);

        // An account that has the email is its person's to add the provider to, once they are signed in.
        if (await users.FindByEmailAsync(email) is not null)
            return TypedResults.Redirect(SignInPage.SignInFirst(info.LoginProvider));

        var made = await MakeAsync(info, email, users, db, time);
        if (made is null) return TypedResults.Redirect(SignInPage.Failed);
        await signIn.SignInAsync(made, isPersistent: true);
        return TypedResults.Redirect(LocalPath.Of(returnUrl));
    }

    /// <summary>
    /// The second step after a provider: the app's code or a recovery code signs in. A no carries Identity's own word
    /// for it, as its sign-in route does.
    /// </summary>
    public static async Task<Results<Ok, ProblemHttpResult>> SignInWithCode(ExternalCodeBody body,
        SignInManager<AccountUser> signIn, UserManager<AccountUser> users, AccountsDbContext db)
    {
        var result = await TakeCodeAsync(body, signIn, users, db);
        if (result.Succeeded) return TypedResults.Ok();
        return TypedResults.Problem(result.ToString(), statusCode: StatusCodes.Status401Unauthorized);
    }

    /// <summary>Takes a provider off the account; refused when it's the last way in and there's no password.</summary>
    public static async Task<Results<NoContent, UnauthorizedHttpResult, NotFound, ValidationProblem>> Unlink(
        string provider, ClaimsPrincipal principal, UserManager<AccountUser> users, SignInManager<AccountUser> signIn)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null) return TypedResults.Unauthorized();
        var logins = await users.GetLoginsAsync(user);
        var login = logins.FirstOrDefault(l => l.LoginProvider == provider);
        if (login is null) return TypedResults.NotFound();
        if (logins.Count == 1 && !await users.HasPasswordAsync(user))
            return AccountProblems.Of(nameof(provider), Messages.AccountUserText.LastWayIn);

        await users.RemoveLoginAsync(user, login.LoginProvider, login.ProviderKey);
        await signIn.RefreshSignInAsync(user);
        return TypedResults.NoContent();
    }

    /// <summary>A password for an account that came in through a provider and has none.</summary>
    public static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem>> SetPassword(
        ClaimsPrincipal principal, SetPasswordBody body, UserManager<AccountUser> users,
        SignInManager<AccountUser> signIn)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null) return TypedResults.Unauthorized();
        if (await users.HasPasswordAsync(user))
            return AccountProblems.Of(nameof(body.NewPassword), Messages.AccountUserText.HasPasswordAlready);

        var set = await users.AddPasswordAsync(user, body.NewPassword);
        if (!set.Succeeded) return AccountProblems.Of(set);
        await signIn.RefreshSignInAsync(user);
        return TypedResults.NoContent();
    }

    /// <summary>Signs in through a login we know: straight in, to the second step, or a no.</summary>
    private static async Task<RedirectHttpResult> SignInKnownAsync(ExternalLoginInfo info, string? returnUrl,
        SignInManager<AccountUser> signIn)
    {
        var result = await signIn.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: true,
            bypassTwoFactor: false);
        if (result.Succeeded) return TypedResults.Redirect(LocalPath.Of(returnUrl));
        return TypedResults.Redirect(result.RequiresTwoFactor ? SignInPage.Code(returnUrl) : SignInPage.Failed);
    }

    /// <summary>Takes a code for the account a provider's sign-in left waiting in this browser.</summary>
    private static async Task<SignInResult> TakeCodeAsync(ExternalCodeBody body, SignInManager<AccountUser> signIn,
        UserManager<AccountUser> users, AccountsDbContext db)
    {
        var waiting = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (waiting is null) return SignInResult.Failed;
        if (string.IsNullOrEmpty(body.TwoFactorCode) && string.IsNullOrEmpty(body.TwoFactorRecoveryCode))
            return SignInResult.TwoFactorRequired;

        // One code at a time for an account, so each is checked after the one before it was counted.
        return await AccountQueue.RunAsync(db, waiting.Id, () => CheckCodeAsync(body, signIn, users));
    }

    /// <summary>Checks the app's code or the recovery code against the account as it is now.</summary>
    private static async Task<SignInResult> CheckCodeAsync(ExternalCodeBody body, SignInManager<AccountUser> signIn,
        UserManager<AccountUser> users)
    {
        // This step doesn't remember the browser, so the next sign-in through the provider asks again.
        if (!string.IsNullOrEmpty(body.TwoFactorCode))
            return await signIn.TwoFactorAuthenticatorSignInAsync(body.TwoFactorCode, isPersistent: true,
                rememberClient: false);

        // Identity's recovery sign-in leaves the lockout alone, so both halves of it are done here.
        var waiting = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (waiting is null) return SignInResult.Failed;
        if (await users.IsLockedOutAsync(waiting)) return SignInResult.LockedOut;
        var result = await signIn.TwoFactorRecoveryCodeSignInAsync(body.TwoFactorRecoveryCode!);
        if (result.Succeeded) return result;
        await users.AccessFailedAsync(waiting);
        return await users.IsLockedOutAsync(waiting) ? SignInResult.LockedOut : SignInResult.Failed;
    }

    /// <summary>Attaches the provider to the signed-in account, then back to the profile.</summary>
    private static async Task<RedirectHttpResult> LinkAsync(ExternalLoginInfo info, ClaimsPrincipal principal,
        SignInManager<AccountUser> signIn, UserManager<AccountUser> users)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null) return TypedResults.Redirect(SignInPage.Failed);
        if (!await TryAddLoginAsync(user, info, users)) return TypedResults.Redirect(ProviderFailure.ProfilePage);
        await signIn.RefreshSignInAsync(user);
        return TypedResults.Redirect($"/{AccountPages.Profile}");
    }

    /// <summary>Keeps the provider's login with the account; false, and nothing kept, when it can't be.</summary>
    private static async Task<bool> TryAddLoginAsync(AccountUser user, ExternalLoginInfo info,
        UserManager<AccountUser> users)
    {
        try
        {
            return (await users.AddLoginAsync(user, info)).Succeeded;
        }
        catch (DbUpdateException error) when (DatabaseFault.IsTooLong(error) || DatabaseFault.IsOwnerGone(error))
        {
            // The provider's key is longer than its column, or the account was deleted meanwhile; a key linked just
            // before is a failed result already.
            return false;
        }
    }

    /// <summary>
    /// A new account for an email the provider proved: confirmed, named as the provider names them, with its login.
    /// Nothing is kept when either can't be.
    /// </summary>
    private static async Task<AccountUser?> MakeAsync(ExternalLoginInfo info, string email,
        UserManager<AccountUser> users, AccountsDbContext db, TimeProvider time)
    {
        var user = AccountUser.New(email, time.GetUtcNow());
        user.EmailConfirmed = true;
        user.DisplayName = info.Principal.FindFirstValue(ClaimTypes.Name);

        // The login waits in the context, so the save that makes the account writes both, or neither.
        var login = new IdentityUserLogin<string>
        {
            UserId = user.Id,
            LoginProvider = info.LoginProvider,
            ProviderKey = info.ProviderKey,
            ProviderDisplayName = info.ProviderDisplayName
        };
        db.UserLogins.Add(login);
        try
        {
            var made = await users.CreateAsync(user);
            return made.Succeeded ? user : null;
        }
        catch (DbUpdateException error) when (DatabaseFault.IsTooLong(error))
        {
            // The provider's key or name is longer than its column; an account made just before is a failed result.
            return null;
        }
    }
}
