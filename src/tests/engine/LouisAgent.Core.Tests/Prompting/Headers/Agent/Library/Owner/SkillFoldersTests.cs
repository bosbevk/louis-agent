using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Tests.Prompting.Headers.Agent.Library.Owner;

/// <summary>
/// What in a skills folder counts as a skill, and what a crash left there that goes: a folder whose name starts with a
/// dot is never a skill, and a seeding leftover an hour old is cleared.
/// </summary>
public class SkillFoldersTests
{
    private string _skills = "";

    /// <summary>A skills folder of its own for each test.</summary>
    [SetUp]
    public void MakeTheSkillsFolder() => _skills = Directory.CreateTempSubdirectory("skill-folders-").FullName;

    /// <summary>The folder goes with the test.</summary>
    [TearDown]
    public void RemoveTheSkillsFolder() => Directory.Delete(_skills, recursive: true);

    /// <summary>A folder here holding a SKILL.md.</summary>
    private string Folder(string name)
    {
        string folder = Path.Combine(_skills, name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "SKILL.md"), $"---\nname: {name}\n---\n");
        return folder;
    }

    /// <summary>
    /// A skill's name has no dot, so a folder whose name starts with one, a copy left part way, is never read as one.
    /// </summary>
    [Test]
    public void ADotFolder_IsNeverASkill()
    {
        Folder(".seeding-0123");
        Folder("good");

        Assert.That(SkillFolders.In(_skills).Select(Path.GetFileName), Is.EqualTo(new[] { "good" }));
    }

    /// <summary>
    /// A skill a seeding left half copied an hour ago is cleared at the next start, and one copied just now, which an
    /// upgrade may still be moving in, stays.
    /// </summary>
    [Test]
    public void ASeedingLeftoverAnHourOld_IsCleared_AFreshOneKept()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        string old = Folder(".seeding-old");
        Directory.SetLastWriteTimeUtc(old, clock.GetUtcNow().UtcDateTime.AddHours(-2));
        string fresh = Folder(".seeding-new");

        StagingSweep.Sweep(_skills, clock);

        Assert.Multiple(() =>
        {
            Assert.That(Directory.Exists(old), Is.False);
            Assert.That(Directory.Exists(fresh), Is.True);
        });
    }
}
