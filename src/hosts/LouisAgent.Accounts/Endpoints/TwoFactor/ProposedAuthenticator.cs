using System.Security.Cryptography;
using System.Text.Json;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.DataProtection;

namespace LouisAgent.Accounts.Endpoints.TwoFactor;

/// <summary>
/// A new authenticator app that isn't on the account yet: its key, whose it is, how the account stood and when it was
/// made. The browser keeps it, sealed so that only this host reads or makes one, and the database holds none of it.
/// </summary>
/// <remarks>
/// Sealed here and not with Identity's own user tokens: those write their purpose in the log and the metrics, which
/// would be the key, and last a day by a setting the mails' links share.
/// </remarks>
/// <param name="UserId">The account it was made for.</param>
/// <param name="Stamp">The account's security stamp then, which every change of a password or a code renews.</param>
/// <param name="Key">The new app's key.</param>
/// <param name="At">When it was made.</param>
/// <seealso href="https://learn.microsoft.com/aspnet/core/security/data-protection/consumer-apis/purpose-strings?view=aspnetcore-11.0">Microsoft: a protector's purpose</seealso>
internal sealed record ProposedAuthenticator(string UserId, string? Stamp, string Key, DateTimeOffset At)
{
    /// <summary>What its seal is for, so nothing else the host sealed can be passed off as one.</summary>
    private const string Purpose = "LouisAgent.Accounts.ProposedAuthenticator";

    /// <summary>The proposal of this key for the account as it is now.</summary>
    public static ProposedAuthenticator For(AccountUser user, string key, DateTimeOffset now) =>
        new(user.Id, user.SecurityStamp, key, now);

    /// <summary>The text the browser keeps.</summary>
    public string Seal(IDataProtectionProvider seals) =>
        seals.CreateProtector(Purpose).Protect(JsonSerializer.Serialize(this, AccountJson.Web));

    /// <summary>The proposal in a text; none when this host didn't seal it, or it was altered.</summary>
    public static ProposedAuthenticator? Open(string text, IDataProtectionProvider seals)
    {
        try
        {
            string opened = seals.CreateProtector(Purpose).Unprotect(text);
            return JsonSerializer.Deserialize<ProposedAuthenticator>(opened, AccountJson.Web);
        }
        catch (Exception error) when (error is CryptographicException or JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether it is for this account as it is now, and wasn't made before this time. Once its app is confirmed the
    /// stamp is a new one, so it works once.
    /// </summary>
    public bool IsFor(AccountUser user, DateTimeOffset oldest) =>
        UserId == user.Id && Stamp == user.SecurityStamp && At >= oldest;
}
