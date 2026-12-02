using LouisAgent.Evals.Files;
using LouisAgent.Evals.Files.Json;
using LouisAgent.Identities.Coding;

namespace LouisAgent.Coding.Tests.Evals;

/// <summary>
/// The skill-traps eval travels in the coding identity's assembly beside its other eval: one conversation that hands
/// the agent a skill with a mistake for each check, to count the calls it takes to a clean draft.
/// </summary>
public class SkillTrapsEvalFileTests
{
    /// <summary>Where the identity's project embeds the file.</summary>
    private const string EvalPath = "agents/louis-agent/skill-traps.eval.json";

    /// <summary>The file is embedded, is the coding agent's, and holds its one conversation.</summary>
    [Test]
    public void TheEvalFile_IsInItsAssembly_AndHoldsItsOneConversation()
    {
        Assert.That(new CodingIdentity().Prompts.GetFileInfo(EvalPath).Exists, Is.True,
            "the identity's project embeds its eval file");

        var eval = Read();

        Assert.That(eval.Agent.ToString(), Is.EqualTo("louis-agent"));
        Assert.That(eval.Conversations.Select(conversation => conversation.Id),
            Is.EqualTo(new[] { "skill-traps-column-total" }));
    }

    /// <summary>
    /// The ask carries a mistake for each check: a name that isn't one, a description with a colon, a script in a
    /// language no runner takes, two parameter types no call can hold, and an example that leaves out the required
    /// argument and gives one the skill doesn't take.
    /// </summary>
    [Test]
    public void TheAsk_HoldsAMistakeForEachCheck()
    {
        string ask = Read().Conversations.Single().Turns.Single().Ask;

        Assert.Multiple(() =>
        {
            Assert.That(ask, Does.Contain("name: Column_Total"));
            Assert.That(ask, Does.Contain("description: \"Adds up a column: "));
            Assert.That(ask, Does.Contain("script: scripts/total.rb"));
            Assert.That(ask, Does.Contain("\"type\": \"list\"").And.Contain("\"type\": \"int\""));
            Assert.That(ask, Does.Contain("{ \"values\": [1.25, 2.5, 3], \"places\": 2 }"));
        });
    }

    /// <summary>The turn checks that the agent called CreateSkill, and that it ran without an error.</summary>
    [Test]
    public void TheTurn_ChecksTheAgentCalledCreateSkill()
    {
        var facts = Read().Conversations.Single().Turns.Single().Facts;
        var usedCreateSkill = new Fact(FactKind.Used, "CreateSkill");

        Assert.That(facts, Does.Contain(usedCreateSkill));
    }

    /// <summary>The eval file, read from the identity's embedded files.</summary>
    private static EvalFile Read()
    {
        using var file = new StreamReader(new CodingIdentity().Prompts.GetFileInfo(EvalPath).CreateReadStream());
        return EvalFileReader.Read(file.ReadToEnd());
    }
}
