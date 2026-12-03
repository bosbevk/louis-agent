using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Tests.Prompting.Headers.Agent.Running;
using LouisAgent.SessionStream.Wire.Replies.Skills;

namespace LouisAgent.Core.Tests.Prompting.Headers.Agent.Library.Owner;

/// <summary>
/// What the library reads of its folder, a draft's hash, the drafts waiting and the approved skills, it reads under
/// the lock a decision takes, so a reader never meets a folder half moved.
/// </summary>
public class SkillLibraryReadsTests
{
    private string _skills = "";

    /// <summary>A skills folder of its own for each test.</summary>
    [SetUp]
    public void MakeTheSkillsFolder() => _skills = Directory.CreateTempSubdirectory("skill-reads-").FullName;

    /// <summary>The folder goes with the test.</summary>
    [TearDown]
    public void RemoveTheSkillsFolder() => Directory.Delete(_skills, recursive: true);

    /// <summary>
    /// Reading a draft's hash, the drafts and the approved skills while a new draft is approved over the old one, again
    /// and again, never fails, and no approval fails on a file a reader holds open.
    /// </summary>
    [Test]
    public void ReadsDuringDecisions_NeverMeetAFolderHalfMoved()
    {
        var library = SkillLibrary.Read(_skills, AnsweringRunner.Of("2"));
        using var deciding = new CancellationTokenSource();
        var failures = new List<Exception>();
        bool approvedOnce = false;

        var reading = Task.Run(() =>
        {
            while (!deciding.IsCancellationRequested)
            {
                try
                {
                    _ = library.HashOf("line-count");
                    _ = library.Drafts;
                    library.Reload();
                }
                catch (Exception failure)
                {
                    lock (failures) failures.Add(failure);
                }
            }
        });
        // Once approved, the skill reads as approved even while a newer version replaces it.
        var checking = Task.Run(() =>
        {
            while (!deciding.IsCancellationRequested)
            {
                if (!Volatile.Read(ref approvedOnce) || library.IsApproved("line-count")) continue;
                lock (failures) failures.Add(new InvalidOperationException("an approved skill read as missing"));
            }
        });
        for (int round = 0; round < 60; round++)
        {
            Draft("line-count", round);
            var hash = library.HashOf("line-count")!;
            var decided = library.Approve("line-count", hash.Value);
            Assert.That(decided, Is.EqualTo(SkillDecisionStatus.Decided), $"round {round}");
            Volatile.Write(ref approvedOnce, true);
        }

        deciding.Cancel();
        reading.Wait();
        checking.Wait();

        Assert.That(failures.Select(failure => failure.GetType().Name).Distinct(), Is.Empty);
    }

    /// <summary>
    /// A draft of this name, with many files so moving it takes a moment, written aside and moved in whole, as a
    /// publish lands one.
    /// </summary>
    private void Draft(string name, int round)
    {
        string path = Path.Combine(Path.GetDirectoryName(_skills)!, $"{Path.GetFileName(_skills)}-{round}");
        Directory.CreateDirectory(Path.Combine(path, "scripts"));
        File.WriteAllText(Path.Combine(path, "SKILL.md"),
            $"---\nname: {name}\ndescription: Counts.\nmetadata:\n  script: scripts/run.py\n---\n# Count\n");
        File.WriteAllText(Path.Combine(path, "parameters.schema.json"), """{ "type": "object", "properties": {} }""");
        File.WriteAllText(Path.Combine(path, "scripts", "run.py"), "print(1)");
        for (int helper = 0; helper < 20; helper++)
            File.WriteAllText(Path.Combine(path, "scripts", $"helper{helper}.py"), $"TOTAL = {round}");

        Directory.CreateDirectory(Path.Combine(_skills, "drafts"));
        Directory.Move(path, Path.Combine(_skills, "drafts", name));
    }
}
