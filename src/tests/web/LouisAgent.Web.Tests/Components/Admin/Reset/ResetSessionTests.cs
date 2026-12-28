using LouisAgent.Web.Access;
using LouisAgent.Web.Components.Admin.Reset;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Testing;
using LouisAgent.Web.Tests.Access;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Components.Admin.Reset;

/// <summary>
/// What the reset panel promises: it names the admin key only where a key is what opens the admin.
/// </summary>
public class ResetSessionTests
{
    private const string Promise =
        "Ends every chat this browser had, forgets what it kept about the site, and reloads.";

    [TestCase(AdminDoor.Key, Promise + " The admin key stays.")]
    [TestCase(AdminDoor.Open, Promise)]
    public void ThePanel_NamesAKey_OnlyWhereOneOpensTheAdmin(AdminDoor door, string words)
    {
        using var ctx = new BunitContext();
        var settings = new ChatSettings();
        ctx.Services.AddSingleton(settings);
        ctx.Services.AddSingleton(FixtureApi.Client(settings));
        ctx.Services.AddSingleton<IAccountAccess>(new ScriptedAccess { AdminDoor = door });

        var cut = ctx.Render<ResetSession>();

        Assert.That(cut.Find("[data-part=admin-reset] .muted, [data-part=admin-reset] p").TextContent.Trim(),
            Is.EqualTo(words));
    }
}
