using System.Net;
using LouisAgent.Web.Access;
using LouisAgent.Web.Accounts.Tests.Access;
using LouisAgent.Web.Api;
using LouisAgent.Web.Components.Chat.Sidebar;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Accounts.Tests.Components.Operators;

/// <summary>
/// Who finds the way to the admin at the foot of the chat's sidebar: whoever runs the host, before their second step
/// and after it, and nobody else.
/// </summary>
public class SidebarAdminLinkTests
{
    private const string Link = ".side-footer a[href=admin]";

    [TestCase("operator", 1)]
    [TestCase("operator before their second step", 1)]
    [TestCase("member", 0)]
    [TestCase("signed out", 0)]
    [TestCase("no accounts", 0)]
    [TestCase("no answer", 0)]
    public void TheFoot_LeadsToTheAdmin_ForWhoeverRunsTheHost(string who, int links)
    {
        using var host = Visitor(who);
        var services = host.Context.Services;
        services.AddSingleton(sp => new AgentApi(
            new HttpClient(host.Handler, disposeHandler: false) { BaseAddress = new Uri("http://localhost/") },
            sp.GetRequiredService<ChatSettings>(), sp.GetRequiredService<IAccountAccess>()));
        services.AddSingleton(sp =>
            new CurrencyState(sp.GetRequiredService<AgentApi>(), host.Context.JSInterop.JSRuntime));
        services.AddSingleton(new ChatText());

        var cut = host.Context.Render<ChatSidebar>(parameters => parameters.Add(sidebar => sidebar.Chats, []));

        Assert.That(cut.FindAll(Link).Select(link => link.TextContent.Trim()),
            Is.EqualTo(Enumerable.Repeat("Admin", links)));
    }

    private static OperatorHost Visitor(string who) => who switch
    {
        "operator" => new OperatorHost { Me = OperatorHost.Ready },
        "operator before their second step" => new OperatorHost(),
        "member" => new OperatorHost { Me = TenantsHost.Person("bea", "own") },
        "signed out" => new OperatorHost { Me = (HttpStatusCode.Unauthorized, "") },
        "no accounts" => new OperatorHost { Providers = (HttpStatusCode.NotFound, "") },
        _ => new OperatorHost { Providers = (HttpStatusCode.InternalServerError, "") }
    };
}
