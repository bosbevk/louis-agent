using LouisAgent.Accounts.Users;

namespace LouisAgent.Accounts.Tests.Users;

/// <summary>A new account signs in with its email, and knows when it was made.</summary>
public class AccountUserTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 7, 12, 0, 0, TimeSpan.FromHours(2));

    /// <summary>The email is kept as given, trimmed, and is the user name too.</summary>
    [Test]
    public void New_SignsInWithItsEmail()
    {
        var user = AccountUser.New(" ann@example.com ", Now);

        Assert.Multiple(() =>
        {
            Assert.That(user.Email, Is.EqualTo("ann@example.com"));
            Assert.That(user.UserName, Is.EqualTo("ann@example.com"));
            Assert.That(user.DisplayName, Is.Null);
            Assert.That(user.EmailConfirmed, Is.False);
        });
    }

    /// <summary>The time it was made is kept in UTC, whatever zone the clock gave (ADR 0046).</summary>
    [Test]
    public void New_KeepsWhenItWasMade_InUtc()
    {
        var user = AccountUser.New("ann@example.com", Now);

        Assert.That(user.CreatedAt, Is.EqualTo(new DateTimeOffset(2026, 11, 7, 10, 0, 0, TimeSpan.Zero)));
        Assert.That(user.CreatedAt.Offset, Is.EqualTo(TimeSpan.Zero));
    }
}
