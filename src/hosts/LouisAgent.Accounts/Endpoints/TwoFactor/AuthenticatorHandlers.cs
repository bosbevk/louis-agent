using System.Security.Claims;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.TwoFactor;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace LouisAgent.Accounts.Endpoints.TwoFactor;

/// <summary>
/// A new authenticator app in the place of the old one: a proposal first, and the change only with the new app's first
/// code. Somebody who stops in between keeps the app and the recovery codes they had.
/// </summary>
/// <remarks>
/// Beside Identity's own route, whose new key turns the code off at once. NIST too has the old one end once the new
/// one was used.
/// </remarks>
/// <seealso href="https://pages.nist.gov/800-63-4/sp800-63b.html">NIST SP 800-63B-4, section 4: replacing an authenticator</seealso>
internal static class AuthenticatorHandlers
{
    /// <summary>How many recovery codes a new app comes with, as many as Identity's own route gives.</summary>
    private const int RecoveryCodes = 10;

    /// <summary>Makes a key for a new app, and hands it out with its proposal. Nothing is kept of either.</summary>
    public static async Task<Results<JsonHttpResult<AuthenticatorProposalReply>, UnauthorizedHttpResult>> Propose(
        ClaimsPrincipal principal, UserManager<AccountUser> users, IDataProtectionProvider seals, TimeProvider time)
    {
        if (await users.GetUserAsync(principal) is not { } user) return TypedResults.Unauthorized();

        string key = users.GenerateNewAuthenticatorKey();
        string proposal = ProposedAuthenticator.For(user, key, time.GetUtcNow()).Seal(seals);
        return TypedResults.Json(new AuthenticatorProposalReply(key, proposal), AccountJson.Web);
    }

    /// <summary>
    /// Puts the new app on the account once its first code is right, and ends the old app, its recovery codes and the
    /// account's other sign-ins with it. A wrong code counts towards the lockout, as at the sign-in.
    /// </summary>
    public static async Task<Results<JsonHttpResult<TwoFactorReply>, UnauthorizedHttpResult, ProblemHttpResult,
        ValidationProblem>> Confirm(ConfirmAuthenticatorBody body, ClaimsPrincipal principal,
        UserManager<AccountUser> users, IUserStore<AccountUser> store, AccountsDbContext db,
        IDataProtectionProvider seals, AccountsOptions settings, TimeProvider time)
    {
        if (users.GetUserId(principal) is not { } id) return TypedResults.Unauthorized();

        var proposed = ProposedAuthenticator.Open(body.Proposal, seals);
        // One at a time for an account, so each is checked after the one before it was counted or taken.
        return await AccountQueue.RunAsync(db, id, () => TakeAsync(id, body.Code, proposed, users,
            (IUserAuthenticatorKeyStore<AccountUser>)store, time.GetUtcNow() - settings.LongestRecovery));
    }

    /// <summary>Checks the code against the account as it is now, and takes the new app when it is right.</summary>
    private static async Task<Results<JsonHttpResult<TwoFactorReply>, UnauthorizedHttpResult, ProblemHttpResult,
        ValidationProblem>> TakeAsync(string id, string code, ProposedAuthenticator? proposed,
        UserManager<AccountUser> users, IUserAuthenticatorKeyStore<AccountUser> keys, DateTimeOffset oldest)
    {
        if (await users.FindByIdAsync(id) is not { } user) return TypedResults.Unauthorized();
        if (await users.IsLockedOutAsync(user)) return LockedOut();
        if (proposed?.IsFor(user, oldest) != true) return ProposalGone();

        if (!await IsCodeOfAsync(proposed.Key, code, user, users, keys))
        {
            await users.AccessFailedAsync(user);
            return await users.IsLockedOutAsync(user) ? LockedOut() : CodeWrong();
        }

        await keys.SetAuthenticatorKeyAsync(user, proposed.Key, CancellationToken.None);
        user.TwoFactorEnabled = true;
        // Ends the other sign-ins and this proposal. Identity's own call for it would be a save of its own.
        user.SecurityStamp = Guid.NewGuid().ToString();
        // The one save: the new key, the new codes and the stamp are kept together or not at all.
        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodes);
        if (codes is null) return ProposalGone();

        var now = new TwoFactorReply(proposed.Key, RecoveryCodes, [.. codes], IsTwoFactorEnabled: true,
            IsMachineRemembered: false);
        return TypedResults.Json(now, AccountJson.Web);
    }

    /// <summary>
    /// Whether an app with this key shows this code now, by Identity's own check. That looks for the key on the
    /// account, so it is there in memory for as long as the check takes, and the old one is back before any save.
    /// </summary>
    private static async Task<bool> IsCodeOfAsync(string key, string code, AccountUser user,
        UserManager<AccountUser> users, IUserAuthenticatorKeyStore<AccountUser> keys)
    {
        string? old = await users.GetAuthenticatorKeyAsync(user);
        await keys.SetAuthenticatorKeyAsync(user, key, CancellationToken.None);
        bool isRight = await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider,
            code);
        await keys.SetAuthenticatorKeyAsync(user, old!, CancellationToken.None);
        return isRight;
    }

    /// <summary>The word the sign-in has for an account that takes no code for now.</summary>
    private static ProblemHttpResult LockedOut() => TypedResults.Problem(SignInResult.LockedOut.ToString(),
        statusCode: StatusCodes.Status401Unauthorized);

    /// <summary>The proposal doesn't count any more, or never did, under a name of its own so a page can tell.</summary>
    private static ValidationProblem ProposalGone() => AccountProblems.Of(
        nameof(AccountUserText.AuthenticatorProposalGone), AccountUserText.AuthenticatorProposalGone);

    /// <summary>The code isn't the new app's, under a name of its own so a page can tell.</summary>
    private static ValidationProblem CodeWrong() => AccountProblems.Of(
        nameof(AccountUserText.AuthenticatorCodeWrong), AccountUserText.AuthenticatorCodeWrong);
}
