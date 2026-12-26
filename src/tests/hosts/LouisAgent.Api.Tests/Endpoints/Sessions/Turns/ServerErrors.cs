using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Endpoints.Sessions.Turns;

/// <summary>A turn that breaks after it began and before it streams, and the 500 a real server answers it with.</summary>
internal static class ServerErrors
{
    /// <summary>Answers what a route throws with a 500; the test server hands it to the caller instead.</summary>
    public static void AnswerAThrow(IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (Exception) when (!context.Response.HasStarted)
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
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
