using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Testing.Audit;

namespace LouisAgent.Api.Evals.Tests.Audit;

/// <summary>
/// The record of a run an eval's routes play: the runner reaches the agent over the API with the API's own key, so
/// every line of a run's turns names that shared key by the setting it is read from. A run's runner never answers a
/// request for approval, so no ask is proved here.
/// </summary>
public class EvalRunsAuditCoverageTests : HostAuditContract
{
    /// <summary>The API's key, which the run's client sends with every request.</summary>
    private const string Key = "evals-coverage-key";

    /// <summary>This fixture's own record.</summary>
    private readonly InMemoryAuditSink _sink = new();

    /// <summary>The desk's tool the model calls in the run now playing.</summary>
    private string _tool = Read;

    /// <summary>The evals host a test plays its runs on, started at the first run.</summary>
    private EvalsTestHost? _host;

    /// <inheritdoc />
    protected override IReadOnlyList<AuditEvent> Lines => [.. _sink.Records, .. _sink.Decisions];

    /// <inheritdoc />
    protected override AuditPrincipal ExpectedPrincipal { get; } = new(PrincipalKind.SharedKey, "Api:ApiKey");

    /// <inheritdoc />
    protected override AuditAuthority ExpectedAuthority { get; } =
        AuditAuthority.OfPolicy(nameof(AskBeforeDestructive));

    /// <inheritdoc />
    protected override Task CallAReadAsync() => PlayARunCallingAsync(Read);

    /// <inheritdoc />
    protected override Task CallAQuietEffectAsync() => PlayARunCallingAsync(QuietEffect);

    /// <summary>Stops the host the test started.</summary>
    [TearDown]
    public async Task StopTheHostAsync()
    {
        if (_host is not null) await _host.DisposeAsync();
    }

    /// <summary>Plays a run of the eval, whose turn has the agent call this tool, to its end.</summary>
    private async Task PlayARunCallingAsync(string tool)
    {
        _host ??= await EvalsTestHost.StartAsync(DeskCallingModel.Create(() => _tool),
            audited: new AuditedRuns(Key, _sink));
        _tool = tool;

        var run = await _host.RunToTheEndAsync();

        Assert.That(run.Status, Is.EqualTo(RunStatus.Finished));
    }
}
