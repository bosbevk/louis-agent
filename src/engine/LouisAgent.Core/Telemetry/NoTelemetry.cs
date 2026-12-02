using LouisAgent.Core.Config.Limits;
using Serilog;

namespace LouisAgent.Core.Telemetry;

/// <summary>
/// A host with no telemetry library: nothing listens to the spans, no sink is added, and a crash is still logged
/// once by <see cref="LastChance"/>, collector or not.
/// </summary>
/// <remarks>
/// Null Object: <c>AgentHost</c> holds one of these when a host hands it no telemetry, and asks it the same
/// questions, so there is no "if there is a tracer" branch in the bootstrap.
/// </remarks>
public sealed class NoTelemetry : IHostTelemetry
{
    /// <summary>The one instance: it holds nothing of its own.</summary>
    public static readonly NoTelemetry Instance = new();

    /// <summary>Only the one instance is made.</summary>
    private NoTelemetry()
    {
    }

    /// <summary>No sink: the log lines stay on the console and in the file.</summary>
    public void AddSinks(LoggerConfiguration logging)
    {
    }

    /// <summary>The crash handler goes in, as with a tracer; the handle has nothing to stop or flush.</summary>
    public IDisposable Start(HostLimits limits)
    {
        LastChance.Install(this);
        return Nothing.Instance;
    }

    /// <summary>Nothing is held, so nothing is sent.</summary>
    public void Flush()
    {
    }

    /// <summary>A handle that owns nothing.</summary>
    private sealed class Nothing : IDisposable
    {
        /// <summary>The one handle: it holds nothing.</summary>
        public static readonly Nothing Instance = new();

        /// <summary>Nothing to stop.</summary>
        public void Dispose()
        {
        }
    }
}
