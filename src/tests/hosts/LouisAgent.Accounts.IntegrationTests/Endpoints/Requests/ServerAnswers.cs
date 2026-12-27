using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.Requests;

/// <summary>
/// Makes the test server answer a request whose handler throws with a 500, as a real server does, where it would
/// throw the error at the test instead. For a test that reads the status.
/// </summary>
internal static class ServerAnswers
{
    /// <summary>Puts it before the routes; the body names the error, for whoever reads a failed test.</summary>
    public static void Map(WebApplication app) => app.Use(async (HttpContext context, RequestDelegate next) =>
    {
        try
        {
            await next(context);
        }
        catch (Exception error) when (!context.Response.HasStarted)
        {
            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsync($"{error.GetType().Name}: {error.GetBaseException().Message}");
        }
    });
}
