// The data annotations' Range, the one the options validator reads.

using SettingRange = System.ComponentModel.DataAnnotations.RangeAttribute;

namespace LouisAgent.Api.Config;

/// <summary>
/// The guide's door, <c>Api:Door</c>: the identities a visitor with no key and no sign-in may open a session as, and
/// how many times a day from one address across them all. None named, or a cap of 0, keeps the door shut, which is
/// the default; a cap that isn't a whole number of 0 or more stops the host as it starts, so the door never opens on
/// a typo.
/// </summary>
/// <remarks>
/// An allow-list: an identity it doesn't name is behind the key, as every identity is without the door.
/// </remarks>
public sealed class OpenDoorOptions
{
    /// <summary>The key that holds the salt a visitor's day tag is hashed with, as configuration names it.</summary>
    public const string VisitorSaltKey = "Api:Door:VisitorSalt";

    /// <summary>The identities' names, as the catalogue knows them; none shuts the door.</summary>
    public IReadOnlyList<string> Identities { get; set; } = [];

    /// <summary>The sessions one address may open a day, across them all; 0 shuts the door.</summary>
    [SettingRange(0, int.MaxValue)]
    public int SessionsPerDay { get; set; }

    /// <summary>
    /// The secret key a visitor's day tag on the ledger is hashed with; none, and no visitor is tagged, so a host never
    /// keeps a hash anyone could reverse.
    /// </summary>
    public string? VisitorSalt { get; set; }

    /// <summary>No door at all: what every host has unless its settings open one.</summary>
    public static OpenDoorOptions Shut => new();

    /// <summary>Whether a visitor may open any identity's sessions at all.</summary>
    public bool IsOpen => Identities.Count > 0 && SessionsPerDay > 0;

    /// <summary>
    /// The identity the door admits for the one asked for, named as the host names it; none if it isn't one.
    /// </summary>
    public string? Admits(string? identity) => identity is null
        ? null
        : Identities.FirstOrDefault(name => string.Equals(name, identity, StringComparison.OrdinalIgnoreCase));
}
