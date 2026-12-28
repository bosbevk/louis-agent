using System.Net;
using Bunit.TestDoubles;
using LouisAgent.Web.Access;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Client.Tenants;
using LouisAgent.Web.Accounts.Tests.Components;
using LouisAgent.Web.Components.Chat.Header.Menu;
using Microsoft.AspNetCore.Components;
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
    public HttpStatusCode Accounts { get; init; } = HttpStatusCode.OK;

    /// <summary>A page over this tab's storage, or a tab of its own.</summary>
    public TenantsHost(TabStorage? tab = null)
    {
        (_context, _handler) = AccountTestContext.New(Answer);
        _context.Services.AddSingleton<IJSRuntime>(tab ?? new TabStorage());
    }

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

    private HttpResponseMessage Answer(HttpRequestMessage request) => request.RequestUri!.AbsolutePath switch
    {
        "/account/me" => AccountTestContext.Reply(Me.Status, Me.Json),
        "/account/tenants" => AccountTestContext.Reply(Tenants.Status, Tenants.Json),
        "/account/providers" => AccountTestContext.Reply(Accounts, """{"providers":[]}"""),
        _ => AccountTestContext.Reply(HttpStatusCode.NoContent)
    };

    public void Dispose() => _context.Dispose();
}
