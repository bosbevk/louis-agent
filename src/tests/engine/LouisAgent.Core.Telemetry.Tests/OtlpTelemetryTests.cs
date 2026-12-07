using System.Diagnostics;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Testing.Otlp;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Telemetry.Tests;

/// <summary>
/// With an OTLP endpoint set the standard way, a process's spans leave it for that collector (ADR 0064):
/// every model request Microsoft.Extensions.AI traces, and anything opened on our own source, named for the host,
/// with the environment's service name winning over ours. Started once per process; with no endpoint, nothing
/// listens, so a host with no collector pays nothing for its spans.
/// </summary>
/// <remarks>
/// Not parallel: the <c>OTEL_*</c> variables and the tracer belong to the whole process. Each test sets the variables
/// and starts the tracer; the tear-down disposes it and clears them, so the next test starts fresh.
/// </remarks>
[NonParallelizable]
public class OtlpTelemetryTests
{
    /// <summary>Where the exporter sends, the standard way.</summary>
    private const string EndpointVariable = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>How it sends: HTTP with protobuf, which a plain listener can take.</summary>
    private const string ProtocolVariable = "OTEL_EXPORTER_OTLP_PROTOCOL";

    /// <summary>The service name the environment gives, which wins over ours.</summary>
    private const string ServiceVariable = "OTEL_SERVICE_NAME";

    /// <summary>The operation tag every GenAI span carries (<c>chat</c> for a model request).</summary>
    private const string Operation = "gen_ai.operation.name";

    /// <summary>The source Microsoft.Extensions.AI traces model requests and tool calls on.</summary>
    private const string ModelSource = "Experimental.Microsoft.Extensions.AI";

    /// <summary>The source .NET's <see cref="HttpClient"/> traces its calls on.</summary>
    private const string HttpSource = "System.Net.Http";

    /// <summary>The collector the exporter sends to.</summary>
    private OtlpReceiver _receiver = null!;

    /// <summary>The tracer the test started, disposed after it.</summary>
    private IDisposable? _telemetry;

    /// <summary>A fresh collector, and the exporter pointed at it over HTTP.</summary>
    [SetUp]
    public void SetUp()
    {
        _receiver = new OtlpReceiver();
        Environment.SetEnvironmentVariable(EndpointVariable, _receiver.Endpoint);
        Environment.SetEnvironmentVariable(ProtocolVariable, "http/protobuf");
    }

    /// <summary>The tracer disposed and the variables cleared, so the next test starts from nothing.</summary>
    [TearDown]
    public void TearDown()
    {
        _telemetry?.Dispose();
        Environment.SetEnvironmentVariable(EndpointVariable, null);
        Environment.SetEnvironmentVariable(ProtocolVariable, null);
        Environment.SetEnvironmentVariable(ServiceVariable, null);
        _receiver.Dispose();
    }

    /// <summary>A model request in a turn reaches the collector as a span, named for the host.</summary>
    [Test]
    public async Task AModelRequest_ReachesTheCollector_AsASpan()
    {
        _telemetry = OtlpTelemetry.Instance.Start(new HostLimits());

        await RunOneTurnAsync();
        OtlpTelemetry.Instance.Flush();

        Assert.That(await _receiver.EventuallyHoldsAsync(Operation), Is.True, "no span reached the collector");
        Assert.That(_receiver.Received.Select(r => r.Path), Does.Contain("/v1/traces"));
        Assert.That(_receiver.Holds("service.name"), Is.True);
        Assert.That(_receiver.Holds(AgentLogging.ServiceName), Is.True, "the default service name");
    }

    /// <summary><c>OTEL_SERVICE_NAME</c> names the service instead of ours: the environment comes after us.</summary>
    [Test]
    public async Task TheEnvironmentsServiceName_Wins()
    {
        Environment.SetEnvironmentVariable(ServiceVariable, "my-host");
        _telemetry = OtlpTelemetry.Instance.Start(new HostLimits());

        await RunOneTurnAsync();
        OtlpTelemetry.Instance.Flush();

        Assert.That(await _receiver.EventuallyHoldsAsync("my-host"), Is.True);
    }

    /// <summary>The tracer is the process's one: a second start hands back the same handle.</summary>
    [Test]
    public void ASecondStart_GivesTheSameHandle()
    {
        _telemetry = OtlpTelemetry.Instance.Start(new HostLimits());

        Assert.That(OtlpTelemetry.Instance.Start(new HostLimits()), Is.SameAs(_telemetry));
    }

    /// <summary>A flush waits as long as the host's limit says: seven seconds set, three by today's default.</summary>
    [Test]
    public void AFlush_WaitsTheHostsLimit()
    {
        var sevenSeconds = new HostLimits { TelemetryFlushWait = TimeSpan.FromSeconds(7) };
        _telemetry = OtlpTelemetry.Instance.Start(sevenSeconds);
        TimeSpan? given = OtlpTelemetry.Instance.StartedFlushWait;
        _telemetry.Dispose();
        _telemetry = OtlpTelemetry.Instance.Start(new HostLimits());

        Assert.That((given, OtlpTelemetry.Instance.StartedFlushWait),
            Is.EqualTo(((TimeSpan?)TimeSpan.FromSeconds(7), (TimeSpan?)TimeSpan.FromSeconds(3))));
    }

    /// <summary>With no endpoint, nothing listens to the spans and nothing is sent.</summary>
    [Test]
    public async Task NoEndpoint_ListensToNothing_AndSendsNothing()
    {
        Environment.SetEnvironmentVariable(EndpointVariable, null);
        _telemetry = OtlpTelemetry.Instance.Start(new HostLimits());

        await RunOneTurnAsync();
        OtlpTelemetry.Instance.Flush();
        await Task.Delay(200);

        using var model = new ActivitySource(ModelSource);
        Assert.That(model.HasListeners(), Is.False, "a host with no collector pays for its spans");
        Assert.That(_receiver.Received, Is.Empty);
    }

    /// <summary>A span on our own source reaches the collector too: step 3's turn span opens there.</summary>
    [Test]
    public async Task OurSource_IsListenedTo()
    {
        _telemetry = OtlpTelemetry.Instance.Start(new HostLimits());

        using (TurnSpans.Source.StartActivity("our-own-span"))
        {
        }

        OtlpTelemetry.Instance.Flush();

        Assert.That(await _receiver.EventuallyHoldsAsync("our-own-span"), Is.True);
    }

    /// <summary>
    /// A call to the collector itself is no span of ours: the log sink sends its batches on its own
    /// client, and without the filter every batch of log lines would be a span. Any other call stays.
    /// </summary>
    [Test]
    public async Task ACallToTheCollector_IsLeftOut_AnyOtherStays()
    {
        _telemetry = OtlpTelemetry.Instance.Start(new HostLimits());

        // Two calls as HttpClient's source reports them: one to the collector, as the log sink makes, one elsewhere.
        using (var http = new ActivitySource(HttpSource))
        {
            using (var own = http.StartActivity("collector-call"))
                own?.SetTag("url.full", $"{_receiver.Endpoint}/v1/logs");
            using (var other = http.StartActivity("other-call"))
                other?.SetTag("url.full", "http://example.test/other");
        }

        OtlpTelemetry.Instance.Flush();

        Assert.That(await _receiver.EventuallyHoldsAsync("other-call"), Is.True, "another call is still a span");
        Assert.That(_receiver.Holds("collector-call"), Is.False, "the collector's own traffic became a span");
    }

    /// <summary>One turn with one model request, as <c>ChatPipelineTests</c> runs it, on a fake model.</summary>
    private static async Task RunOneTurnAsync()
    {
        var client = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Hallo")));
        var engine = AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), client,
                TestPaths.Agent(), new EngineLimits())
            .WithToolsets(TestPaths.Toolsets(TestPaths.Agent(), [TestToolset.Files.Wire()]))
            .WithUsage(new ListUsageSink()).WithAudit(InMemoryAuditSink.Shared).Build();

        using (UsageScope.Begin())
            await engine.ProcessPromptAsync(engine.StartConversation(), "Hallo?");
    }
}
