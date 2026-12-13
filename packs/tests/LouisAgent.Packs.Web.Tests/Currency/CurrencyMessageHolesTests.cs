using LouisAgent.Packs.Web.Currency.Messages;
using LouisAgent.Abstractions.Testing.Messages;

namespace LouisAgent.Packs.Web.Tests.Currency;

/// <summary>
/// Every message of the currency tool with holes in its text names the record that fills them, and the record's
/// properties are exactly those holes, so a misspelt hole fails here rather than in a chat (ADR 0119).
/// </summary>
public class CurrencyMessageHolesTests
{
    /// <summary>Each of the currency tool's texts with holes names a record that matches its holes.</summary>
    [Test]
    public void EveryMessageWithHoles_NamesItsRecord()
    {
        Type[] messageEnums = [typeof(CurrencyToolMessage)];

        Assert.That(MessageHoles.FindProblems(messageEnums), Is.Empty);
        var missing = MessageHoles.FindMissing(messageEnums);
        Assert.That(missing, Is.Empty, string.Join(Environment.NewLine, missing));
    }
}
