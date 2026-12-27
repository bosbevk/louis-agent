using LouisAgent.Accounts.Endpoints.Addresses;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.Tests.Endpoints.Addresses;

/// <summary>The limit on an email address: which lengths it takes, and where the number comes from.</summary>
public class AddressLimitTests
{
    private static readonly UpperInvariantLookupNormalizer Normalizer = new();

    /// <summary>At the limit an address is taken, one character more isn't, whatever its characters.</summary>
    [TestCase('a', 0, false)]
    [TestCase('a', 256, false)]
    [TestCase('a', 257, true)]
    [TestCase('é', 256, false)]
    [TestCase('é', 257, true)]
    public void OneCharacterMoreThanTheLimit_IsOver(char letter, int length, bool isOver) =>
        Assert.That(IsOver(new string(letter, length)), Is.EqualTo(isOver));

    /// <summary>
    /// A letter that is written as two when it is normalized counts as two, since the database keeps that form too.
    /// </summary>
    [TestCase(128, false)]
    [TestCase(129, true)]
    public void AnAddressThatGrowsWhenNormalized_IsMeasuredAfterIt(int length, bool isOver) =>
        Assert.That(IsOver(new string('\u0958', length)), Is.EqualTo(isOver));

    /// <summary>Whether this address is refused; every one here can be read, so only for its length.</summary>
    private static bool IsOver(string address) => AddressLimit.RefusalOf(address, Normalizer) is not null;

    /// <summary>The limit is the width of the four columns an address is kept in.</summary>
    [Test]
    public void TheLimit_IsTheColumnsWidth()
    {
        using var db = new AccountsDbContext(AccountsDbContextFactory.Options("Server=nowhere;Encrypt=true"));
        var user = db.Model.FindEntityType(typeof(AccountUser))!;
        string[] columns =
        [
            nameof(AccountUser.Email), nameof(AccountUser.NormalizedEmail), nameof(AccountUser.UserName),
            nameof(AccountUser.NormalizedUserName)
        ];

        Assert.That(columns.Select(column => user.FindProperty(column)!.GetMaxLength()),
            Is.All.EqualTo(AddressLimit.MaxLength));
    }
}
