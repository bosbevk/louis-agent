using System.Security.Claims;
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
    TimeProvider time)
    : SignInManager<AccountUser>(users, context, claims, options, log, schemes, confirmation)
{
    /// <summary>What Identity's options say when a passkey that didn't check the person is none.</summary>
    /// <seealso href="https://www.w3.org/TR/webauthn-3/#enumdef-userverificationrequirement">W3C: user verification</seealso>
    private const string PersonMustBeChecked = "required";

    /// <summary>Whether the credential came to be checked, before which nothing but a cookie was read.</summary>
    private bool _isChecked;

    /// <summary>The second step of the sign-in under way; none while there is none, or it is another way in.</summary>
    private SecondStepMark? _step;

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
        // Identity fails one that didn't check the person only where its options require that, as they do unless a
        // host changes them; it doesn't say otherwise whether the person was checked.
        if (result.Succeeded && passkeys.Value.UserVerificationRequirement == PersonMustBeChecked)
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

    /// <summary>
    /// Whether this browser may leave the code out. At the operator's product none may, since a sign-in without the
    /// code would never open the operator's doors again.
    /// </summary>
    public override async Task<bool> IsTwoFactorClientRememberedAsync(AccountUser user) =>
        !product.IsForTheOperator && await base.IsTwoFactorClientRememberedAsync(user);

    /// <summary>
    /// Writes the sign-in, every way in and every renewal of one. The second step just done goes into its notes; one
    /// that is there already keeps its own time.
    /// </summary>
    public override Task SignInWithClaimsAsync(AccountUser user, AuthenticationProperties? authenticationProperties,
        IEnumerable<Claim> additionalClaims)
    {
        authenticationProperties ??= new AuthenticationProperties();
        if (_step is not null) authenticationProperties.SetString(SignInNotes.SecondStep, _step.ToNote());
        return base.SignInWithClaimsAsync(user, authenticationProperties, additionalClaims);
    }
}
