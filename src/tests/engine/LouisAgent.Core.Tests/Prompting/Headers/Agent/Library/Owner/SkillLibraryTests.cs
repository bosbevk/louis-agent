using System.Text.Json;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Headers.Agent;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Core.Prompting.Languages;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.Core.Tests.Prompting.Headers.Agent.Running;

namespace LouisAgent.Core.Tests.Prompting.Headers.Agent.Library.Owner;

/// <summary>
/// The approved skills are every skill folder in the skills folder but <c>drafts/</c>, in name order, so
/// what a chat is shown is the same on every run. A folder that isn't a skill is passed over, and a skill that won't
/// read is left out, so one broken skill never keeps the others from a chat.
/// </summary>
public class SkillLibraryTests
{
    private string _skills = "";

    /// <summary>A chat that kept no draft.</summary>
    private static readonly Dictionary<string, SkillDraftHash> NoDrafts = [];

    /// <summary>A skills folder of its own for each test.</summary>
    [SetUp]
    public void MakeTheSkillsFolder() => _skills = Directory.CreateTempSubdirectory("skill-library-").FullName;

    /// <summary>The folder goes with the test.</summary>
    [TearDown]
    public void RemoveTheSkillsFolder() => Directory.Delete(_skills, recursive: true);

    /// <summary>The good skills, by name; not a draft, a broken skill or a folder that holds no skill.</summary>
    [Test]
    public void TheApprovedSkills_AreTheGoodFolders_ByName()
    {
        Skill("word-count");
        Skill("char-count");
        Skill(Path.Combine("drafts", "line-count"));
        Skill("broken", withParameters: false);
        Directory.CreateDirectory(Path.Combine(_skills, "tools"));

        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));

        Assert.That(library.Approved.Select(s => (s.Name, s.State)),
            Is.EqualTo(new[] { ("char-count", SkillState.Approved), ("word-count", SkillState.Approved) }));
    }

    /// <summary>
    /// A chat finds every approved skill and its own drafts, never another chat's draft, by the names of
    /// the drafts it made.
    /// </summary>
    [Test]
    public void AChat_FindsTheApprovedSkills_AndOnlyItsOwnDrafts()
    {
        Skill("word-count");
        Skill(Path.Combine("drafts", "line-count"));
        Skill(Path.Combine("drafts", "char-count"));
        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));
        var mine = new Dictionary<string, SkillDraftHash> { ["line-count"] = library.HashOf("line-count")! };

        Assert.Multiple(() =>
        {
            Assert.That(library.Use("word-count", mine, StateOf), Is.EqualTo(SkillState.Approved));
            Assert.That(library.Use("line-count", mine, StateOf), Is.EqualTo(SkillState.Drafted));
            Assert.That(library.Use("char-count", mine, StateOf), Is.Null, "another chat's draft");
            Assert.That(library.Use("nothing", mine, StateOf), Is.Null);
        });
    }

    /// <summary>
    /// Approving a draft with its hash moves its folder up, so it is approved at once, for every chat; rejecting one
    /// deletes it; a name with no draft has nothing to decide.
    /// </summary>
    [Test]
    public void Approving_MovesTheDraftUp_AndRejecting_DeletesIt()
    {
        Skill(Path.Combine("drafts", "line-count"));
        Skill(Path.Combine("drafts", "char-count"));
        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));

        var approved = library.Approve("line-count", library.HashOf("line-count")!.Value);
        var rejected = library.Reject("char-count");

        Assert.Multiple(() =>
        {
            Assert.That((approved, rejected), Is.EqualTo((SkillDecisionStatus.Decided, SkillDecisionStatus.Decided)));
            Assert.That(library.Approved.Select(s => s.Name), Is.EqualTo(new[] { "line-count" }));
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", "line-count")), Is.False);
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", "char-count")), Is.False);
            Assert.That((library.Approve("none", "0"), library.Reject("none")),
                Is.EqualTo((SkillDecisionStatus.NoDraft, SkillDecisionStatus.NoDraft)));
        });
    }

    /// <summary>
    /// An approval for another version of the draft than the one waiting, or for none, is refused, and the draft
    /// stays where it is, waiting.
    /// </summary>
    [TestCase("0000000000000000000000000000000000000000000000000000000000000000")]
    [TestCase(null)]
    public void AnApprovalForAnotherVersion_IsRefused_AndTheDraftWaits(string? hash)
    {
        Skill(Path.Combine("drafts", "line-count"));
        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));

        var answer = library.Approve("line-count", hash);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.EqualTo(SkillDecisionStatus.Changed));
            Assert.That(library.Approved, Is.Empty);
            Assert.That(library.HashOf("line-count"), Is.Not.Null);
        });
    }

    /// <summary>
    /// A draft a chat kept, replaced on disk by another of its name, isn't that chat's any more: the chat kept what
    /// it was shown, and the new one waits for its own decision.
    /// </summary>
    [Test]
    public void AKeptDraftThatChanged_IsNoLongerTheChats()
    {
        Skill(Path.Combine("drafts", "line-count"));
        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));
        var mine = new Dictionary<string, SkillDraftHash> { ["line-count"] = library.HashOf("line-count")! };

        File.WriteAllText(Path.Combine(_skills, "drafts", "line-count", "scripts", "run.py"), "print(2)");

        Assert.That(library.Use("line-count", mine, StateOf), Is.Null);
    }

    /// <summary>
    /// An approval and a new draft of the same name, at the same moment, never approve the new draft on the old
    /// draft's hash: whichever goes first, what is approved is what the hash was taken of.
    /// </summary>
    [Test]
    public void AnApprovalRacingANewDraft_NeverApprovesTheNewOne()
    {
        for (int round = 0; round < 50; round++)
        {
            Directory.Delete(_skills, recursive: true);
            Skill(Path.Combine("drafts", "line-count"));
            var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));
            var old = library.HashOf("line-count")!;
            var drafting = new SkillDrafting(library, new SkillRunner(Answering, new HostLimits()));
            using var start = new Barrier(2);

            var approving = Task.Run(() =>
            {
                start.SignalAndWait();
                return library.Approve("line-count", old.Value);
            });
            var publishing = Task.Run(() =>
            {
                start.SignalAndWait();
                return drafting.Draft(NewLineCount());
            });
            Task.WaitAll(approving, publishing);

            string approved = Path.Combine(_skills, "line-count");
            if (approving.Result != SkillDecisionStatus.Decided) continue;
            Assert.That(SkillDraftHash.Of("line-count", approved), Is.EqualTo(old), $"round {round}");
        }
    }

    /// <summary>
    /// A new draft that fails to move in puts the waiting one back where it was, so a failed publish never loses
    /// the draft a person may be reading.
    /// </summary>
    [Test]
    public void APublishThatFailsToMoveIn_LeavesTheWaitingDraft()
    {
        Skill(Path.Combine("drafts", "line-count"));
        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));
        var waiting = library.HashOf("line-count");
        string staging = Directory.CreateDirectory(Path.Combine(_skills, "drafts", ".staging", "0f3a")).FullName;

        Assert.Throws<DirectoryNotFoundException>(() => library.Publish(staging, "line-count", "-replaced"));

        Assert.That(library.HashOf("line-count"), Is.EqualTo(waiting));
    }

    /// <summary>
    /// A kept draft is used as it was kept, even when a new one of its name lands while it is in use, since what runs
    /// is a copy taken while no draft could be published; the copy goes once the use is done.
    /// </summary>
    [Test]
    public void AKeptDraft_IsUsedAsKept_WhenANewOneLandsDuringTheUse()
    {
        Skill(Path.Combine("drafts", "line-count"));
        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));
        var mine = new Dictionary<string, SkillDraftHash> { ["line-count"] = library.HashOf("line-count")! };
        string script = Path.Combine(_skills, "drafts", "line-count", "scripts", "run.py");

        string ran = library.Use("line-count", mine, skill =>
        {
            File.WriteAllText(script, "print(2)");
            return File.ReadAllText(skill!.Script);
        });

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo("print(1)"));
            Assert.That(Directory.EnumerateFileSystemEntries(Path.Combine(_skills, "drafts", ".staging")), Is.Empty);
        });
    }

    /// <summary>A use that fails leaves no copy behind either.</summary>
    [Test]
    public void AUseThatFails_LeavesNoCopy()
    {
        Skill(Path.Combine("drafts", "line-count"));
        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));
        var mine = new Dictionary<string, SkillDraftHash> { ["line-count"] = library.HashOf("line-count")! };

        Assert.Throws<InvalidOperationException>(() =>
            library.Use<string>("line-count", mine, _ => throw new InvalidOperationException()));

        Assert.That(Directory.EnumerateFileSystemEntries(Path.Combine(_skills, "drafts", ".staging")), Is.Empty);
    }

    /// <summary>A waiting draft is read with the hash of what was read; a name with no draft reads as none.</summary>
    [Test]
    public void AWaitingDraft_IsReadWithItsHash()
    {
        Skill(Path.Combine("drafts", "line-count"));
        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));

        string? read = library.ReadDraft("line-count", (skill, hash) => $"{skill.Description} {hash.Value}");

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.EqualTo($"Counts. {library.HashOf("line-count")!.Value}"));
            Assert.That(library.ReadDraft("nothing", (skill, _) => skill.Name), Is.Null);
        });
    }

    /// <summary>
    /// A name that isn't a skill's never becomes a folder: one that climbs out of the skills folder finds no draft,
    /// so nothing beside the skills is read, approved, kept or deleted.
    /// </summary>
    [Test]
    public void ANameThatClimbsOutOfTheSkills_FindsNoDraft_AndTouchesNothing()
    {
        string outside = Directory.CreateTempSubdirectory("beside-the-skills-").FullName;
        File.WriteAllText(Path.Combine(outside, "SKILL.md"), "kept");
        string climb = string.Join(Path.DirectorySeparatorChar, "..", "..", Path.GetFileName(outside));
        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));

        try
        {
            var kept = new List<SkillDraftHash>();
            var statuses = new[]
            {
                library.Reject(climb), library.Approve(climb, null), library.Keep(climb, null, kept.Add)
            };

            Assert.Multiple(() =>
            {
                Assert.That(statuses, Is.All.EqualTo(SkillDecisionStatus.NoDraft));
                Assert.That(library.HashOf(climb), Is.Null);
                Assert.That(library.IsDraft(climb), Is.False);
                Assert.That(library.ReadDraft(climb, (skill, _) => skill.Name), Is.Null);
                Assert.That(kept, Is.Empty);
                Assert.That(File.Exists(Path.Combine(outside, "SKILL.md")), Is.True);
            });
        }
        finally
        {
            if (Directory.Exists(outside)) Directory.Delete(outside, recursive: true);
        }
    }

    /// <summary>The drafts waiting on disk, each with its example, for <c>/skills</c>.</summary>
    [Test]
    public void TheDrafts_AreTheOnesWaiting()
    {
        Skill(Path.Combine("drafts", "line-count"));

        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));

        Assert.That(library.Drafts.Select(s => s.Name), Is.EqualTo(new[] { "line-count" }));
    }

    /// <summary>A skill still being proved is in neither list, and no chat finds it.</summary>
    [Test]
    public void ASkillBeingProved_IsNotListed()
    {
        Skill(Path.Combine("drafts", ".staging", "0f3a", "line-count"));

        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));

        Assert.Multiple(() =>
        {
            Assert.That(library.Drafts, Is.Empty);
            Assert.That(library.Approved, Is.Empty);
            Assert.That(library.HashOf("line-count"), Is.Null);
        });
    }

    /// <summary>
    /// A proving folder a crash left behind goes when the library is opened, once it is an hour old; a newer one may be
    /// another engine's draft being proved, and stays.
    /// </summary>
    [Test]
    public void AnOldProvingFolder_IsSweptWhenTheLibraryOpens()
    {
        Skill(Path.Combine("drafts", ".staging", "old", "line-count"));
        Skill(Path.Combine("drafts", ".staging", "new", "line-count"));
        string old = Path.Combine(_skills, "drafts", ".staging", "old");
        Directory.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddHours(-2));

        SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));

        Assert.Multiple(() =>
        {
            Assert.That(Directory.Exists(old), Is.False);
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", ".staging", "new")), Is.True);
        });
    }

    /// <summary>A skills folder that isn't there has no skills.</summary>
    [Test]
    public void NoSkillsFolder_HasNoSkills() =>
        Assert.That(SkillLibrary.Read(Path.Combine(_skills, "none"), AnsweringRunner.Of("2")).Approved, Is.Empty);

    /// <summary>What state a found skill is in, or none.</summary>
    private static SkillState? StateOf(Skill? skill) => skill?.State;

    /// <summary>A new draft of line-count, its script changed, that proves cleanly.</summary>
    private static SkillDraft NewLineCount() => new("line-count",
        "---\nname: line-count\ndescription: Counts.\nmetadata:\n  script: scripts/run.py\n---\n# Count\n",
        JsonDocument.Parse("""{ "type": "object", "properties": {} }""").RootElement, "print(3)",
        JsonDocument.Parse("{}").RootElement);

    /// <summary>A script run that prints a line and ends cleanly.</summary>
    private static readonly ScriptRun Answering =
        (ScriptLanguage _, string _, string _, TimeSpan _, out string? notInstalled, CancellationToken _) =>
        {
            notInstalled = null;
            return new ProcessRunner.Result(0, "3", false);
        };

    /// <summary>
    /// The owner proves a draft it is asked to keep with its own runner: one whose example fails keeps nothing, and
    /// one that runs cleanly is the draft waiting.
    /// </summary>
    [Test]
    public async Task ADraft_IsProvedByTheOwnersRunner_BeforeItIsKept()
    {
        var failing = new SkillRunner((ScriptLanguage _, string _, string _, TimeSpan _, out string? notInstalled,
            CancellationToken _) =>
        {
            notInstalled = null;
            return new ProcessRunner.Result(1, "Traceback", false);
        }, new HostLimits());
        var refusing = SkillLibrary.Read(_skills, failing);
        var proving = SkillLibrary.Read(_skills, AnsweringRunner.Of("3"));

        var refused = await refusing.DraftAsync(NewLineCount(), CancellationToken.None);
        bool keptAfterRefusal = await refusing.HashOfAsync("line-count", CancellationToken.None) is not null;
        var kept = await proving.DraftAsync(NewLineCount(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(refused.Succeeded, Is.False, refused.Text);
            Assert.That(keptAfterRefusal, Is.False);
            Assert.That(kept.Succeeded, Is.True, kept.Text);
            Assert.That(proving.HashOf("line-count"), Is.Not.Null);
        });
    }

    /// <summary>
    /// An approved skill runs as it was when its use began, even when an approval replaces it during the use: what
    /// runs is a snapshot, and the snapshot goes once the use is done.
    /// </summary>
    [Test]
    public void AnApprovedSkill_RunsAsItWas_WhenAnApprovalReplacesItDuringTheUse()
    {
        Skill("line-count");
        Skill(Path.Combine("drafts", "line-count"));
        File.WriteAllText(Path.Combine(_skills, "drafts", "line-count", "scripts", "run.py"), "print(2)");
        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));
        var newer = library.HashOf("line-count")!;
        string? snapshot = null;

        string ran = library.Use("line-count", NoDrafts, skill =>
        {
            library.Approve("line-count", newer.Value);
            snapshot = skill!.Folder;
            return File.ReadAllText(skill.Script);
        });

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo("print(1)"));
            Assert.That(Directory.Exists(snapshot), Is.False);
            Assert.That(library.Use("line-count", NoDrafts, skill => File.ReadAllText(skill!.Script)),
                Is.EqualTo("print(2)"));
        });
    }

    /// <summary>A skill's folder, good unless told to leave out its parameters.</summary>
    private void Skill(string folder, bool withParameters = true)
    {
        string path = Path.Combine(_skills, folder);
        string name = Path.GetFileName(folder);
        Directory.CreateDirectory(Path.Combine(path, "scripts"));
        File.WriteAllText(Path.Combine(path, "SKILL.md"),
            $"---\nname: {name}\ndescription: Counts.\nmetadata:\n  script: scripts/run.py\n---\n# Count\n");
        File.WriteAllText(Path.Combine(path, "scripts", "run.py"), "print(1)");
        if (!withParameters) return;

        File.WriteAllText(Path.Combine(path, "parameters.schema.json"), """{ "type": "object", "properties": {} }""");
    }
}
