using System.ComponentModel;
using System.Text.Json.Serialization;

namespace LouisAgent.Choices.Tests;

/// <summary>
/// A choice bound from configuration reads as <see cref="SettingChoice"/> reads it: a name in any case or its wire
/// name, and never a number, which .NET's own enum converter would take.
/// </summary>
public class SettingChoiceConverterTests
{
    /// <summary>A choice of two, the second with a wire name of its own, as a bound setting's enum is.</summary>
    [TypeConverter(typeof(SettingChoiceConverter<Lock>))]
    public enum Lock
    {
        Shut,
        [JsonStringEnumMemberName("wide-open")][SettingAlias("open")] WideOpen,
    }

    /// <summary>A member's other name, declared on it, reads as the member, by the parser and the binder alike.</summary>
    [Test]
    public void AnAliasOnAMember_ReadsAsTheMember()
    {
        bool read = SettingChoice.TryParse("OPEN", out Lock? parsed);

        Assert.Multiple(() =>
        {
            Assert.That((read, parsed), Is.EqualTo((true, (Lock?)Lock.WideOpen)));
            Assert.That(Converter.ConvertFromInvariantString("open"), Is.EqualTo(Lock.WideOpen));
            Assert.That(SettingChoice.Names<Lock>(), Is.EqualTo(new[] { "shut", "wide-open" }), "an alias is no name");
        });
    }

    /// <summary>The converter the binder finds for the enum.</summary>
    private static TypeConverter Converter => TypeDescriptor.GetConverter(typeof(Lock));

    /// <summary>
    /// A name in any case, its wire name, or empty text (the first member, the default), as SettingChoice reads them.
    /// </summary>
    [TestCase("shut", Lock.Shut)]
    [TestCase(" SHUT ", Lock.Shut)]
    [TestCase("wide-open", Lock.WideOpen)]
    [TestCase("WideOpen", Lock.WideOpen)]
    [TestCase("", Lock.Shut)]
    public void AChoice_ReadsAsSettingChoiceReadsIt(string text, Lock expected) =>
        Assert.That(Converter.ConvertFromInvariantString(text), Is.EqualTo(expected));

    /// <summary>A number names nothing anyone wrote, and white space names nothing at all, so each is refused like an unknown word, naming the enum.</summary>
    [TestCase("1")]
    [TestCase("7")]
    [TestCase("ajar")]
    [TestCase("  ")]
    public void ANumberOrAnUnknownWord_IsRefused(string text) =>
        Assert.That(() => Converter.ConvertFromInvariantString(text),
            Throws.TypeOf<FormatException>().With.Message.Contains(text).And.Message.Contains(nameof(Lock)));
}
