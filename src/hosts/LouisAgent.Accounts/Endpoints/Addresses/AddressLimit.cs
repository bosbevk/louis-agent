using Microsoft.AspNetCore.Identity;

namespace LouisAgent.Accounts.Endpoints.Addresses;

/// <summary>
/// The longest email address an account can have. <c>AccountRequestGuard</c> asks it of every request, and the
/// provider's callback of the address the provider gives.
/// </summary>
internal static class AddressLimit
{
    /// <summary>
    /// A fact of the database, no setting: Identity makes its columns for an email and a user name, as given and
    /// normalized, 256 characters wide.
    /// </summary>
    public const int MaxLength = 256;

    /// <summary>Whether an address, as given or normalized, is longer than an account's can be.</summary>
    public static bool IsOver(string address, ILookupNormalizer normalizer) =>
        // As given first, so only an address within the limit is ever normalized; that form may still be longer.
        address.Length > MaxLength || normalizer.NormalizeEmail(address).Length > MaxLength;
}
