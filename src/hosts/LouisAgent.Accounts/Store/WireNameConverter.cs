using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Store;
using LouisAgent.Choices;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace LouisAgent.Accounts.Store;

/// <summary>
/// Keeps a choice in its column by its wire name, and refuses a text that names none, so a row nobody can read never
/// counts as the first choice.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
internal sealed class WireNameConverter<T>() : ValueConverter<T, string>(choice => choice.Wire(), text => Read(text))
    where T : struct, Enum
{
    /// <summary>The choice this text names.</summary>
    private static T Read(string text)
    {
        if (SettingChoice.TryParse(text, out T? choice) && choice is { } known) return known;
        var unknown = new ChoiceUnknownHoles(text, typeof(T).Name);
        throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.ChoiceUnknown, unknown));
    }
}
