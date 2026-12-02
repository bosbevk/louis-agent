using LouisAgent.Core.Prompting.Headers.Agent.Library;

namespace LouisAgent.Core.Tests.Prompting.Headers.Agent.Library;

/// <summary>
/// A draft's hash is the version of it a person reads: its name and every file a run carries, its SKILL.md, its
/// parameters, its script and any file beside them. Any byte of those changes it, and the example the agent proved it
/// with doesn't, since the person decides on what the skill does, not on how it was tried.
/// </summary>
public class SkillDraftHashTests
{
    private string _folder = "";

    /// <summary>A draft's folder of its own for each test.</summary>
    [SetUp]
    public void MakeTheDraft()
    {
        _folder = Path.Combine(Directory.CreateTempSubdirectory("skill-hash-").FullName, "word-count");
        Directory.CreateDirectory(Path.Combine(_folder, "scripts"));
        Directory.CreateDirectory(Path.Combine(_folder, "examples"));
        File.WriteAllText(Path.Combine(_folder, "SKILL.md"),
            "---\nname: word-count\ndescription: Counts words.\nmetadata:\n  script: scripts/count.py\n---\n# Count\n");
        File.WriteAllText(Path.Combine(_folder, "parameters.schema.json"),
            """{ "type": "object", "properties": {} }""");
        File.WriteAllText(Path.Combine(_folder, "scripts", "count.py"), "print(2)");
        File.WriteAllText(Path.Combine(_folder, "examples", "example.json"), """{ "arguments": {} }""");
    }

    /// <summary>The draft goes with the test.</summary>
    [TearDown]
    public void RemoveTheDraft() => Directory.Delete(Path.GetDirectoryName(_folder)!, recursive: true);

    /// <summary>The same draft has the same hash, a whole SHA-256 in hex, and its short form is its first 8.</summary>
    [Test]
    public void TheSameDraft_HasTheSameHash()
    {
        var hash = SkillDraftHash.Of("word-count", _folder);

        Assert.Multiple(() =>
        {
            Assert.That(SkillDraftHash.Of("word-count", _folder), Is.EqualTo(hash));
            Assert.That(hash.Value, Does.Match("^[0-9a-f]{64}$"));
            Assert.That(hash.Short, Is.EqualTo(hash.Value[..8]));
        });
    }

    /// <summary>Any byte of the SKILL.md, the parameters or the script changes the hash.</summary>
    [TestCase("SKILL.md")]
    [TestCase("parameters.schema.json")]
    [TestCase("scripts/count.py")]
    public void AByteOfAPart_ChangesIt(string part)
    {
        var before = SkillDraftHash.Of("word-count", _folder);

        File.AppendAllText(Path.Combine(_folder, part), " ");

        Assert.That(SkillDraftHash.Of("word-count", _folder), Is.Not.EqualTo(before));
    }

    /// <summary>
    /// A file added beside the script runs with it, as a module the script imports, so it is part of the version a
    /// person decides on, and changes the hash.
    /// </summary>
    [Test]
    public void AnotherFileOfTheDraft_ChangesIt()
    {
        var before = SkillDraftHash.Of("word-count", _folder);

        File.WriteAllText(Path.Combine(_folder, "scripts", "helper.py"), "TOTAL = 2");

        Assert.That(SkillDraftHash.Of("word-count", _folder), Is.Not.EqualTo(before));
    }

    /// <summary>
    /// A person names a version by the whole hash or its start of 8 characters or more, in either case; a shorter
    /// start, another hash, or none names no version.
    /// </summary>
    [Test]
    public void AVersion_IsNamedByItsHashOrItsFirstEight()
    {
        var hash = SkillDraftHash.Of("word-count", _folder);

        Assert.Multiple(() =>
        {
            Assert.That(hash.IsNamedBy(hash.Value), Is.True);
            Assert.That(hash.IsNamedBy(hash.Short), Is.True);
            Assert.That(hash.IsNamedBy(hash.Short.ToUpperInvariant()), Is.True);
            Assert.That(hash.IsNamedBy(hash.Value[..7]), Is.False);
            Assert.That(hash.IsNamedBy(new string('0', 64)), Is.False);
            Assert.That(hash.IsNamedBy(null), Is.False);
        });
    }

    /// <summary>The name is part of it, so a draft proved under one name is not the same draft under another.</summary>
    [Test]
    public void TheName_ChangesIt() =>
        Assert.That(SkillDraftHash.Of("line-count", _folder), Is.Not.EqualTo(SkillDraftHash.Of("word-count", _folder)));

    /// <summary>
    /// A script the header names outside the draft's folder isn't the draft's and never runs, so the hash reads none
    /// of it, as the draft's check refuses it.
    /// </summary>
    [Test]
    public void AScriptOutsideTheFolder_LeavesItAlone()
    {
        string outside = Path.Combine(Path.GetDirectoryName(_folder)!, "outside.py");
        File.WriteAllText(outside, "print(1)");
        string skillFile = Path.Combine(_folder, "SKILL.md");
        File.WriteAllText(skillFile, File.ReadAllText(skillFile).Replace("scripts/count.py", "../outside.py"));
        var before = SkillDraftHash.Of("word-count", _folder);

        File.WriteAllText(outside, "print(9)");

        Assert.That(SkillDraftHash.Of("word-count", _folder), Is.EqualTo(before));
    }

    /// <summary>The example it was proved with isn't what the person decides on, so the hash leaves it out.</summary>
    [Test]
    public void TheExample_LeavesItAlone()
    {
        var before = SkillDraftHash.Of("word-count", _folder);

        File.WriteAllText(Path.Combine(_folder, "examples", "example.json"), """{ "arguments": { "text": "a" } }""");

        Assert.That(SkillDraftHash.Of("word-count", _folder), Is.EqualTo(before));
    }

    /// <summary>
    /// Text moved from the end of one part to the start of the next is a different draft, since each part's length is
    /// hashed before it.
    /// </summary>
    [Test]
    public void TextMovedBetweenParts_ChangesIt()
    {
        var before = SkillDraftHash.Of("word-count", _folder);

        File.WriteAllText(Path.Combine(_folder, "parameters.schema.json"), """{ "type": "object", "properties": {} """);
        File.WriteAllText(Path.Combine(_folder, "scripts", "count.py"), "}print(2)");

        Assert.That(SkillDraftHash.Of("word-count", _folder), Is.Not.EqualTo(before));
    }
}
