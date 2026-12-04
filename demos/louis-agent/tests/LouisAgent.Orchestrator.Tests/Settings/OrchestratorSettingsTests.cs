using LouisAgent.Orchestrator;
using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace LouisAgent.Orchestrator.Tests.Settings;

/// <summary>
/// The orchestrator's settings, the program's <c>Orchestrator</c> section: its defaults, each read as given, a blank
/// as none, and the service's repository required, the start stopped with its key when it isn't given.
/// </summary>
public class OrchestratorSettingsTests
{
    /// <summary>The options from these keys of the section, and the program's arguments.</summary>
    private static OrchestratorOptions With(string[] args, params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s =>
                KeyValuePair.Create<string, string?>($"{OrchestratorSettings.Section}:{s.Key}", s.Value)))
            .Build();
        return OrchestratorOptions.From(configuration, args);
    }

    /// <summary>With only the repository: order-service, louis-agent on this machine, every 15 seconds.</summary>
    [Test]
    public void WithOnlyTheRepository_EveryOtherSettingKeepsItsDefault()
    {
        string root = Path.GetTempPath();
        var options = With([], ("ServiceRoot", root));

        Assert.That((options.Service, options.ServiceProject, options.LouisAgentUrl, options.LouisAgentApiKey,
                options.PollInterval, options.Once),
            Is.EqualTo(("order-service", "src/OrderService", new Uri("http://127.0.0.1:5081"), (string?)null,
                TimeSpan.FromSeconds(15), false)));
    }

    /// <summary>Each setting is read as given, a blank key is none, and --once is the program's own.</summary>
    [Test]
    public void TheSettings_AreRead()
    {
        string root = Path.GetTempPath();
        var options = With(["--once"], ("ServiceRoot", root), ("Service", "billing"),
            ("LouisAgentUrl", "http://api:8080"), ("LouisAgentApiKey", " "), ("PollInterval", "00:01:00"),
            ("StateDirectory", root));

        Assert.That((options.Service, options.LouisAgentUrl, options.LouisAgentApiKey, options.PollInterval,
                options.StateDirectory, options.Once),
            Is.EqualTo(("billing", new Uri("http://api:8080"), (string?)null, TimeSpan.FromMinutes(1),
                Path.GetFullPath(root), true)));
    }

    /// <summary>
    /// A replay logs its errors in the folder given for them, as replay-errors.jsonl; with none given, in the state
    /// folder, as on a machine where the replay runs as the same user.
    /// </summary>
    [TestCase(null, "state")]
    [TestCase("replay", "replay")]
    public void AReplaysErrors_GoToTheirFolder_OrTheState(string? given, string folder)
    {
        string root = Path.GetTempPath();
        var state = ("StateDirectory", Path.Combine(root, "state"));
        (string Key, string Value)[] settings = given is null
            ? [("ServiceRoot", root), state]
            : [("ServiceRoot", root), state, ("ReplayErrorsDirectory", Path.Combine(root, given))];

        var options = With([], settings);

        Assert.That(options.ReplayErrorsLogPath,
            Is.EqualTo(Path.Combine(Path.GetFullPath(Path.Combine(root, folder)), "replay-errors.jsonl")));
    }

    /// <summary>
    /// A wait between looks of no time, or less, stops the start naming it: none would turn the watch into a loop that
    /// never rests, and less would end it with an exception.
    /// </summary>
    [TestCase("00:00:00")]
    [TestCase("-00:00:05")]
    public void APollIntervalOfNoTimeOrLess_StopsTheStart_NamingIt(string interval) =>
        Assert.That(() => With([], ("ServiceRoot", Path.GetTempPath()), ("PollInterval", interval)),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("PollInterval"));

    /// <summary>A wait of a second up to a day is kept as given.</summary>
    [TestCase("00:00:01")]
    [TestCase("1.00:00:00")]
    public void APollIntervalInItsRange_IsKept(string interval) =>
        Assert.That(With([], ("ServiceRoot", Path.GetTempPath()), ("PollInterval", interval)).PollInterval,
            Is.EqualTo(TimeSpan.Parse(interval, CultureInfo.InvariantCulture)));

    /// <summary>Without the service's repository the start stops, naming the key to set.</summary>
    [Test]
    public void WithoutTheRepository_TheStartStops_NamingTheKey() =>
        Assert.That(() => With([]),
            Throws.InvalidOperationException.With.Message.Contains("Orchestrator:ServiceRoot"));
}
