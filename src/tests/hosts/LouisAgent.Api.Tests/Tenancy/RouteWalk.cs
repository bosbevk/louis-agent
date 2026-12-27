using System.Net;
using System.Security.Claims;
using System.Text;
using LouisAgent.Api.Budgets;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Evals;
using LouisAgent.Api.Evals.Config;
using LouisAgent.Api.Testing.Routes;
using LouisAgent.Core.Config;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Evals.Runs;
using LouisAgent.Testing.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Api.Tests.Tenancy;

/// <summary>
/// A walk over every route a host with accounts has, the evals' and the budgets' among them, each called by one caller
/// after another. A route that lets its caller in does no work: the walk answers in its place.
/// </summary>
internal sealed class RouteWalk : IAsyncDisposable
{
    public const string Key = "walk-key";

    /// <summary>What a walk says of a caller who was let in, told to sign in, or told of no such route.</summary>
    public const string In = "in";
    public const string SignIn = "401";
    public const string NotThere = "404";

    /// <summary>The header that says who is signed in, and the one of a call that was let in.</summary>
    private const string PersonHeader = "x-test-person";
    private const string LetInHeader = "x-test-let-in";

    /// <summary>One caller: who is signed in on the web's own call, the address, and whether the key came.</summary>
    public sealed record Caller(string? Person, string Address, bool WithKey = false);

    private readonly WebApplication _app;
    private readonly HttpClient _client;

    private RouteWalk(WebApplication app)
    {
        _app = app;
        _client = app.GetTestClient();
    }

    /// <summary>Every route of the host, in the order it has them.</summary>
    public IReadOnlyList<RouteEndpoint> Routes => ApiTestHost.ListRoutes(_app);

    /// <summary>
    /// Starts the host, with routes of the test's own beside the framework's, and its log kept when the test reads it.
    /// </summary>
    public static async Task<RouteWalk> StartAsync(Action<IEndpointRouteBuilder>? routes = null, KeptLog? log = null)
    {
        const string adminKey = "walk-admin-key";
        var app = ApiTestHost.Build(Key, adminKey: adminKey,
            services: (builder, host) =>
            {
                if (log is not null) builder.Logging.AddProvider(log);
                PlayedTenants.AddTo(builder.Services);
                builder.AddLouisAgentEvals(host, new FakeChatClient(), ResolvedModels.From(host.Llm),
                    new EvalsOptions(), new LlmSettings());
                builder.AddLouisAgentBudgets(host);
            },
            beforeTheGate: app =>
            {
                app.Use(PlayThePerson);
                app.Use(AnswerInTheRoutesPlace);
            },
            routes: api =>
            {
                api.MapLouisAgentEvals(adminKey).MapLouisAgentBudgets(adminKey);
                routes?.Invoke(api);
            });
        await app.StartAsync();
        return new RouteWalk(app);
    }

    /// <summary>What a route answers a caller, its own parameters filled with a made-up name.</summary>
    public async Task<string> CallAsync(RouteEndpoint route, Caller caller)
    {
        string path = RouteCall.PathOf(route);
        using var request = new HttpRequestMessage(RouteCall.MethodOf(route), $"http://{caller.Address}{path}");
        if (caller.Person is not null)
        {
            request.Headers.Add(PersonHeader, caller.Person);
            request.Headers.Add(HostAuth.RequestedWithHeader, HostAuth.RequestedWithWeb);
        }

        if (caller.WithKey) request.Headers.Add("x-api-key", Key);
        if (request.Method != HttpMethod.Get)
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        using var response = await _client.SendAsync(request);
        if (response.Headers.Contains(LetInHeader)) return In;
        if (response.StatusCode == HttpStatusCode.Unauthorized) return SignIn;
        return await RouteCall.IsNoRouteAsync(response, path) ? NotThere : In;
    }

    /// <summary>Puts the person the call names on it, as the accounts' middleware does.</summary>
    private static Task PlayThePerson(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Headers[PersonHeader].FirstOrDefault() is { } person)
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, person)],
                "cookie"));
        return next(context);
    }

    /// <summary>
    /// Puts an answer in the place of the route's work, with the route's own marks, so the gate decides as it would.
    /// The admin's routes keep theirs, since their door is part of it.
    /// </summary>
    private static Task AnswerInTheRoutesPlace(HttpContext context, RequestDelegate next)
    {
        if (context.GetEndpoint() is RouteEndpoint route &&
            RouteAccessExtensions.AccessOf(route) != RouteAccess.AdminKey)
            context.SetEndpoint(new RouteEndpoint(LetIn, route.RoutePattern, route.Order, route.Metadata,
                route.DisplayName));
        return next(context);
    }

    /// <summary>Says that the call came through.</summary>
    private static Task LetIn(HttpContext context)
    {
        context.Response.Headers[LetInHeader] = "yes";
        return Task.CompletedTask;
    }

    /// <summary>Stops the host.</summary>
    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }
}
