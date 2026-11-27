using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace LouisAgent.Api.Visitors;

/// <summary>
/// Who a visitor is for the day, on the ledger, without their address: a keyed hash of the address and the UTC day,
/// so one visitor's requests add up within a day, the tag changes the next, and nobody without the key can try every
/// address to find whose it is. With no key, there's no tag.
/// </summary>
/// <remarks>
/// HMAC-SHA256 with <c>VISITOR_SALT</c> as its key: Louis's pick, over a plain SHA-256 of the salt, the day and the
/// address (a home-made keyed hash where a standard one exists) and over one tag for every day (a lasting pseudonym).
/// ENISA's pseudonymisation report names keyed hashing for IP addresses.
/// </remarks>
/// <seealso href="https://www.enisa.europa.eu/publications/pseudonymisation-techniques-and-best-practices">ENISA: pseudonymisation techniques and best practices</seealso>
public static class VisitorTag
{
    /// <summary>The UTC day the tag is for, as it goes into the hash.</summary>
    private const string DayFormat = "yyyy-MM-dd";

    /// <summary>The visitor's tag for the day <paramref name="at"/> falls in, in UTC; none without a key.</summary>
    public static string? Of(string? key, string address, DateTimeOffset at)
    {
        if (string.IsNullOrEmpty(key)) return null;
        string day = at.UtcDateTime.ToString(DayFormat, CultureInfo.InvariantCulture);
        byte[] mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes($"{day}|{address}"));
        return Convert.ToHexStringLower(mac);
    }
}
