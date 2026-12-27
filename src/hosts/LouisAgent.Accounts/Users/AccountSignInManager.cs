using LouisAgent.Accounts.Store.Faults;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace LouisAgent.Accounts.Users;

/// <summary>
/// Identity's sign-in, where a passkey that answers nothing this browser was asked is a failed one like any other,
/// and a database that doesn't answer is not.
/// </summary>
/// <remarks>
/// A subclass that overrides the two calls about a passkey (Template Method, Identity's own extension point); every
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
    IUserConfirmation<AccountUser> confirmation)
    : SignInManager<AccountUser>(users, context, claims, options, log, schemes, confirmation)
{
    /// <summary>Whether the credential came to be checked, before which nothing but a cookie was read.</summary>
    private bool _isChecked;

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
    }

    /// <summary>Checks a passkey's signature; an error of the database's is thrown, not a failed check.</summary>
    public override async Task<PasskeyAssertionResult<AccountUser>> PerformPasskeyAssertionAsync(string credentialJson)
    {
        _isChecked = true;
        var result = await base.PerformPasskeyAssertionAsync(credentialJson);
        DatabaseFault.ThrowIfBehind(result.Failure);
        return result;
    }
}
