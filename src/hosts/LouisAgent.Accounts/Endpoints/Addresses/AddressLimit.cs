using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Endpoints;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;

namespace LouisAgent.Accounts.Endpoints.Addresses;

/// <summary>
/// What an account's email address can be: how long, and of which characters. <c>AccountRequestGuard</c> asks it of
/// every request, and the provider's callback of the address the provider gives.
/// </summary>
internal static class AddressLimit
{
    /// <summary>
    /// A fact of the database, no setting: Identity makes its columns for an email and a user name, as given and
    /// normalized, 256 characters wide.
    /// </summary>
    public const int MaxLength = 256;

    /// <summary>
    /// The refusal of an address that is longer than an account's can be, as given or normalized, or that can't be
    /// normalized at all; none for any other.
    /// </summary>
    public static ValidationProblem? RefusalOf(string address, ILookupNormalizer normalizer)
    {
        // As given first, so only an address within the limit is ever normalized; that form may still be longer.
        if (address.Length > MaxLength) return TooLong();
        try
        {
            return normalizer.NormalizeEmail(address).Length > MaxLength ? TooLong() : null;
        }
        catch (ArgumentException)
        {
            // .NET normalizes no text with half a letter in it, or with the code that Unicode gives to no character.
            return CharacterNotAllowed();
        }
    }

    /// <summary>
    /// The refusal of an address an account is about to get, when it has a character Identity allows in no user name;
    /// none for any other. The address becomes the user name too, in a save of its own when it changes.
    /// </summary>
    public static ValidationProblem? RefusalOfNew(string address, IdentityOptions identity)
    {
        // Identity's own list, where none named allows every character.
        string? allowed = identity.User.AllowedUserNameCharacters;
        if (string.IsNullOrEmpty(allowed)) return null;
        return address.All(letter => allowed.Contains(letter)) ? null : CharacterNotAllowed();
    }

    /// <summary>The refusal of one of its characters.</summary>
    private static ValidationProblem CharacterNotAllowed() =>
        AccountProblems.Of(nameof(RegisterRequest.Email), AccountUserText.EmailCharacterNotAllowed);

    /// <summary>The refusal of a longer one.</summary>
    private static ValidationProblem TooLong()
    {
        var tooLong = new EmailTooLongHoles(MaxLength);
        return AccountProblems.Of(nameof(RegisterRequest.Email), AccountUserText.EmailTooLong, tooLong);
    }
}
