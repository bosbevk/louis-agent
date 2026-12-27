using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;

namespace LouisAgent.Accounts.Tests.Store;

/// <summary>A choice is kept in the database by its name, and a name nobody knows is refused, never guessed.</summary>
public class WireNameConverterTests
{
    [TestCase(TenantState.Active, "active")]
    [TestCase(TenantState.Paused, "paused")]
    public void AState_IsKeptByItsName_AndReadBack(TenantState state, string kept)
    {
        var converter = new WireNameConverter<TenantState>();

        Assert.That(converter.ConvertToProvider(state), Is.EqualTo(kept));
        Assert.That(converter.ConvertFromProvider(kept), Is.EqualTo(state));
    }

    /// <summary>Not even an empty one is read as the first.</summary>
    [TestCase("")]
    [TestCase("boss")]
    public void ANameNobodyKnows_IsRefused(string kept) =>
        Assert.That(() => new WireNameConverter<MembershipRole>().ConvertFromProvider(kept),
            Throws.InvalidOperationException.With.Message.Contains($"'{kept}', which names no MembershipRole"));
}
