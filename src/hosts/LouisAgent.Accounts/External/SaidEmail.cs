using System.Security.Claims;

namespace LouisAgent.Accounts.External;

/// <summary>
/// The email a provider named for a person, and whether it marked it as verified; each provider decides from the two
/// what its sign-in proves.
/// </summary>
internal sealed record SaidEmail(string Address, bool IsMarkedVerified)
{
    /// <summary>The provider's mark on the email, by the name OpenID Connect gives it.</summary>
    public const string VerifiedClaim = "email_verified";

    /// <summary>
    /// Reads it from what the provider's handler hands on; none when it named no email, or more than one.
    /// </summary>
    public static SaidEmail? From(ClaimsPrincipal person)
    {
        // An id token and the person's data may each name one: two that differ leave open which one the mark is about.
        var addresses = person.FindAll(ClaimTypes.Email).Select(claim => claim.Value.Trim())
            .Where(address => address.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (addresses.Count != 1) return null;

        // The mark comes as "true" from a token and "True" from JSON; a missing one is a no, and so is any other.
        var marks = person.FindAll(VerifiedClaim).Select(claim => claim.Value).ToList();
        bool isVerified = marks.Count > 0 &&
                          marks.All(mark => mark.Equals(bool.TrueString, StringComparison.OrdinalIgnoreCase));
        return new SaidEmail(addresses[0], isVerified);
    }
}
