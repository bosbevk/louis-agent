using Microsoft.AspNetCore.Http;

namespace LouisAgent.Core.Mcp.Tests.Servers;

/// <summary>
/// Holds the requests a test names at a made-up server until the test lets them go, and says when the first one came.
/// </summary>
internal sealed class HeldRequests(Func<HttpContext, bool> isHeld)
{
    /// <summary>How long a signal may take before a test fails, so a broken one never hangs.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly TaskCompletionSource _came = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _letGo = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Ends when the first request it holds has reached the server.</summary>
    public Task Came => _came.Task.WaitAsync(Patience);

    /// <summary>Holds the requests that ask for this over MCP, as <c>tools/list</c>.</summary>
    public static HeldRequests Asking(string asks) => new(context => MadeUpServer.AsksOf(context) == asks);

    /// <summary>Lets every request go on to the server, the held ones and the ones still to come.</summary>
    public void LetGo() => _letGo.TrySetResult();

    /// <summary>Holds a request if it is one of them; a caller that gives up ends the hold.</summary>
    public async Task StepInAsync(HttpContext context, RequestDelegate next)
    {
        if (isHeld(context))
        {
            _came.TrySetResult();
            await _letGo.Task.WaitAsync(context.RequestAborted);
        }

        await next(context);
    }
}
