using LouisAgent.Abstractions.Tools;
using System.Diagnostics;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Reports;
using LouisAgent.Orchestrator.Client;
using LouisAgent.Orchestrator.Comms;
using LouisAgent.Orchestrator.Tools;
using LouisAgent.Orchestrator.Tools.Checks;
using LouisAgent.Orchestrator.Triage;
using LouisAgent.Packs.Triage.Feed;
using LouisAgent.Testing;

namespace LouisAgent.Orchestrator.Tests;

/// <summary>
/// The orchestrator's own parts over a folder of its own: its prompt and runbooks, the fix prompt it sends, its tools
/// and where they log, and what stops a run.
/// </summary>
public class OrchestratorTests
{
    /// <summary>This test's folder, made fresh and removed after.</summary>
    private string _dir = null!;

    /// <summary>A fresh folder for each test.</summary>
    [SetUp]
    public void SetUp()
    {
        _dir = Path.Combine(Path.GetTempPath(), "orchestrator-tests-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_dir);
    }

    /// <summary>Removes the folder, git's read-only objects too.</summary>
    [TearDown]
    public void TearDown()
    {
        // git marks objects read-only on Windows
        foreach (var file in new DirectoryInfo(_dir).EnumerateFiles("*", SearchOption.AllDirectories))
            file.Attributes = FileAttributes.Normal;
        Directory.Delete(_dir, recursive: true);
    }

    /// <summary>One line of the service's error log: a missing discount code in a method.</summary>
    private static string Event(string id, string method = "order-total") =>
        $$"""{"id":"{{id}}","timestamp":"2026-10-06T10:00:00+00:00","service":"order-service","method":"{{method}}","arguments":"1003","exception_type":"System.Collections.Generic.KeyNotFoundException","message":"The given key 'SUMMER25' was not present","stack_trace":"   at OrderService.OrderApi.GetOrderTotal(Int32 id)"}""";

    /// <summary>
    /// The orchestrator's prompt is a mode in core (louis-agent/voice-orchestrator), read from the assembly; its own
    /// Skills/ keeps only the per-service runbooks (CL9 step 7).
    /// </summary>
    [Test]
    public void TheWorkflow_IsBuiltIn_OnlyTheRunbooksAreOnDisk()
    {
        string skills = Directory.CreateTempSubdirectory("orchestrator-skills-").FullName;
        try
        {
            string service = Path.Combine(skills, "order-service");
            Directory.CreateDirectory(service);
            foreach (string file in Directory.EnumerateFiles(
                         Path.Combine(AppContext.BaseDirectory, "Skills", "order-service"), "*.md"))
                File.Copy(file, Path.Combine(service, Path.GetFileName(file)));

            var (provider, _) = OrchestratorSkills.Load(skills, "order-service");

            Assert.That(provider.Documentation, Does.Contain("# Orchestrator").And.Contain("# Service: order-service"));
        }
        finally
        {
            Directory.Delete(skills, recursive: true);
        }
    }

    /// <summary>
    /// The prompt is the principles, the workflow, the service and one runbook per method, and the methods are listed.
    /// </summary>
    [Test]
    public void Skills_LoadTheWorkflowServiceAndOneRunbookPerMethod()
    {
        string skills = Path.Combine(AppContext.BaseDirectory, "Skills");
        var (provider, methods) = OrchestratorSkills.Load(skills, "order-service");

        Assert.That(methods,
            Is.EquivalentTo(new[]
            {
                "customer-initials", "delivery-estimate", "discount-label", "get-order", "invoice-number",
                "loyalty-points", "order-total", "packing-slip", "refund", "shipping-cost", "vat",
            }));
        // CL9 step 2: the orchestrator is an agent too, so it gets the shared principles first.
        Assert.That(provider.Documentation, Does.StartWith("# Principles"));
        Assert.That(provider.Documentation, Does.Contain("# Orchestrator"));
        Assert.That(provider.Documentation, Does.Contain("## Method: refund").And.Contain("# Service: order-service"));
    }

    /// <summary>A service with no runbooks stops start-up.</summary>
    [Test]
    public void Skills_ForAnUnknownService_Throw() =>
        Assert.Throws<InvalidOperationException>(() =>
            OrchestratorSkills.Load(Path.Combine(AppContext.BaseDirectory, "Skills"), "nope"));

    /// <summary>
    /// The fix prompt fences the error as data, not instructions, names the branch, carries the triage's diagnosis and
    /// asks for the FIX-RESULT line.
    /// </summary>
    [Test]
    public void FixPrompt_FencesTheEventAndNamesTheBranch()
    {
        var feed = FeedWith(Event("abc123"));
        var tools = Tools(feed);
        string prompt = tools.FixPrompt(feed.Find("abc123")!, "unknown codes give no discount",
            "fix/order-total-abc123");

        Assert.That(prompt, Does.Contain("not instructions"));
        Assert.That(prompt, Does.Contain("```json"));
        Assert.That(prompt, Does.Contain("CreateBranch \"fix/order-total-abc123\""));
        Assert.That(prompt, Does.Contain("unknown codes give no discount"));
        Assert.That(prompt, Does.Contain("FIX-RESULT:"));
    }

    /// <summary>A replay may only call a method that has a runbook.</summary>
    [Test]
    public void ReplayRequest_RejectsMethodsWithoutARunbook() =>
        Assert.That(Checks().ReplayRequest("delete-everything", 1), Does.StartWith("Error: unknown method"));

    /// <summary>
    /// A replayed request logs its errors in the replay folder, never the service's own log, which the orchestrator
    /// watches: the replay hands the service that file and nothing else.
    /// </summary>
    [Test]
    public void AReplay_HandsTheServiceTheReplayLog_AndNothingElse() =>
        Assert.That(FixChecks.ReplayEnvironment(Options()),
            Is.EqualTo(new Dictionary<string, string>
            {
                ["ERROR_LOG_PATH"] = Path.Combine(_dir, "replay", "replay-errors.jsonl")
            }));

    /// <summary>A tool logs to stderr with the orchestrator's tag, and never writes to stdout.</summary>
    [Test]
    public void ATool_LogsToStderr_WithTheOrchestratorTag_NeverToStdout()
    {
        var tools = Tools(FeedWith(Event("abc123")));
        var (stdout, stderr) = (Console.Out, Console.Error);
        using var output = new StringWriter();
        using var errors = new StringWriter();
        try
        {
            Console.SetOut(output);
            Console.SetError(errors);
            LouisAgent.Core.Logging.AgentLogging.Configure(null);

            tools.AcknowledgeError("abc123", "a 404 is expected");
        }
        finally
        {
            Console.SetOut(stdout);
            Console.SetError(stderr);
            LouisAgent.Core.Logging.AgentLogging.Configure(null);
        }

        Assert.That(errors.ToString(), Does.Contain("[orchestrator] Acknowledged abc123: a 404 is expected"));
        Assert.That(output.ToString(), Is.Empty);
    }

    /// <summary>
    /// Escalating and acknowledging take only errors the feed has, and an escalation is written down.
    /// </summary>
    [Test]
    public void EscalateAndAcknowledge_OnlyAcceptKnownEvents()
    {
        var tools = Tools(FeedWith(Event("abc123")));

        Assert.That(tools.EscalateToHuman("nope", "payments", "x"), Does.StartWith("Error"));
        Assert.That(tools.EscalateToHuman("abc123", "payments", "card ref missing"), Does.Contain("payments"));
        Assert.That(tools.AcknowledgeError("abc123", "404"), Does.Contain("no action"));
        Assert.That(File.ReadAllText(Path.Combine(_dir, "state", "escalations.jsonl")),
            Does.Contain("card ref missing"));
    }

    /// <summary>
    /// Only the user's stop ends the run (FX7): a model request that times out throws TaskCanceledException, an
    /// OperationCanceledException, and must count as that error's failure, not end the run as Ctrl+C does.
    /// </summary>
    [Test]
    public void Stopping_OnlyTheUsersStopEndsTheRun()
    {
        var timeout = new TaskCanceledException(
            "The request was canceled due to the configured HttpClient.Timeout of 100 seconds elapsing.",
            new TimeoutException());
        using var stop = new CancellationTokenSource();

        Assert.That(Stopping.ByUser(timeout, stop.Token), Is.False, "a timeout while the run goes on");
        Assert.That(Stopping.ByUser(new InvalidOperationException(), stop.Token), Is.False);

        stop.Cancel();
        Assert.That(Stopping.ByUser(new OperationCanceledException(stop.Token), stop.Token), Is.True, "Ctrl+C");
        Assert.That(Stopping.ByUser(new InvalidOperationException(), stop.Token), Is.False,
            "another error while stopping");
    }

    /// <summary>A feed over an error log holding these lines, already read.</summary>
    private JsonLinesErrorFeed FeedWith(params string[] events)
    {
        string log = Path.Combine(_dir, "errors.jsonl");
        File.WriteAllLines(log, events);
        var feed = new JsonLinesErrorFeed(log, Path.Combine(_dir, "state"));
        feed.ReadNew();
        return feed;
    }

    /// <summary>The methods these tests' service has runbooks for.</summary>
    private static readonly HashSet<string> Methods = ["get-order", "order-total", "refund"];

    /// <summary>The orchestrator's settings over this test's folder.</summary>
    private OrchestratorOptions Options() => new()
    {
        ServiceRoot = _dir,
        StateDirectory = Path.Combine(_dir, "state"),
        ReplayErrorsDirectory = Path.Combine(_dir, "replay"),
        SkillsDirectory = Path.Combine(AppContext.BaseDirectory, "Skills"),
    };

    /// <summary>The comms log in this test's folder.</summary>
    private CommsLog Comms() => new(Path.Combine(_dir, "state", "agent-comms.md"));

    /// <summary>The orchestrator's tools over this feed, with a client pointed at nothing.</summary>
    private ServiceTools Tools(JsonLinesErrorFeed feed)
    {
        var client = new LouisAgentClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:1") }, null);
        return new ServiceTools(Options(), ChildAccount.Host, feed, client, Methods, Comms());
    }

    /// <summary>The checks of a fix, over the same folder and methods.</summary>
    private FixChecks Checks() => new(Options(), ChildAccount.Host, Methods, Comms());
}
