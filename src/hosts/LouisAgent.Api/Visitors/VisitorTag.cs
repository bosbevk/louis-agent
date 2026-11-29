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

    /// <summary>
    /// A visitor's stable key (FX274): a keyed hash of their address with no date, kept with their chat so a chat read
    /// back after a restart is still theirs, and never the address; none without a salt.
    /// </summary>
    public static string? KeyOf(string? salt, string address) => Mac(salt, $"visitor|{address}");

    /// <summary>
    /// The visitor's tag for the day <paramref name="at"/> falls in, in UTC, made from their stable key; none without a
    /// salt.
    /// </summary>
    public static string? Of(string? salt, string visitorKey, DateTimeOffset at) =>
        Mac(salt, $"{at.UtcDateTime.ToString(DayFormat, CultureInfo.InvariantCulture)}|{visitorKey}");

    /// <summary>HMAC-SHA256 of the text, keyed by the salt, as lower-case hex; none without a salt.</summary>
    private static string? Mac(string? salt, string text)
    {
        if (string.IsNullOrEmpty(salt)) return null;
        byte[] mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(salt), Encoding.UTF8.GetBytes(text));
        return Convert.ToHexStringLower(mac);
    }
}
