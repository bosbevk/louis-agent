using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Core.Telemetry;

/// <summary>The OpenTelemetry tracer and sink as a part of the host (F140.1): <c>agent.Telemetry()</c>.</summary>
public static class TelemetryPart
{
    /// <summary>Names the OTLP telemetry.</summary>
    public static LouisAgentBuilder Telemetry(this LouisAgentBuilder agent) => agent.Telemetry(OtlpTelemetry.Instance);
}
