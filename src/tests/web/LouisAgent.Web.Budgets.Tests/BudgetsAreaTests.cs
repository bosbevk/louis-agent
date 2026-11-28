using LouisAgent.Web.Budgets.Admin;
using LouisAgent.Web.Budgets.Client;
using LouisAgent.Web.Components.Areas;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Budgets.Tests;

/// <summary>
/// The budgets page is an area a site names with <c>.Budgets()</c>: its page, the client it reads with, the sidebar's
/// link and the home's card. A site that names no budgets ships none of it.
/// </summary>
public class BudgetsAreaTests
{
    /// <summary>The admin's layout a site gives its admin pages.</summary>
    private sealed class AdminLayout;

    /// <summary>Named beside the admin, the budgets register their page, client, link and card.</summary>
    [Test]
    public void TheBudgets_AreAnArea_WithTheirPageClientLinkAndCard()
    {
        var services = new ServiceCollection();
        services.AddSiteAreas(areas => areas.Admin(typeof(AdminLayout)).Budgets());
        var areas = (SiteAreas)services.Single(d => d.ServiceType == typeof(SiteAreas)).ImplementationInstance!;

        Assert.Multiple(() =>
        {
            Assert.That(areas.Names, Does.Contain("budgets"));
            Assert.That(areas.PageAssemblies, Does.Contain(BudgetsLibrary.Assembly));
            Assert.That(areas.AdminLinks, Does.Contain(typeof(BudgetsLinks)));
            Assert.That(areas.AdminCards, Does.Contain(typeof(BudgetsCard)));
            Assert.That(services.Any(d => d.ServiceType == typeof(BudgetsApi)), Is.True);
        });
    }
}
