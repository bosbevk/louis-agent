using LouisAgent.Api.Config;
using LouisAgent.Api.Endpoints.Admin;
using LouisAgent.Api.Evals.Config;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Evals.Runs;
using LouisAgent.Evals.Files;
using LouisAgent.Evals.Runs.Store;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using LouisAgent.Api.Evals.Conversations;

namespace LouisAgent.Api.Evals;

/// <summary>
/// How a site's API program takes the evals: their services beside the API's, and their routes on the API's group
/// behind the admin key. The host's eval files are read here, so a wrong one stops it at start-up.
/// </summary>
/// <remarks>
/// The evals ask the agent over HTTP at the program's own address, with the instance's key, as any app does, so the
/// engine and the API hold no eval code and the agent measured is the one visitors get.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
public static class EvalsStartup
{
    /// <summary>A criterion's flip, at its mark's own address; the turn and the criterion count from 1.</summary>
    private const string FlipRoute =
        "/evals/runs/{id}/{conversation}/{repeat:int}/{turn:int}/criteria/{criterion:int}/flip";

    /// <summary>
    /// The evals' services on the settings given: the host's eval files, the desk that runs one run at a time in the
    /// background, and the routes' handlers, with the judge's client and the model it resolved to, and the model
    /// settings the host was built on, whose profiles a run may name a pair of. A test gives its own client of the
    /// API; a program leaves it to the host.
    /// </summary>
    public static WebApplicationBuilder AddLouisAgentEvals(this WebApplicationBuilder builder, AgentHostContext host,
        IChatClient judgeModel, ResolvedModel judge, EvalsOptions options, LlmSettings llm,
        Func<IServiceProvider, HttpClient>? agentApi = null)
    {
        builder.Services.TryAddSingleton(host);
        builder.Services.TryAddSingleton(options);
        builder.Services.AddEvals(_ => judgeModel, _ => judge, _ => llm, agentApi);
        return builder;
    }

    /// <summary>
    /// The same services, from the host's context and the evals' settings in the container, read when a service first
    /// asks for them, as the builder registers them, with the host's profiles a run may name a pair of. The eval files
    /// are still read as the host starts, when its routes are mapped.
    /// </summary>
    public static IServiceCollection AddEvals(this IServiceCollection services,
        Func<IServiceProvider, IChatClient> judgeModel, Func<IServiceProvider, ResolvedModel> judge,
        Func<IServiceProvider, LlmSettings> llm, Func<IServiceProvider, HttpClient>? agentApi = null)
    {
        var api = agentApi ?? OwnApi;

        services.AddSingleton(provider =>
            EvalCatalog.Read(provider.GetRequiredService<AgentHostContext>().Engines.Catalog));
        services.AddSingleton<RunDesk>();
        services.AddHostedService(provider => provider.GetRequiredService<RunDesk>());
        services.AddSingleton(provider =>
        {
            var host = provider.GetRequiredService<AgentHostContext>();
            // A run that names no pair answers on the host's own model, as the host resolved it; one that names a pair
            // answers on the model of the profile that pair belongs to.
            var profiles = llm(provider).Profiles.ToDictionary(profile => profile.Key,
                profile => ResolvedModels.From(profile.Value));
            var models = new RunModels(ResolvedModels.From(host.Llm), judge(provider))
            {
                Pairs = host.Engines.Pairs,
                Profiles = profiles
            };
            // The site's budgets, when it takes them, are asked before each of the judge's requests too.
            var work = provider.GetRequiredService<EvalsOptions>().RunsFolder is { } folder
                ? new RunWork(new RunStore(folder), judgeModel(provider), models, () => api(provider),
                    ReplayStore.From(host.Agent), TimeProvider.System, provider.GetService<IBudgetCheck>())
                : null;
            return new EvalHandlers(provider.GetRequiredService<EvalCatalog>(), provider.GetRequiredService<RunDesk>(),
                work, host.Agent.KeepsRecordings, TimeProvider.System);
        });
        // A conversation's routes change a kept run through the same store the eval routes keep it in.
        services.AddSingleton(provider => new ConversationHandlers(provider.GetRequiredService<RunDesk>(),
            provider.GetRequiredService<EvalHandlers>().Work, provider.GetRequiredService<EvalCatalog>(),
            TimeProvider.System));
        return services;
    }

    /// <summary>
    /// The routes, on the API's group, behind the admin key: the evals and their runs, a run stopped or re-graded, a
    /// criterion's flip and its undo, and a conversation as a block for its eval file.
    /// </summary>
    public static IEndpointRouteBuilder MapLouisAgentEvals(this IEndpointRouteBuilder v1, string? adminKey)
    {
        var handlers = v1.ServiceProvider.GetRequiredService<EvalHandlers>();
        var admin = v1.MapAdminGroup(adminKey);
        admin.MapGet("/evals", handlers.List);
        admin.MapPost("/evals/{name}/runs", handlers.StartAsync);
        admin.MapGet("/evals/runs/{id}", handlers.Find);
        admin.MapDelete("/evals/runs/{id}", handlers.Stop);
        admin.MapGet("/evals/{name}/runs", handlers.RunsOf);
        admin.MapPost("/evals/runs/{id}/regrade", handlers.Regrade);
        var conversations = v1.ServiceProvider.GetRequiredService<ConversationHandlers>();
        admin.MapPut(FlipRoute, conversations.FlipAsync);
        admin.MapDelete(FlipRoute, conversations.UndoFlip);
        admin.MapGet("/evals/runs/{id}/{conversation}/as-file", conversations.AsFile);
        return v1;
    }

    /// <summary>
    /// The judge's client: the judge's profile and model, thinking as that profile says, recorded and replayed with the
    /// agent's answers, its cost on the host's own ledger and running total when the host keeps one, under the grading
    /// purpose the judge sets; a replayed answer is a known 0. Each request asks the site's budgets first.
    /// </summary>
    public static IChatClient JudgeClient(AgentHostContext host, LlmOptions llm, ILlmClientFactory clients)
    {
        // Every request the judge makes reasons at the profile's effort.
        var effort = llm.ResolveThinking();
        var thinking = new ChatClientBuilder(clients.Create(llm))
            .ConfigureOptions(request =>
                request.Reasoning = effort is null ? null : new ReasoningOptions { Effort = effort })
            .Build();
        // Its answers are kept in each play's trial and replayed from it, when the host keeps recordings.
        var client = ReplayStore.From(host.Agent) is { } recordings
            ? new JudgeReplay(thinking, recordings)
            : thinking;
        // The host's own ledger, never a second one, so the running total a run's budget reads counts the judge too.
        var recorded = host.Spending is { } ledger
            ? new UsageRecordingChatClient(client, ledger, llm.Model, clients.CreateUsageMapper(llm))
            : client;
        return new BudgetCheckingChatClient(recorded);
    }

    /// <summary>
    /// A client of the program's own API, at its own address, with the API's own key, waiting as long as the evals'
    /// turn time.
    /// </summary>
    internal static HttpClient OwnApi(IServiceProvider provider)
    {
        var http = new HttpClient
        {
            BaseAddress = OwnAddress(provider.GetRequiredService<IServer>()),
            Timeout = provider.GetRequiredService<EvalsOptions>().TurnTime
        };
        if (provider.GetRequiredService<ApiSettings>().ApiKey is { } key)
            http.DefaultRequestHeaders.Add("x-api-key", key);
        return http;
    }

    /// <summary>
    /// The program's own address on this machine: the port it listens on, at the loopback address, since it may listen
    /// on every address (<c>http://+:8080</c>), which is no address to call.
    /// </summary>
    private static Uri OwnAddress(IServer server)
    {
        var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
        string listening = addresses.FirstOrDefault(address => address.StartsWith("http://", StringComparison.Ordinal))
                           ?? addresses.First();
        string scheme = listening[..listening.IndexOf("://", StringComparison.Ordinal)];
        string port = listening[(listening.LastIndexOf(':') + 1)..].TrimEnd('/');
        return new Uri($"{scheme}://127.0.0.1:{port}/");
    }
}
