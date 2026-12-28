using System.Text.Json;
using LouisAgent.Accounts.Contracts;
using Microsoft.AspNetCore.Identity;

namespace LouisAgent.Accounts.Operators;

/// <summary>
/// The second step a person did in one sign-in, kept in that sign-in's sealed notes. Identity marks a code and a
/// recovery code alike and a passkey not at all, so the accounts write a mark of their own.
/// </summary>
/// <param name="At">When it was done.</param>
/// <param name="Passkey">The id of the passkey that checked the person; none when it was the app's code.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
internal sealed record SecondStepMark(DateTimeOffset At, byte[]? Passkey)
{
    /// <summary>What Identity's options say when a passkey that didn't check the person is none.</summary>
    /// <seealso href="https://www.w3.org/TR/webauthn-3/#enumdef-userverificationrequirement">W3C: user verification</seealso>
    private const string PersonMustBeChecked = "required";

    /// <summary>
    /// Whether a passkey is a second step on this host. Identity fails one that didn't check the person only where its
    /// options require that, as they do unless a host changes them, and doesn't say otherwise whether it did.
    /// </summary>
    public static bool CountsPasskeys(IdentityPasskeyOptions options) =>
        options.UserVerificationRequirement == PersonMustBeChecked;

    /// <summary>How far one copy of the program's clock may run ahead of another's.</summary>
    private static readonly TimeSpan ClocksApart = TimeSpan.FromMinutes(5);

    /// <summary>The mark as a sign-in's note.</summary>
    public string ToNote() => JsonSerializer.Serialize(this, AccountJson.Web);

    /// <summary>The mark in a note; none when there is no note, or none this version wrote.</summary>
    public static SecondStepMark? Parse(string? note)
    {
        if (string.IsNullOrEmpty(note)) return null;
        try
        {
            return JsonSerializer.Deserialize<SecondStepMark>(note, AccountJson.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Whether it was done no longer ago than this, up to and with the last moment.</summary>
    public bool IsFresh(DateTimeOffset now, TimeSpan longest) => now - At <= longest && At - now <= ClocksApart;
}
