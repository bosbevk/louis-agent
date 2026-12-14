using LouisAgent.Abstractions.Sessions;

namespace LouisAgent.Core.Tests.Abstractions.Sessions;

/// <summary>
/// Whom a turn is for, as its host names it: it holds for what runs inside the host's scope, and whoever was named
/// before comes back after, so one caller's name never leaks into the next turn.
/// </summary>
public class TurnPrincipalTests
{
    /// <summary>A principal holds inside its scope, and the one before comes back after.</summary>
    [Test]
    public void APrincipal_HoldsInside_AndTheOneBeforeComesBack()
    {
        var outer = new TurnPrincipal(PrincipalKind.SharedKey, "operator");
        var inner = new TurnPrincipal(PrincipalKind.Account, "tenant-1/user-7");
        TurnPrincipal? during;

        using (TurnPrincipal.Use(outer))
        {
            using (TurnPrincipal.Use(inner))
                during = TurnPrincipal.Current;
            Assert.That(TurnPrincipal.Current, Is.EqualTo(outer));
        }

        Assert.Multiple(() =>
        {
            Assert.That(during, Is.EqualTo(inner));
            Assert.That(TurnPrincipal.Current, Is.Null);
        });
    }

    /// <summary>The person at this machine is named by the operating-system account the host runs as.</summary>
    [Test]
    public void ThePersonAtThisMachine_IsTheAccountTheHostRunsAs() =>
        Assert.That(TurnPrincipal.ForThisMachine(),
            Is.EqualTo(new TurnPrincipal(PrincipalKind.PersonAtThisMachine, Environment.UserName)));
}
