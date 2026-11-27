using LouisAgent.Api.Budgets.Store;
using LouisAgent.Api.Budgets.Store.Mongo;
using LouisAgent.Api.Endpoints.Admin;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace LouisAgent.Api.Budgets;

/// <summary>
/// How a site's API program takes the budgets: their store and handlers beside the API's services, and their routes on
/// the API's group behind the admin key, as the evals' are. A site that maps no budget routes runs none.
/// </summary>
/// <remarks>
/// The store follows the sessions': MongoDB when the API keeps its chats there (it registers the database), so both
/// live in one database on one setting, Azure's DocumentDB on Azure; in memory otherwise.
/// </remarks>
public static class BudgetsStartup
{
    /// <summary>
    /// The budgets' services: the store, MongoDB when the API registered a database, and the routes' handlers.
    /// </summary>
    public static WebApplicationBuilder AddLouisAgentBudgets(this WebApplicationBuilder builder, AgentHostContext host)
    {
        builder.Services.AddSingleton(provider => StoreFor(provider.GetService<IMongoDatabase>()));
        // The ledger is read where the host writes it; a host that keeps none reads an empty month.
        string? ledger = host.Agent.UsageLedger ? host.Agent.LogDirectory : null;
        builder.Services.AddSingleton(provider => new BudgetHandlers(provider.GetRequiredService<IBudgetStore>(),
            ledger, provider.GetRequiredService<OpenDoor>().Options, TimeProvider.System));
        return builder;
    }

    /// <summary>The store for the database the API registered: MongoDB when there is one, memory otherwise.</summary>
    internal static IBudgetStore StoreFor(IMongoDatabase? database) =>
        database is null ? new InMemoryBudgetStore() : new MongoBudgetStore(database);

    /// <summary>
    /// The routes, on the API's group, behind the admin key: the budgets, and one at its own address.
    /// </summary>
    public static IEndpointRouteBuilder MapLouisAgentBudgets(this IEndpointRouteBuilder v1, string? adminKey)
    {
        var handlers = v1.ServiceProvider.GetRequiredService<BudgetHandlers>();
        var admin = v1.MapAdminGroup(adminKey);
        admin.MapGet("/budgets", handlers.ListAsync);
        admin.MapPut("/budgets/{id}", handlers.PutAsync);
        admin.MapDelete("/budgets/{id}", handlers.DeleteAsync);
        return v1;
    }
}
