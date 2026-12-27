using LouisAgent.Accounts.Endpoints.Addresses;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Accounts.Tests.Endpoints.Addresses;

/// <summary>
/// The limit on an email address: which lengths it takes, and that a route sent a longer one never runs, so nothing
/// it does or takes time over can tell whether an account exists.
/// </summary>
public class AddressLimitTests
{
    private static readonly UpperInvariantLookupNormalizer Normalizer = new();

    /// <summary>Every request of Identity's that carries an address, with one over the limit in it.</summary>
    private static IEnumerable<TestCaseData> Bodies()
    {
        string over = new('a', 257);
        object[] bodies =
        [
            new RegisterRequest { Email = over, Password = "" },
            new LoginRequest { Email = over, Password = "" },
            new ForgotPasswordRequest { Email = over },
            new ResetPasswordRequest { Email = over, ResetCode = "", NewPassword = "" },
            new ResendConfirmationEmailRequest { Email = over },
            new InfoRequest { NewEmail = over }
        ];
        return bodies.Select(body => new TestCaseData(body).SetArgDisplayNames(body.GetType().Name));
    }

    /// <summary>At the limit an address is taken, one character more isn't, whatever its characters.</summary>
    [TestCase('a', 0, false)]
    [TestCase('a', 256, false)]
    [TestCase('a', 257, true)]
    [TestCase('é', 256, false)]
    [TestCase('é', 257, true)]
    public void OneCharacterMoreThanTheLimit_IsOver(char letter, int length, bool isOver) =>
        Assert.That(AddressLimit.IsOver(new string(letter, length), Normalizer), Is.EqualTo(isOver));

    /// <summary>
    /// A letter that is written as two when it is normalized counts as two, since the database keeps that form too.
    /// </summary>
    [TestCase(128, false)]
    [TestCase(129, true)]
    public void AnAddressThatGrowsWhenNormalized_IsMeasuredAfterIt(int length, bool isOver) =>
        Assert.That(AddressLimit.IsOver(new string('\u0958', length), Normalizer), Is.EqualTo(isOver));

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

    /// <summary>A body with an address over the limit is answered without its route running.</summary>
    [TestCaseSource(nameof(Bodies))]
    public async Task ABodyOverTheLimit_NeverReachesItsRoute(object body)
    {
        var (answer, ran) = await SendAsync("", body);

        Assert.That(ran, Is.False);
        Assert.That(answer, Is.InstanceOf<ValidationProblem>());
    }

    /// <summary>So is one in the address of the request: a changed email's link, and the passkeys' options.</summary>
    [TestCase("changedEmail")]
    [TestCase("email")]
    public async Task AQueryOverTheLimit_NeverReachesItsRoute(string name)
    {
        var (answer, ran) = await SendAsync($"?{name}={new string('a', 257)}");

        Assert.That(ran, Is.False);
        Assert.That(answer, Is.InstanceOf<ValidationProblem>());
    }

    /// <summary>A body at the limit, one with no address, and a call with neither all reach their route.</summary>
    [Test]
    public async Task WithinTheLimit_TheRouteRuns()
    {
        object?[] sent =
        [
            new RegisterRequest { Email = new string('a', 256), Password = new string('p', 300) },
            new InfoRequest { NewPassword = new string('p', 300) }, new RegisterRequest { Email = null!, Password = "" },
            null
        ];
        foreach (object? body in sent)
            Assert.That((await SendAsync("?code=" + new string('c', 300), body)).Ran, Is.True, $"{body}");
    }

    /// <summary>One call through the filter: what it answered, and whether the route behind it ran.</summary>
    private static async Task<(object? Answer, bool Ran)> SendAsync(string query, object? body = null)
    {
        await using var services = new ServiceCollection().AddSingleton<ILookupNormalizer>(Normalizer)
            .BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services, Request = { QueryString = new(query) } };
        bool ran = false;
        object? answer = await AddressLimit.Filter(new DefaultEndpointFilterInvocationContext(http, body), _ =>
        {
            ran = true;
            return ValueTask.FromResult<object?>("the route's own answer");
        });
        return (answer, ran);
    }
}
