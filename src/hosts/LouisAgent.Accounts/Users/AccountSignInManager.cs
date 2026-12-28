using System.Security.Claims;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Operators;
using LouisAgent.Accounts.Products;
using LouisAgent.Accounts.Store.Faults;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace LouisAgent.Accounts.Users;

/// <summary>
/// Identity's sign-in, which also notes a second step that was done in it. A passkey that answers nothing this browser
/// was asked is a failed one like any other, and a database that doesn't answer is not.
/// </summary>
/// <remarks>
/// A subclass that overrides the calls about a second step (Template Method, Identity's own extension point); every
/// other way to sign in stays Identity's.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0087-identity-is-the-identity-server.md">ADR 0087: Identity is the identity server</seealso>
public sealed class AccountSignInManager(
    UserManager<AccountUser> users,
    IHttpContextAccessor context,
    IUserClaimsPrincipalFactory<AccountUser> claims,
    IOptions<IdentityOptions> options,
    ILogger<SignInManager<AccountUser>> log,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<AccountUser> confirmation,
    IOptions<IdentityPasskeyOptions> passkeys,
    CurrentProduct product,
    AccountsOptions accounts,
    TimeProvider time)
    : SignInManager<AccountUser>(users, context, claims, options, log, schemes, confirmation)
{
    /// <summary>Whether the credential came to be checked, before which nothing but a cookie was read.</summary>
    private bool _isChecked;

    /// <summary>The second step of the sign-in under way; none while there is none, or it is another way in.</summary>
    private SecondStepMark? _step;

    /// <summary>Whether the sign-in under way is one with a recovery code.</summary>
    private bool _isRecovery;

    /// <summary>Signs in with a passkey; one sent when this browser wasn't asked to sign in with one fails.</summary>
    public override async Task<SignInResult> PasskeySignInAsync(string credentialJson)
    {
        _isChecked = false;
        try
        {
            return await base.PasskeySignInAsync(credentialJson);
        }
        catch (InvalidOperationException) when (!_isChecked)
        {
            // Identity throws when the browser was last asked to add a passkey; an error after that is not this one.
            return SignInResult.Failed;
        }
        finally
        {
            _step = null;
        }
    }

    /// <summary>
    /// Checks a passkey's signature; one that must also have checked the person, by a finger or a PIN, is both steps in
    /// one. An error of the database's is thrown, not a failed check.
    /// </summary>
    public override async Task<PasskeyAssertionResult<AccountUser>> PerformPasskeyAssertionAsync(string credentialJson)
    {
        _isChecked = true;
        var result = await base.PerformPasskeyAssertionAsync(credentialJson);
        DatabaseFault.ThrowIfBehind(result.Failure);
        if (result.Succeeded && SecondStepMark.CountsPasskeys(passkeys.Value))
            _step = new SecondStepMark(time.GetUtcNow(), result.Passkey.CredentialId);
        return result;
    }

    /// <summary>
    /// Signs in with the app's code, after a password or a provider. A recovery code has a call of its own at Identity,
    /// and is no second step.
    /// </summary>
    public override async Task<SignInResult> TwoFactorAuthenticatorSignInAsync(string code, bool isPersistent,
        bool rememberClient)
    {
        _step = new SecondStepMark(time.GetUtcNow(), Passkey: null);
        try
        {
            return await base.TwoFactorAuthenticatorSignInAsync(code, isPersistent, rememberClient);
        }
        finally
        {
            _step = null;
        }
    }

    /// <summary>Signs in with a recovery code: no second step, but for an operator the way back to one.</summary>
    public override async Task<SignInResult> TwoFactorRecoveryCodeSignInAsync(string recoveryCode)
    {
        _isRecovery = true;
        try
        {
            return await base.TwoFactorRecoveryCodeSignInAsync(recoveryCode);
        }
        finally
        {
            _isRecovery = false;
        }
    }

    /// <summary>
    /// Whether this browser may leave the code out. At the operator's product none may, and an operator may nowhere,
    /// so every sign-in of theirs with a password asks for the code.
    /// </summary>
    public override async Task<bool> IsTwoFactorClientRememberedAsync(AccountUser user) =>
        !product.IsForTheOperator && !IsOperator(user) && await base.IsTwoFactorClientRememberedAsync(user);

    /// <summary>
    /// Writes the sign-in, every way in and every renewal of one. The second step just done goes into its notes, and
    /// so does an operator's recovery code; one that is there already keeps its own time.
    /// </summary>
    public override Task SignInWithClaimsAsync(AccountUser user, AuthenticationProperties? authenticationProperties,
        IEnumerable<Claim> additionalClaims)
    {
        authenticationProperties ??= new AuthenticationProperties();
        if (_step is not null) authenticationProperties.SetString(SignInNotes.SecondStep, _step.ToNote());
        if (_isRecovery && IsOperator(user))
        {
            var used = new SecondStepMark(time.GetUtcNow(), Passkey: null);
            authenticationProperties.SetString(SignInNotes.Recovery, used.ToNote());
            Logger.LogSecondStep(user.Id, SecondStepChange.RecoveryCodeUsed);
        }

        return base.SignInWithClaimsAsync(user, authenticationProperties, additionalClaims);
    }

    /// <summary>Whether the settings name this person as an operator, whatever product they are at.</summary>
    private bool IsOperator(AccountUser user) => accounts.OperatorIds.Contains(user.Id);
}
