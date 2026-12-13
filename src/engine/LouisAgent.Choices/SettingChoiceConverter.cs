using System.ComponentModel;
using System.Globalization;
using LouisAgent.Choices.Messages;

namespace LouisAgent.Choices;

/// <summary>
/// Reads a choice the configuration binder hands over as <see cref="SettingChoice"/> reads it, so a number is refused
/// where .NET's own enum converter would take it, and the binder's error names the key. Empty text is the enum's first
/// member, which a choice enum keeps as its default, and text of only white space is refused.
/// </summary>
/// <remarks>
/// Adapter: the binder asks an enum's <see cref="TypeConverter"/>, so each choice enum a host binds names this one
/// with <c>[TypeConverter(typeof(SettingChoiceConverter&lt;TEnum&gt;))]</c>, and every section that binds it parses
/// the one way ADR 0024 asks.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public sealed class SettingChoiceConverter<T> : TypeConverter where T : struct, Enum
{
    /// <summary>Text can be read.</summary>
    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) =>
        sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

    /// <summary>The member the text names; a number or a word the enum hasn't is a format error naming both.</summary>
    public override object ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value)
    {
        string text = value as string ?? "";
        bool onlyWhiteSpace = text.Length > 0 && string.IsNullOrWhiteSpace(text);
        if (onlyWhiteSpace || !SettingChoice.TryParse(text, out T? choice))
            throw new FormatException(ChoiceText.Format(ChoiceMessage.NotAChoice, typeof(T).Name, text));
        return choice ?? default(T);
    }
}
