using System.Diagnostics;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.AI;

namespace LouisAgent.Packs.Shell.IntegrationTests.Stopping;

/// <summary>
/// A tool call running on its own thread, made through the function the engine makes of a tool, so a test can stop it
/// the way a host does.
/// </summary>
internal sealed class StartedCall : IDisposable
{
    /// <summary>How long a call may still take once its token is cancelled or its time is up.</summary>
    public static readonly TimeSpan StopLimit = TimeSpan.FromSeconds(10);

    private readonly CancellationTokenSource _stop = new();
    private readonly Task<string> _answer;

    /// <summary>Calls the function with these arguments, on a thread of its own.</summary>
    public StartedCall(AIFunction function, AIFunctionArguments arguments) =>
        _answer = Task.Run(async () => $"{await function.InvokeAsync(arguments, _stop.Token)}");

    /// <summary>The function the engine makes of this tool.</summary>
    public static AIFunction FunctionOf(object tools, string tool) =>
        AgentCatalog.FunctionOf(tools.GetType().GetMethod(tool)!, _ => tools);

    /// <summary>The function with the engine's audit around it, its lines kept in this sink.</summary>
    public static AIFunction Audited(AIFunction function, IAuditSink sink) => (AIFunction)AuditedTool.Around(function,
        sink, AuditHashKey.Process, new HostLimits(), TimeProvider.System);

    /// <summary>
    /// What the call is waited on to do while it runs. The test fails with the call's own answer when it ends first,
    /// and when the limit passes.
    /// </summary>
    public async Task<T> WaitWhileRunningAsync<T>(Func<CancellationToken, Task<T>> waitFor, TimeSpan limit)
    {
        using var over = new CancellationTokenSource(limit);
        Task<T> came = waitFor(over.Token);
        await Task.WhenAny(came, _answer);

        // Ends the wait when it is still pending, and changes nothing once what was waited for came.
        await over.CancelAsync();
        try
        {
            return await came;
        }
        catch (OperationCanceledException)
        {
            string why = _answer.IsCompleted
                ? $"the call ended first: {await _answer}"
                : $"what the call was waited on for didn't come within {limit.TotalSeconds:0} s";
            throw new AssertionException(why);
        }
    }

    /// <summary>Stops the call, and checks that it ends as stopped, in time.</summary>
    public async Task AssertStopsAsync()
    {
        await _stop.CancelAsync();
        await AssertEndsInTimeAsync();
        Assert.That(async () => await _answer, Throws.InstanceOf<OperationCanceledException>());
    }

    /// <summary>What the call answered, once it is checked that it did so in time.</summary>
    public async Task<string> AnswerInTimeAsync()
    {
        await AssertEndsInTimeAsync();
        return await _answer;
    }

    /// <summary>Lets go of the token's source.</summary>
    public void Dispose() => _stop.Dispose();

    /// <summary>Checks that the call ends within the limit from now, and writes how long it took.</summary>
    private async Task AssertEndsInTimeAsync()
    {
        var watch = Stopwatch.StartNew();
        await Task.WhenAny(_answer, Task.Delay(StopLimit));
        Assert.That(_answer.IsCompleted, Is.True, $"still running after {StopLimit.TotalSeconds:0} s");
        await TestContext.Out.WriteLineAsync($"ended after {watch.Elapsed.TotalSeconds:0.0} s");
    }
}
