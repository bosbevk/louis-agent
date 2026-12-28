using LouisAgent.Web.Access;
using LouisAgent.Web.Api;
using LouisAgent.Web.Components.Chat.Sidebar;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Tests.Access;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Components.Chat.Sidebar;

/// <summary>
/// The API key field in the sidebar's settings is for a site without accounts: where there are some no key is sent,
/// and while that isn't known nothing asks for one.
/// </summary>
public class SidebarKeyFieldTests
{
    private const string Field = ".sidebar-settings input[type=password]";

    [Test]
    public void TheKeyField_IsThereOnlyWithoutAccounts([Values] AdminDoor door)
    {
        using var context = new BunitContext();

        var cut = Render(context, new ScriptedAccess { AdminDoor = door });

        Assert.That(cut.FindAll(Field), Has.Count.EqualTo(door == AdminDoor.Key ? 1 : 0));
    }

    [Test]
    public async Task TheKeyField_ComesOnceItIsKnownThereAreNoAccounts()
    {
        using var context = new BunitContext();
        var access = new ScriptedAccess { AdminDoor = AdminDoor.NotKnown };
        var cut = Render(context, access);
        int before = cut.FindAll(Field).Count;

        access.AdminDoor = AdminDoor.Key;
        await cut.InvokeAsync(access.TellOfTheDoor);

        Assert.That((before, cut.FindAll(Field).Count), Is.EqualTo((0, 1)));
    }

    private static IRenderedComponent<ChatSidebar> Render(BunitContext context, IAccountAccess access)
    {
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddSingleton(new ChatText());
        var client = new HttpClient(new StubHandler(FixtureApi.Answer)) { BaseAddress = new Uri("http://localhost/") };
        context.Services.AddSingleton(
            new CurrencyState(new AgentApi(client, new ChatSettings()), context.JSInterop.JSRuntime));
        context.Services.AddSingleton(access);
        return context.Render<ChatSidebar>(parameters => parameters.Add(sidebar => sidebar.Chats, []));
    }
}
