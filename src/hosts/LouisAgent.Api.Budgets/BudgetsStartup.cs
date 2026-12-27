using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Api.Budgets.Asks;
using LouisAgent.Api.Budgets.Asks.Mongo;
using LouisAgent.Api.Budgets.Check;
using LouisAgent.Api.Budgets.Messages;
using LouisAgent.Api.Budgets.Store;
using LouisAgent.Api.Budgets.Store.Mongo;
using LouisAgent.Api.Endpoints.Admin;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions.Facts;
using LouisAgent.Api.Sessions.Store.Mongo;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Usage.Budgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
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
    /// The budgets' services: the budgets' store and the chats' asks' store, MongoDB when the API registered a
    /// database; the check every turn asks before each model request, over the host's running total and the asks; and
    /// the routes' handlers.
    /// </summary>
    public static WebApplicationBuilder AddLouisAgentBudgets(this WebApplicationBuilder builder, AgentHostContext host)
    {
        builder.Services.TryAddSingleton(host);
        builder.Services.AddBudgets();
        return builder;
    }

    /// <summary>
    /// The same services, from the host's context in the container, read when a service first asks for it, as the
    /// builder registers it.
    /// </summary>
    public static IServiceCollection AddBudgets(this IServiceCollection services)
    {
        // Kept where the chats are: the database the API's settings name, memory when they keep chats there.
        services.AddSingleton(provider => StoreFor(provider.GetRequiredService<SessionDatabase>().Database));
        services.AddSingleton(provider => AskStoreFor(provider.GetRequiredService<SessionDatabase>().Database));
        services.AddSingleton(provider => new BudgetCheck(provider.GetRequiredService<IBudgetStore>(),
            provider.GetRequiredService<AgentHostContext>().Spending, TimeProvider.System,
            provider.GetRequiredService<IBudgetAskStore>()));
        // The engine asks the same check, through its own seam, so a turn obeys what the admin just saved.
        services.AddSingleton<IBudgetCheck>(provider => provider.GetRequiredService<BudgetCheck>());
        services.AddSingleton(provider => new BudgetHandlers(provider.GetRequiredService<IBudgetStore>(),
            provider.GetRequiredService<BudgetCheck>(), LedgerOf(provider.GetRequiredService<AgentHostContext>()),
            provider.GetRequiredService<OpenDoor>(), provider.GetRequiredService<IChatFacts>(), TimeProvider.System));
        // A chat's ask routes learn of the chat through the API's one public seam for it.
        services.AddSingleton(provider => new BudgetAskHandlers(provider.GetRequiredService<BudgetCheck>(),
            provider.GetRequiredService<IBudgetAskStore>(), provider.GetRequiredService<IChatFacts>(),
            TimeProvider.System));
        services.AddSingleton(provider => new BudgetAskAdminHandlers(
            provider.GetRequiredService<BudgetCheck>(), provider.GetRequiredService<IBudgetAskStore>(),
            provider.GetRequiredService<IChatFacts>()));
        return services;
    }

    /// <summary>The ledger's folder, where the host writes it; a host that keeps none reads an empty month.</summary>
    private static string? LedgerOf(AgentHostContext host) => host.Agent.UsageLedger ? host.Agent.LogDirectory : null;

    /// <summary>
    /// The chats' asks' store for the database the chats are kept in: MongoDB's <c>budget_asks</c> when there is
    /// one, memory otherwise, as the budgets'.
    /// </summary>
    internal static IBudgetAskStore AskStoreFor(IMongoDatabase? database) =>
        database is null ? new InMemoryBudgetAskStore() : new MongoBudgetAskStore(database);

    /// <summary>
    /// Warns once in the log, as the host starts, when it keeps no ledger: nothing spent is counted, so its budgets
    /// stop nothing, as the budgets page also says.
    /// </summary>
    internal static void SayWhenNothingIsCounted(IServiceProvider services)
    {
        if (services.GetRequiredService<BudgetCheck>().Counted) return;

        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(BudgetsStartup));
        log.LogWarning("{Warning}", MessageText.Format(BudgetMessage.NoLedgerNothingStops));
    }

    /// <summary>The store for the database the chats are kept in: MongoDB when there is one, else memory.</summary>
    internal static IBudgetStore StoreFor(IMongoDatabase? database) =>
        database is null ? new InMemoryBudgetStore() : new MongoBudgetStore(database);

    /// <summary>
    /// The routes, on the API's group: behind the admin key, the budgets, one at its own address, and the asks
    /// waiting for the owner, each approved or refused at its chat's and budget's address; beside a session's
    /// own, a visitor's day, and the chat's ask, where it stands and going on, which the open door
    /// passes as it passes every call of a session it opened.
    /// </summary>
    public static IEndpointRouteBuilder MapLouisAgentBudgets(this IEndpointRouteBuilder v1, string? adminKey)
    {
        SayWhenNothingIsCounted(v1.ServiceProvider);
        var handlers = v1.ServiceProvider.GetRequiredService<BudgetHandlers>();
        var asks = v1.ServiceProvider.GetRequiredService<BudgetAskHandlers>();
        // Called by whoever may call the chat itself.
        const RouteCallers chat = RouteCallers.Member | RouteCallers.Key;
        v1.MapGet("/sessions/{id}/budget", handlers.VisitorDayAsync).WithCallers(chat);
        v1.MapGet("/sessions/{id}/budget/ask", asks.StateAsync).WithCallers(chat);
        v1.MapPost("/sessions/{id}/budget/ask/go-on", asks.GoOnAsync).WithCallers(chat);
        var admin = v1.MapAdminGroup(adminKey);
        admin.MapGet("/budgets", handlers.ListAsync);
        admin.MapPut("/budgets/{id}", handlers.PutAsync);
        admin.MapDelete("/budgets/{id}", handlers.DeleteAsync);
        var answers = v1.ServiceProvider.GetRequiredService<BudgetAskAdminHandlers>();
        admin.MapGet("/budgets/asks", answers.WaitingAsync);
        admin.MapPost("/budgets/asks/{session}/{budget}/approve", answers.ApproveAsync);
        admin.MapPost("/budgets/asks/{session}/{budget}/refuse", answers.RefuseAsync);
        return v1;
    }
}
