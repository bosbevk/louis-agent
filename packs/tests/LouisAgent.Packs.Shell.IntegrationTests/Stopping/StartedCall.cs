using System.Diagnostics;
using LouisAgent.Core.Agent.Catalog;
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
