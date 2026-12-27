using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Endpoints.Sessions.Turns;

/// <summary>A turn that breaks after it began and before it streams, and the 500 a real server answers it with.</summary>
internal static class ServerErrors
{
    /// <summary>
    /// Answers what a route throws with a 500, which the test server would hand to the caller instead. With a task, the
    /// caller has the 500 at once, while the server isn't finished with the request until the task is done.
    /// </summary>
    public static void AnswerAThrow(IApplicationBuilder app, Task? finished) =>
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (Exception) when (!context.Response.HasStarted)
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                // Runs once the caller has the 500, before everything the route hung on the response: ASP.NET Core
                // takes the last one hung first.
                context.Response.OnCompleted(() => finished ?? Task.CompletedTask);
            }
        });

    /// <summary>Breaks the turn of this number, counted over the host, as it asks for the site's budgets.</summary>
    public static void BreakTurn(IServiceCollection services, int number)
    {
        int turn = 0;
        services.AddTransient<IBudgetCheck>(_ =>
            ++turn == number ? throw new InvalidOperationException("the budgets broke") : new LetsAllGo());
    }

    /// <summary>Budgets that let every request go.</summary>
    private sealed class LetsAllGo : IBudgetCheck
    {
        /// <summary>The request may go, with no warning.</summary>
        public ValueTask<BudgetVerdict> BeforeAsync(UsageScope scope, CancellationToken cancellationToken) =>
            ValueTask.FromResult(BudgetVerdict.Go);
    }
}
