using LouisAgent.Core.Prompting.Headers.Agent.Library.Seeding;

namespace LouisAgent.Core.Tests.Prompting.Headers.Agent.Library.Seeding;

/// <summary>
/// The seed is planted once, into a skills folder that has nothing, and is never copied over it again: after that
/// only an upgrade that names the seed's version adds to it, and a skill already there stays as it is.
/// </summary>
public class SkillSeedTests
{
    private string _seed = "";
    private string _skills = "";

    /// <summary>A seed of its own for each test, version 1 with one skill, and an empty skills folder.</summary>
    [SetUp]
    public void MakeTheFolders()
    {
        _seed = Directory.CreateTempSubdirectory("seed-").FullName;
        _skills = Directory.CreateTempSubdirectory("live-skills-").FullName;
        Skill(_seed, "word-count", "print('seed')");
        Skill(_seed, Path.Combine("drafts", "half-made"), "print('draft')");
        File.WriteAllText(Path.Combine(_seed, ".seed"), "1\n");
        File.WriteAllText(Path.Combine(_seed, "README.md"), "# Skills\n");
    }

    /// <summary>The folders go with the test.</summary>
    [TearDown]
    public void RemoveTheFolders()
    {
        Directory.Delete(_seed, recursive: true);
        Directory.Delete(_skills, recursive: true);
    }

    /// <summary>A skill's folder under this root, its script printing this.</summary>
    private static void Skill(string root, string name, string script)
    {
        string folder = Path.Combine(root, name, "scripts");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(root, name, "SKILL.md"), $"---\nname: {Path.GetFileName(name)}\n---\n");
        File.WriteAllText(Path.Combine(folder, "run.py"), script);
    }

    /// <summary>The script of a skill in the live folder.</summary>
    private string ScriptOf(string name) => File.ReadAllText(Path.Combine(_skills, name, "scripts", "run.py"));

    /// <summary>An empty folder gets the seed's skills and its version, and never its drafts.</summary>
    [Test]
    public void AnEmptyFolder_IsSeeded_WithItsVersion_AndNoDrafts()
    {
        new SkillSeed(_seed).PlantUntilSeeded(_skills);

        Assert.Multiple(() =>
        {
            Assert.That(ScriptOf("word-count"), Is.EqualTo("print('seed')"));
            Assert.That(File.ReadAllText(Path.Combine(_skills, ".seed")).Trim(), Is.EqualTo("1"));
            Assert.That(Directory.Exists(Path.Combine(_skills, "drafts", "half-made")), Is.False);
        });
    }

    /// <summary>
    /// A folder seeded once is never seeded again, so a skill a person changed or removed there stays as they left it.
    /// </summary>
    [Test]
    public void ASeededFolder_IsNeverSeededAgain()
    {
        var seed = new SkillSeed(_seed);
        seed.PlantUntilSeeded(_skills);
        File.WriteAllText(Path.Combine(_skills, "word-count", "scripts", "run.py"), "print('approved')");
        Skill(_seed, "line-count", "print('new')");

        seed.PlantUntilSeeded(_skills);

        Assert.Multiple(() =>
        {
            Assert.That(ScriptOf("word-count"), Is.EqualTo("print('approved')"));
            Assert.That(Directory.Exists(Path.Combine(_skills, "line-count")), Is.False);
        });
    }

    /// <summary>
    /// A folder that already holds a skill, though never seeded, isn't written over: it gets only what it lacks.
    /// </summary>
    [Test]
    public void AFolderWithASkill_IsNotSeededOver()
    {
        Skill(_skills, "word-count", "print('mine')");

        new SkillSeed(_seed).PlantUntilSeeded(_skills);

        Assert.That(ScriptOf("word-count"), Is.EqualTo("print('mine')"));
    }

    /// <summary>
    /// A first planting cut off part way, with some of the seed in and no version yet, is finished at the next start:
    /// what is missing goes in, what was planted stays as it is, and the version is written last.
    /// </summary>
    [Test]
    public void AFirstPlantingCutOff_IsFinishedNextStart_KeepingWhatWasPlanted()
    {
        Skill(_seed, "line-count", "print('lines')");
        Skill(_skills, "word-count", "print('changed')");
        File.WriteAllText(Path.Combine(_skills, "README.md"), "# Skills\n");

        new SkillSeed(_seed).PlantUntilSeeded(_skills);

        Assert.Multiple(() =>
        {
            Assert.That(ScriptOf("word-count"), Is.EqualTo("print('changed')"));
            Assert.That(ScriptOf("line-count"), Is.EqualTo("print('lines')"));
            Assert.That(File.ReadAllText(Path.Combine(_skills, ".seed")).Trim(), Is.EqualTo("1"));
        });
    }

    /// <summary>
    /// A version file that holds no whole number, one cut off as it was written, doesn't count as seeded: the seed is
    /// planted and the version written.
    /// </summary>
    [Test]
    public void AVersionFileWithNoWholeNumber_IsPlantedAgain_AndTheVersionWritten()
    {
        File.WriteAllText(Path.Combine(_skills, ".seed"), "");

        new SkillSeed(_seed).PlantUntilSeeded(_skills);

        Assert.Multiple(() =>
        {
            Assert.That(ScriptOf("word-count"), Is.EqualTo("print('seed')"));
            Assert.That(File.ReadAllText(Path.Combine(_skills, ".seed")).Trim(), Is.EqualTo("1"));
        });
    }

    /// <summary>
    /// A planting and an upgrade leave nothing aside: the version is moved into place, never copied there.
    /// </summary>
    [Test]
    public void PlantingAndUpgrading_LeaveNothingAside()
    {
        var seed = new SkillSeed(_seed);
        seed.PlantUntilSeeded(_skills);
        File.WriteAllText(Path.Combine(_seed, ".seed"), "2\n");
        seed.Upgrade(_skills, 2);

        Assert.Multiple(() =>
        {
            Assert.That(Directory.EnumerateFileSystemEntries(_skills, ".seeding-*"), Is.Empty);
            Assert.That(File.ReadAllText(Path.Combine(_skills, ".seed")).Trim(), Is.EqualTo("2"));
        });
    }

    /// <summary>A skill left half copied by a planting cut off is cleared, and never read as a skill.</summary>
    [Test]
    public void ALeftoverOfAPlantingCutOff_IsCleared()
    {
        Skill(_skills, ".seeding-0123", "print('half')");

        new SkillSeed(_seed).PlantUntilSeeded(_skills);

        Assert.Multiple(() =>
        {
            Assert.That(Directory.Exists(Path.Combine(_skills, ".seeding-0123")), Is.False);
            Assert.That(ScriptOf("word-count"), Is.EqualTo("print('seed')"));
        });
    }

    /// <summary>
    /// An upgrade naming the seed's version adds the skills the folder lacks, keeps the ones it has, and records the
    /// version.
    /// </summary>
    [Test]
    public void AnUpgrade_AddsWhatIsMissing_KeepsWhatIsThere_AndRecordsTheVersion()
    {
        var seed = new SkillSeed(_seed);
        seed.PlantUntilSeeded(_skills);
        File.WriteAllText(Path.Combine(_skills, "word-count", "scripts", "run.py"), "print('approved')");
        Skill(_seed, "line-count", "print('new')");
        File.WriteAllText(Path.Combine(_seed, ".seed"), "2\n");

        var seeded = seed.Upgrade(_skills, 2);

        Assert.Multiple(() =>
        {
            Assert.That(seeded!.Added, Is.EqualTo(new[] { "line-count" }));
            Assert.That(seeded.Kept, Is.EqualTo(new[] { "word-count" }));
            Assert.That(ScriptOf("word-count"), Is.EqualTo("print('approved')"));
            Assert.That(ScriptOf("line-count"), Is.EqualTo("print('new')"));
            Assert.That(File.ReadAllText(Path.Combine(_skills, ".seed")).Trim(), Is.EqualTo("2"));
        });
    }

    /// <summary>An upgrade naming a version the seed isn't changes nothing.</summary>
    [Test]
    public void AnUpgrade_NamingAnotherVersion_ChangesNothing()
    {
        Skill(_seed, "line-count", "print('new')");

        var seeded = new SkillSeed(_seed).Upgrade(_skills, 2);

        Assert.Multiple(() =>
        {
            Assert.That(seeded, Is.Null);
            Assert.That(Directory.Exists(Path.Combine(_skills, "line-count")), Is.False);
        });
    }
}
