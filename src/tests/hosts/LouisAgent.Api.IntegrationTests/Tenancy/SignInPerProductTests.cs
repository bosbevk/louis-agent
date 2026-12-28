using System.Net;
using LouisAgent.Accounts.Contracts;
using Microsoft.EntityFrameworkCore;
using static LouisAgent.Api.IntegrationTests.Tenancy.TenancyHost;

namespace LouisAgent.Api.IntegrationTests.Tenancy;

/// <summary>
/// A sign-in belongs to the product it was made at, and there it goes on as Identity has it: renewed while it is used,
/// and ended by a changed password. Runs when <c>ACCOUNTS_SQL_TEST_URL</c> is set.
/// </summary>
[Category("Integration")]
public class SignInPerProductTests
{
    private const string Database = "louis_agent_test_sign_in_per_product";

    /// <summary>How long Identity takes a sign-in on its word before it asks the database again.</summary>
    private static readonly TimeSpan PastTheNextCheck = TimeSpan.FromMinutes(31);

    private TenancyHost _host = null!;

    /// <summary>One customer with both products, and somebody in it.</summary>
    [OneTimeSetUp]
    public async Task StartWithBothProducts()
    {
        Needed();
        await DropAsync(Database);
        _host = await StartAsync(Database);
        await _host.AddTenantAsync("smith", One, Two);
        await _host.AddPersonAsync("sam", "smith");
    }

    /// <summary>Stops the host and drops its database.</summary>
    [OneTimeTearDown]
    public async Task StopAndDrop()
    {
        if (_host is not null) await _host.DisposeAsync();
        await DropAsync(Database);
    }

    /// <summary>
    /// One product's sign-in is nobody's at the other, for the account's routes and the API's alike, though the person
    /// has both; a sign-in of its own works there.
    /// </summary>
    [TestCase(OneAddress, TwoAddress, "two/smith")]
    [TestCase(TwoAddress, OneAddress, "one/smith")]
    public async Task ACookieFromOneProduct_IsRefusedAtAnother(string made, string shown, string itsOwn)
    {
        using var mine = _host.OpenBrowser(made);
        await mine.SignInAsync("sam");
        using var other = _host.OpenBrowser(shown);

        other.SignIn = mine.SignIn;
        using var me = await other.SendAsync(HttpMethod.Get, "/account/me");
        other.SignIn = mine.SignIn;
        string scope = await other.ReadScopeAsync();
        await other.SignInAsync("sam");

        Assert.Multiple(async () =>
        {
            Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(scope, Is.EqualTo("401"));
            Assert.That(await other.ReadScopeAsync(), Is.EqualTo(itsOwn));
        });
    }

    /// <summary>A sign-in past half its life is renewed at its own product, and never at another.</summary>
    [Test]
    public async Task ARefusedCookie_IsNotRenewed()
    {
        using var mine = _host.OpenBrowser();
        await mine.SignInAsync("sam");
        using var other = _host.OpenBrowser(TwoAddress);
        other.SignIn = mine.SignIn;
        _host.Clock.Advance(TimeSpan.FromDays(8));

        using var refused = await other.SendAsync(HttpMethod.Get, "/account/me");
        using var taken = await mine.SendAsync(HttpMethod.Get, "/account/me");

        Assert.Multiple(() =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(TenancyBrowser.SetBy(refused).Where(cookie => cookie.Value.Length > 0), Is.Empty);
            Assert.That(taken.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(TenancyBrowser.SetBy(taken).Where(cookie => cookie.Value.Length > 0), Is.Not.Empty);
        });
    }

    /// <summary>At its own product a sign-in still works after Identity renewed it, and still only there.</summary>
    [Test]
    public async Task AtItsOwnProduct_ItWorksAfterARefresh()
    {
        using var mine = _host.OpenBrowser();
        await mine.SignInAsync("sam");
        string first = mine.SignIn!;
        _host.Clock.Advance(PastTheNextCheck);

        string scope = await mine.ReadScopeAsync();
        using var other = _host.OpenBrowser(TwoAddress);
        other.SignIn = mine.SignIn;

        Assert.Multiple(async () =>
        {
            Assert.That(mine.SignIn, Is.Not.EqualTo(first), "Identity renewed it");
            Assert.That(scope, Is.EqualTo("one/smith"));
            Assert.That(await mine.ReadScopeAsync(), Is.EqualTo("one/smith"));
            Assert.That(await other.ReadScopeAsync(), Is.EqualTo("401"));
        });
    }

    /// <summary>
    /// A changed password still ends every other sign-in of the person at Identity's next check, one that chose a
    /// tenant in the meantime too.
    /// </summary>
    [Test]
    public async Task AChangedPassword_StillSignsOut()
    {
        await _host.AddPersonAsync("pat", "smith");
        using var old = _host.OpenBrowser();
        await old.SignInAsync("pat");
        using var changing = _host.OpenBrowser();
        await changing.SignInAsync("pat");

        var change = new PasswordChange(Password, "Another-one-2");
        using var changed = await changing.SendAsync(HttpMethod.Post, "/account/manage/info", change);
        _host.Clock.Advance(TimeSpan.FromMinutes(20));
        using var chosen = await old.ChooseAsync("smith");
        _host.Clock.Advance(TimeSpan.FromMinutes(11));
        using var me = await old.SendAsync(HttpMethod.Get, "/account/me");

        Assert.Multiple(() =>
        {
            Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(chosen.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    /// <summary>What Identity's own route takes to change a password.</summary>
    private sealed record PasswordChange(string OldPassword, string NewPassword);
}
