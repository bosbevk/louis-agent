using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Core.Telemetry.Tests;

/// <summary>F140.1, step 5: <c>Telemetry()</c> names the OpenTelemetry tracer and sink on the builder.</summary>
public class TelemetryPartTests
{
    /// <summary>The builder's services hold the OTLP telemetry.</summary>
    [Test]
    public void Telemetry_IsTheOneTheServicesHold() =>
        Assert.That(new LouisAgentBuilder().Telemetry().BuildServices().Telemetry, Is.SameAs(OtlpTelemetry.Instance));
}
