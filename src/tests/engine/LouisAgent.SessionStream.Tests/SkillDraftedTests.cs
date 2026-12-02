using System.Text.Json;

namespace LouisAgent.SessionStream.Tests;

/// <summary>
/// A skill the agent made in the turn is read as its own event, with its name and what it does, so a chat can show
/// its card with the person's three choices.
/// </summary>
public class SkillDraftedTests
{
    /// <summary>
    /// A drafted skill, as the API streams it, reads with its name, its description and the hash of its version.
    /// </summary>
    [Test]
    public void ADraftedSkill_ReadsAsItsEvent_WithItsNameAndWhatItDoes()
    {
        var data = JsonDocument.Parse(
            """{"type":"skill_drafted","name":"line-count","description":"Counts lines.","hash":"4c0e81fb65e0"}""")
            .RootElement;

        var read = SessionEvent.From("skill_drafted", data.Clone());

        Assert.That(read, Is.TypeOf<SkillDrafted>());
        var drafted = (SkillDrafted)read;
        Assert.Multiple(() =>
        {
            Assert.That(drafted.Name, Is.EqualTo("line-count"));
            Assert.That(drafted.Description, Is.EqualTo("Counts lines."));
            Assert.That(drafted.Hash, Is.EqualTo("4c0e81fb65e0"));
        });
    }
}
