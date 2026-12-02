using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Core.Tests.Abstractions.Tools;

/// <summary>
/// A child that runs as another user gets that user's home, as the machine's accounts file names it, so git, dotnet
/// and Python write where that user may, never in the host's home.
/// </summary>
public class ChildAccountHomeTests
{
    /// <summary>An accounts file as a Linux machine keeps it.</summary>
    private static readonly string[] Accounts =
    [
        "root:x:0:0:root:/root:/bin/bash",
        "skill-runner:x:10001:10001::/home/skill-runner:/usr/sbin/nologin",
        "no-home:x:10002:10002:::/usr/sbin/nologin"
    ];

    /// <summary>A user the file names has the home it gives; one it doesn't, or with none, has none.</summary>
    [Test]
    public void AUsersHome_IsTheOneTheAccountsFileGives()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ChildAccount.HomeIn(Accounts, "skill-runner"), Is.EqualTo("/home/skill-runner"));
            Assert.That(ChildAccount.HomeIn(Accounts, "root"), Is.EqualTo("/root"));
            Assert.That(ChildAccount.HomeIn(Accounts, "no-home"), Is.Null);
            Assert.That(ChildAccount.HomeIn(Accounts, "skill"), Is.Null);
            Assert.That(ChildAccount.HomeIn(Accounts, "nobody-here"), Is.Null);
        });
    }

    /// <summary>The host's own account keeps the host's home, as its children always have.</summary>
    [Test]
    public void TheHostsAccount_HasNoHomeOfItsOwn() => Assert.That(ChildAccount.Host.Home, Is.Null);
}
