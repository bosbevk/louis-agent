using LouisAgent.Abstractions.Prompts;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Choices;
using System.Text.Json;
using LouisAgent.Core.Prompting.Headers.Agent;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Remote;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.Testing.Stopping;

namespace LouisAgent.Api.IntegrationTests.Endpoints.Skills;

/// <summary>
/// One process owns the skills, and every other host asks it, each in a process of its own: an approval holds only
/// for the version its hash names, a run gets the version its chat kept and no other, a publish racing an approval
/// never lets a version be approved that wasn't the one read, and an owner that can't be reached refuses.
/// </summary>
[Category("Integration")]
public class OneOwnerTests
{
    private const string Key = "owner-key";
    private const string Name = "word-count";

    /// <summary>How many skills the race is run on, half of them approved only once a newer version is out.</summary>
    private const int Races = 6;

    private static readonly JsonElement Parameters = JsonDocument.Parse(
        """{ "type": "object", "properties": { "text": { "type": "string" } }, "required": ["text"] }""").RootElement;

    private static readonly JsonElement Example = JsonDocument.Parse("""{ "text": "a b" }""").RootElement;

    private string _root = "";
    private SkillOwnerProcess _owner = null!;

    /// <summary>
    /// A skills folder of its own, with its owner started on it; skipped, or failed on CI, where there is no Python.
    /// </summary>
    [SetUp]
    public async Task StartTheOwner()
    {
        Outside.Tool(PythonIsThere(), "Python is not installed, and the owner proves a draft by running it");
        _root = Directory.CreateTempSubdirectory("one-owner-").FullName;
        _owner = await SkillOwnerProcess.StartAsync(Path.Combine(_root, PromptFolder.Skills.Wire()), Key);
    }

    /// <summary>The owner stops, and the folders go.</summary>
    [TearDown]
    public void StopTheOwner()
    {
        _owner?.Dispose();
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    /// <summary>A host that asks the owner, with copies of its own, as Rider's agent or the web app would.</summary>
    private RemoteSkillLibrary Host(string name) =>
        RemoteSkillLibrary.Open(_owner.Address, Key, Path.Combine(_root, name), TimeProvider.System);

    /// <summary>A draft of the skill whose script is this, under its own name or another.</summary>
    private static SkillDraft Draft(string script, string name = Name)
    {
        string skillFile =
            $"---\nname: {name}\ndescription: Counts words.\nmetadata:\n  script: scripts/count.py\n---\n# Count\n";
        return new SkillDraft(name, skillFile, Parameters, script, Example);
    }

    /// <summary>The script a use of the skill ran: the approved one, or the version a chat kept.</summary>
    private static Task<string> RanAsync(ISkillLibrary host, IReadOnlyDictionary<string, SkillDraftHash> kept,
        string name = Name) =>
        host.UseAsync(name, kept, skill => File.ReadAllText(skill!.Script), CancellationToken.None);

    /// <summary>
    /// A person shown one version can't approve the one that replaced it: their hash is refused, and only the hash
    /// of the version waiting approves it.
    /// </summary>
    [Test]
    public async Task AnOldHash_CantApproveAReplacement()
    {
        var rider = Host("rider");
        var web = Host("web-app");
        await rider.DraftAsync(Draft("print(1)"), CancellationToken.None);
        var shown = await web.HashOfAsync(Name, CancellationToken.None);
        await rider.DraftAsync(Draft("print(2)"), CancellationToken.None);

        var stale = await web.ApproveAsync(Name, shown!.Value, CancellationToken.None);
        var waiting = await web.HashOfAsync(Name, CancellationToken.None);
        var fresh = await web.ApproveAsync(Name, waiting!.Value, CancellationToken.None);

        Assert.Multiple(async () =>
        {
            Assert.That(stale, Is.EqualTo(SkillDecisionStatus.Changed));
            Assert.That(fresh, Is.EqualTo(SkillDecisionStatus.Decided));
            Assert.That(await RanAsync(rider, new Dictionary<string, SkillDraftHash>()), Is.EqualTo("print(2)"));
        });
    }

    /// <summary>
    /// A replacement published while a chat runs the version it kept doesn't change what runs, and after it the kept
    /// version is no longer there to run, so the replacement never runs in its place.
    /// </summary>
    [Test]
    public async Task AReplacement_CantChangeTheVersionBeingRun()
    {
        var rider = Host("rider");
        var web = Host("web-app");
        await rider.DraftAsync(Draft("print(1)"), CancellationToken.None);
        var shown = await rider.HashOfAsync(Name, CancellationToken.None);
        var kept = new Dictionary<string, SkillDraftHash>();
        await rider.KeepAsync(Name, shown!.Value, hash => kept[Name] = hash, CancellationToken.None);

        string ran = await rider.UseAsync(Name, kept, skill =>
        {
            // Another host publishes a replacement while this run holds its snapshot.
            web.DraftAsync(Draft("print(2)"), CancellationToken.None).GetAwaiter().GetResult();
            return File.ReadAllText(skill!.Script);
        }, CancellationToken.None);
        bool runsAfter = await rider.UseAsync(Name, kept, skill => skill is not null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo("print(1)"));
            Assert.That(runsAfter, Is.False);
        });
    }

    /// <summary>
    /// One host publishes a second version of a skill while another reads its draft and approves it by the hash it
    /// read, for one skill after another, every other one only once the second version is out: every approval that
    /// goes ahead approves exactly the version that was read.
    /// </summary>
    [Test]
    public async Task PublishingAndApprovingAtOnce_ApprovesOnlyTheVersionRead()
    {
        var publisher = Host("publisher");
        var approver = Host("approver");
        var wrong = new List<string>();

        for (int skill = 1; skill <= Races; skill++)
        {
            string name = $"{Name}-{skill}";
            await publisher.DraftAsync(Draft("print(1)", name), CancellationToken.None);
            var second = publisher.DraftAsync(Draft("print(2)", name), CancellationToken.None);

            string read = await ApproveWhatWasReadAsync(approver, name, skill % 2 == 0 ? second : null);
            string ran = await RanAsync(approver, new Dictionary<string, SkillDraftHash>(), name);
            if (ran != read) wrong.Add($"{name}: read {read}, approved {ran}");
            await second;
        }

        Assert.That(wrong, Is.Empty);
    }

    /// <summary>
    /// Reads the draft and approves it by that hash, after the other host's publish when one is given, and reads it
    /// again when the version changed under it. It hands back the script that was read when the approval went ahead.
    /// </summary>
    private static async Task<string> ApproveWhatWasReadAsync(ISkillLibrary approver, string name, Task? publish)
    {
        while (true)
        {
            var read = await approver.ReadDraftAsync(name,
                (skill, hash) => new ReadVersion(File.ReadAllText(skill.Script), hash), CancellationToken.None);
            Assert.That(read, Is.Not.Null, "the draft was there to read");
            if (publish is not null) await publish;
            publish = null;

            var status = await approver.ApproveAsync(name, read!.Hash.Value, CancellationToken.None);
            if (status == SkillDecisionStatus.Decided) return read.Script;
        }
    }

    /// <summary>
    /// An owner that can't be reached refuses: nothing is run, decided or drafted on a guess, and the reason is said.
    /// </summary>
    [Test]
    public async Task AnUnreachableOwner_FailsClosed()
    {
        var rider = Host("rider");
        await rider.DraftAsync(Draft("print(1)"), CancellationToken.None);
        var shown = await rider.HashOfAsync(Name, CancellationToken.None);
        _owner.Dispose();

        var drafted = await rider.DraftAsync(Draft("print(2)"), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.ThrowsAsync<SkillRefusedException>(() => RanAsync(rider, new Dictionary<string, SkillDraftHash>()));
            Assert.ThrowsAsync<SkillRefusedException>(() =>
                rider.ApproveAsync(Name, shown!.Value, CancellationToken.None));
            Assert.That(drafted.Succeeded, Is.False);
            Assert.That(drafted.Text, Does.Contain("can't be reached"));
        });
    }

    /// <summary>A draft stopped by the host that asked for it stops at the owner too, and none is kept there.</summary>
    [Test]
    public async Task ADraftStoppedByItsAsker_StopsAtTheOwner_AndIsNotKept()
    {
        var rider = Host("rider");
        var ticks = new TickFile(_root);
        // The owner runs a script in its own workspace, so this one goes to the test's folder to tick.
        string script = $"import os\nos.chdir({JsonSerializer.Serialize(_root)})\n{TickFile.PythonLoop(times: 30)}\n";
        using var stop = new CancellationTokenSource();

        var drafting = rider.DraftAsync(Draft(script), stop.Token);
        await ticks.WaitForFirstTickAsync();
        await stop.CancelAsync();

        Assert.That(async () => await drafting, Throws.InstanceOf<OperationCanceledException>());
        Assert.That(await ticks.StopsGrowingAsync(StartedCall.StopLimit), Is.True, "the script runs on at the owner");
        Assert.That(await Host("web-app").HashOfAsync(Name, CancellationToken.None), Is.Null, "the draft was kept");
    }

    /// <summary>Whether a Python is here, found as the owner's runner finds one.</summary>
    private static bool PythonIsThere() =>
        new PythonRunner(Path.GetTempPath(), new ScriptInterpreters()).ResolveInterpreter() is not null;

    /// <summary>A draft as one host read it: its script, and the hash that names that version.</summary>
    private sealed record ReadVersion(string Script, SkillDraftHash Hash);
}
