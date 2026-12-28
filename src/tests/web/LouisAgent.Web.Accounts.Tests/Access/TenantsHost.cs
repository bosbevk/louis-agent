using System.Net;
using Bunit.TestDoubles;
using LouisAgent.Web.Access;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Client.Tenants;
using LouisAgent.Web.Accounts.Tests.Components;
using LouisAgent.Web.Api;
using LouisAgent.Web.Components.Chat.Header.Menu;
using LouisAgent.Web.Components.Frames;
using LouisAgent.Web.Storage;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Accounts.Tests.Access;

/// <summary>
/// One load of a page on a site with accounts, over an API whose answers a test changes as it goes: who is signed in,
/// and which tenants are theirs.
/// </summary>
internal sealed class TenantsHost : IDisposable
{
    private readonly BunitContext _context;

    private readonly StubHandler _handler;

    /// <summary>What <c>/account/me</c> answers; nobody by default.</summary>
    public (HttpStatusCode Status, string Json) Me { get; set; } = (HttpStatusCode.Unauthorized, "");

    /// <summary>What <c>/account/tenants</c> answers.</summary>
    public (HttpStatusCode Status, string Json) Tenants { get; set; } = (HttpStatusCode.OK, """{"tenants":[]}""");

    /// <summary>What <c>/account/providers</c> answers: a 404 is an API without accounts.</summary>
    public HttpStatusCode Accounts { get; set; } = HttpStatusCode.OK;

    /// <summary>What the admin's routes answer.</summary>
    public HttpStatusCode Admin { get; set; } = HttpStatusCode.NoContent;

    /// <summary>The key each call carried, in the order of <see cref="Asked"/>; null for a call without one.</summary>
    public List<string?> Keys { get; } = [];

    /// <summary>What answers in this host's place, for the calls it has an answer for.</summary>
    public Func<HttpRequestMessage, HttpResponseMessage?>? Instead { get; set; }

    /// <summary>Ends once the page let an exception through, which the app shows as its error bar.</summary>
    public Task<Exception> Broke => _context.Renderer.UnhandledException;

    /// <summary>A page over this tab's storage, or a tab of its own.</summary>
    public TenantsHost(TabStorage? tab = null)
    {
        (_context, _handler) = AccountTestContext.New(Answer);
        _context.Services.AddSingleton<IJSRuntime>(tab ?? new TabStorage());
        _context.Services.AddSingleton(new SiteFrames(typeof(SiteLayout), typeof(SiteLayout)));
        _context.Services.AddSingleton(services => new AgentApi(
            new HttpClient(_handler) { BaseAddress = new Uri("http://localhost/") },
            services.GetRequiredService<ChatSettings>(), services.GetRequiredService<IAccountAccess>()));
    }

    /// <summary>What the page keeps of the browser's keys.</summary>
    public ChatSettings Settings => _context.Services.GetRequiredService<ChatSettings>();

    /// <summary>The page's store over the browser's storage.</summary>
    public ChatStore Store => _context.Services.GetRequiredService<ChatStore>();

    /// <summary>The page's own way to the API.</summary>
    public AgentApi Api => _context.Services.GetRequiredService<AgentApi>();

    public IAccountAccess Access => _context.Services.GetRequiredService<IAccountAccess>();

    public IAccountMenu Menu => _context.Services.GetRequiredService<IAccountMenu>();

    public AccountState State => _context.Services.GetRequiredService<AccountState>();

    /// <summary>The note the pages leave each other, in this page's tab.</summary>
    public TenantChangeNote Note => _context.Services.GetRequiredService<TenantChangeNote>();

    /// <summary>Each place the page went, newest first, and whether it was loaded fresh in this one's place.</summary>
    public IReadOnlyList<(string Uri, bool IsFreshInPlace)> Went =>
    [
        .. ((BunitNavigationManager)_context.Services.GetRequiredService<NavigationManager>()).History
        .Select(to => (to.Uri, to.Options is { ForceLoad: true, ReplaceHistoryEntry: true }))
    ];

    /// <summary>The account routes asked so far, in order.</summary>
    public IReadOnlyList<string> Asked =>
        [.. _handler.Requests.Select(request => new Uri(request.Url).AbsolutePath.TrimStart('/'))];

    /// <summary>Somebody signed in, in this tenant or in none, as an operator or not.</summary>
    public static (HttpStatusCode, string) Person(string id, string? tenant, string? operatorState = null)
    {
        string inTenant = tenant is null ? "null" : $"\"{tenant}\"";
        string runs = operatorState is null ? "null" : $"\"{operatorState}\"";
        return (HttpStatusCode.OK,
            $$"""{"userId":"{{id}}","tenantId":{{inTenant}},"email":"{{id}}@x.test","emailConfirmed":true,"logins":[],"hasPassword":true,"operator":{{runs}}}""");
    }

    /// <summary>These tenants, the first the one they are in.</summary>
    public static (HttpStatusCode, string) Own(params string[] names) => (HttpStatusCode.OK,
        $$"""{"tenants":[{{string.Join(',', names.Select((name, at) =>
            $$"""{"id":"{{name}}","name":"{{name}}","chosen":{{(at == 0 ? "true" : "false")}}}"""))}}]}""");

    /// <summary>Draws this page, or one part of a page, in this load.</summary>
    public IRenderedComponent<TComponent> Draw<TComponent>(
        Action<ComponentParameterCollectionBuilder<TComponent>>? parameters = null)
        where TComponent : IComponent => _context.Render(parameters);

    /// <summary>Puts this address in the browser, as a link to it does.</summary>
    public void GoTo(string address) => _context.Services.GetRequiredService<NavigationManager>().NavigateTo(address);

    /// <summary>Opens a page as the router does: inside the layout it names.</summary>
    public IRenderedComponent<RouteView> Open(Type page) => _context.Render<RouteView>(parameters => parameters
        .Add(view => view.RouteData, new RouteData(page, new Dictionary<string, object?>())));

    /// <summary>Puts this in the place of one of the page's services, before anything has asked for it.</summary>
    public void Use<TService>(TService instead) where TService : class => _context.Services.AddSingleton(instead);

    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        Keys.Add(request.Headers.TryGetValues("x-api-key", out var sent) ? sent.Single() : null);
        if (Instead?.Invoke(request) is { } instead) return instead;

        return request.RequestUri!.AbsolutePath switch
        {
            "/account/me" => AccountTestContext.Reply(Me.Status, Me.Json),
            "/account/tenants" => AccountTestContext.Reply(Tenants.Status, Tenants.Json),
            "/account/providers" => AccountTestContext.Reply(Accounts, """{"providers":[]}"""),
            "/account/passkeys" => AccountTestContext.Reply(HttpStatusCode.OK, """{"passkeys":[]}"""),
            "/account/manage/2fa" => AccountTestContext.Reply(HttpStatusCode.OK,
                """{"sharedKey":"ABCDEFGHIJKLMNOP","recoveryCodesLeft":0,"recoveryCodes":null,"isTwoFactorEnabled":false,"isMachineRemembered":false}"""),
            "/v1/sessions" => AccountTestContext.Reply(HttpStatusCode.OK, """{"session_id":"sess_1"}"""),
            { } path when path.StartsWith("/v1/admin/", StringComparison.Ordinal) => AccountTestContext.Reply(Admin),
            _ => AccountTestContext.Reply(HttpStatusCode.NoContent)
        };
    }

    public void Dispose() => _context.Dispose();

    /// <summary>A site's layout with nothing of its own, which asks the API nothing.</summary>
    private sealed class SiteLayout : LayoutComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Body);
    }
}
