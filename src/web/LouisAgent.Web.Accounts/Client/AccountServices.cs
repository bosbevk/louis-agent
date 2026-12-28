using LouisAgent.Web.Access;
using LouisAgent.Web.Accounts.Access;
using LouisAgent.Web.Accounts.Client.Menu;
using LouisAgent.Web.Accounts.Client.Tenants;
using LouisAgent.Web.Accounts.Text;
using LouisAgent.Web.Components.Chat.Header.Menu;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Web.Accounts.Client;

/// <summary>
/// What a site's program registers for accounts: the client, the state, Blazor's view of it, and the pages' words in
/// English unless the site registered its own first.
/// </summary>
public static class AccountServices
{
    /// <summary>One call in a site's <c>Program.cs</c>, after its <c>HttpClient</c> and its own <see cref="AccountText"/>.</summary>
    public static IServiceCollection AddLouisAgentAccounts(this IServiceCollection services)
    {
        services.AddScoped<AccountApi>();
        services.AddScoped<AccountState>();
        services.AddScoped<AuthenticationStateProvider, CookieAuthenticationStateProvider>();
        // The chat's menu asks this seam who's here (CL30); without it the menu draws the guest's.
        services.AddScoped<IAccountMenu, AccountMenu>();
        services.AddScoped<OwnTenants>();
        services.AddScoped<TenantChangeNote>();
        // The web's calls and views ask this one what the person may do; without it they get a site's without accounts.
        services.AddScoped<IAccountAccess, AccountAccess>();
        services.AddAuthorizationCore();
        services.TryAddSingleton(new AccountText());
        return services;
    }
}
