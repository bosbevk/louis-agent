using LouisAgent.Abstractions.Settings;
// The data annotations' Range, the one the options validator reads.
using SettingRange = System.ComponentModel.DataAnnotations.RangeAttribute;

namespace LouisAgent.Orchestrator;

/// <summary>
/// The orchestrator's settings, the program's <c>Orchestrator</c> section: which service it watches, where its
/// repository and state are, and the louis-agent API that fixes it. A blank is none.
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
public sealed class OrchestratorSettings
{
    /// <summary>The section the settings are read from.</summary>
    public const string Section = "Orchestrator";

    /// <summary>The service's name, which picks its runbooks under Skills/{service}/.</summary>
    public string Service { get; set; } = "order-service";

    /// <summary>The service's git repository, the same folder the louis-agent API works in; required.</summary>
    public string? ServiceRoot
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>The service's runnable project, relative to its root, for replaying a request.</summary>
    public string ServiceProject { get; set; } = "src/OrderService";

    /// <summary>The louis-agent API that owns the service's repository.</summary>
    public Uri LouisAgentUrl { get; set; } = new("http://127.0.0.1:5081");

    /// <summary>The key sent to that API as x-api-key, a secret; none sends none.</summary>
    public string? LouisAgentApiKey
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>Where the processed errors, decisions and escalations are kept; none, logs/orchestrator.</summary>
    public string? StateDirectory
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>Where a replayed request writes its errors, one the runner can write; none, the state folder.</summary>
    public string? ReplayErrorsDirectory
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>The Markdown log of what the agents said; none, agent-comms.md in the state folder.</summary>
    public string? CommsLog
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>How long the watch waits between looks at the error feed: a second at least, a day at most.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(15);
}
