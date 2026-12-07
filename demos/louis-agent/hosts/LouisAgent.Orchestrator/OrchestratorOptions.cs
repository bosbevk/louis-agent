using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Audit;
using LouisAgent.Orchestrator.Messages;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Orchestrator;

/// <summary>
/// Which service this orchestrator watches and where louis-agent is, worked out once at start from its
/// <c>Orchestrator</c> settings and its arguments.
/// </summary>
internal sealed class OrchestratorOptions
{
    /// <summary>The service's name, which selects Skills/{service}/.</summary>
    public string Service { get; init; } = "order-service";

    /// <summary>The service's git repository, the same folder the louis-agent API works in.</summary>
    public required string ServiceRoot { get; init; }

    /// <summary>The service's runnable project, relative to its root, for replaying requests.</summary>
    public string ServiceProject { get; init; } = "src/OrderService";

    /// <summary>The service's error feed, logs/errors.jsonl in its root, standing in for Exceptionless.</summary>
    public string ErrorLogPath => Path.Combine(ServiceRoot, "logs", "errors.jsonl");

    /// <summary>The louis-agent API that owns this service's repository.</summary>
    public Uri LouisAgentUrl { get; init; } = new("http://127.0.0.1:5081");

    /// <summary>Sent as x-api-key when set.</summary>
    public string? LouisAgentApiKey { get; init; }

    /// <summary>Branch fixes must never land on directly; a human merges fix branches into it.</summary>
    public string MainBranch { get; init; } = "main";

    /// <summary>Where the processed error ids, the decisions and the escalations are kept.</summary>
    public required string StateDirectory { get; init; }

    /// <summary>Where a replayed request writes its errors: a folder the runner can write, not the state.</summary>
    public required string ReplayErrorsDirectory { get; init; }

    /// <summary>The replayed request's error log, kept out of the service's own.</summary>
    public string ReplayErrorsLogPath => Path.Combine(ReplayErrorsDirectory, "replay-errors.jsonl");

    /// <summary>The Markdown log of what the agents said to each other, in the state folder unless given.</summary>
    public string CommsLogPath => _commsLogPath ?? Path.Combine(StateDirectory, "agent-comms.md");

    private string? _commsLogPath;

    /// <summary>The comms log's own place, when one is given.</summary>
    public string? CommsLogOverride
    {
        init => _commsLogPath = value is null ? null : Path.GetFullPath(value);
    }

    /// <summary>
    /// The folders root writes its records in: the state folder, the comms log's, and when there is a log folder,
    /// it, where the run log and the usage ledger are kept, and the audit record's folder inside it.
    /// </summary>
    public IReadOnlyList<string> FoldersRootWritesIn(string? logDirectory)
    {
        string[] records = [StateDirectory, Path.GetDirectoryName(CommsLogPath)!];
        if (logDirectory is null) return [.. records.Distinct()];

        // The log folder before its audit folder, so each is guarded before anything is made inside it.
        string logs = Path.GetFullPath(logDirectory);
        return [.. records.Append(logs).Append(Path.Combine(logs, AuditRecord.Folder)).Distinct()];
    }

    /// <summary>The folder holding the per-service runbook folders.</summary>
    public required string SkillsDirectory { get; init; }

    /// <summary>Whether to look at the feed once and stop, for a run by hand.</summary>
    public bool Once { get; init; }

    /// <summary>How long the watch waits between looks at the error feed.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// The options from the program's <c>Orchestrator</c> settings and its arguments; without the service's repository
    /// the start stops, naming the key to set.
    /// </summary>
    public static OrchestratorOptions From(IConfiguration configuration, string[] args)
    {
        // Bound and checked against its ranges as core's sections are, so a value out of its range stops the start.
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        const string section = OrchestratorSettings.Section;
        SettingsSection.Bind<OrchestratorSettings, OrchestratorSettingsValidator>(services, section);
        using var provider = services.BuildServiceProvider();
        var settings = provider.GetRequiredService<OrchestratorSettings>();

        string serviceRoot = settings.ServiceRoot ?? throw new InvalidOperationException(
            MessageText.Format(OrchestratorErrorMessage.ServiceRootRequired));
        string replayErrors = settings.ReplayErrorsDirectory ?? throw new InvalidOperationException(
            MessageText.Format(OrchestratorErrorMessage.ReplayErrorsDirectoryRequired));

        return new OrchestratorOptions
        {
            Service = settings.Service,
            ServiceRoot = Path.GetFullPath(serviceRoot),
            ServiceProject = settings.ServiceProject,
            LouisAgentUrl = settings.LouisAgentUrl,
            LouisAgentApiKey = settings.LouisAgentApiKey,
            StateDirectory = Path.GetFullPath(settings.StateDirectory ??
                                              Path.Combine("logs", "orchestrator", settings.Service)),
            ReplayErrorsDirectory = Path.GetFullPath(replayErrors),
            CommsLogOverride = settings.CommsLog,
            SkillsDirectory = Path.Combine(AppContext.BaseDirectory, "Skills"),
            Once = args.Contains("--once"),
            PollInterval = settings.PollInterval,
        };
    }
}
