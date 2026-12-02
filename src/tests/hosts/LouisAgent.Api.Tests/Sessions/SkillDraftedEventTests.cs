using System.Text.Json;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Api.Sessions;
using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// A turn in which the agent made a skill ends with an event for it, its name and what it does, so the chat shows its
/// card at once; a turn that made none has no such event.
/// </summary>
public class SkillDraftedEventTests
{
    /// <summary>The skills folder, with the draft the tool marks, made fresh for each test.</summary>
    private string _skills = "";

    /// <summary>A tool that drafts the skill as CreateSkill does once its example ran.</summary>
    private sealed class DraftingTools
    {
        /// <summary>Marks the skill as drafted by the turn's chat.</summary>
        [System.ComponentModel.Description("Drafts the skill.")]
        public string Draft()
        {
            TurnTools.Current!.Chat.AwaitDecision("line-count");
            return "drafted";
        }
    }

    /// <summary>Makes the skills folder, with one draft in it.</summary>
    [SetUp]
    public void MakeTheSkillsFolder()
    {
        _skills = Directory.CreateTempSubdirectory("skill-drafted-").FullName;
        string folder = Path.Combine(_skills, "drafts", "line-count");
        Directory.CreateDirectory(Path.Combine(folder, "scripts"));
        const string skillFile = """
                                 ---
                                 name: line-count
                                 description: Counts lines.
                                 metadata:
                                   script: scripts/run.py
                                 ---
                                 Give it a text.

                                 """;
        File.WriteAllText(Path.Combine(folder, "SKILL.md"), skillFile);
        File.WriteAllText(Path.Combine(folder, "scripts", "run.py"), "print(2)");
        File.WriteAllText(Path.Combine(folder, "parameters.schema.json"),
            """{ "type": "object", "properties": { "text": { "type": "string" } } }""");
    }

    /// <summary>Removes the skills folder.</summary>
    [TearDown]
    public void RemoveTheSkillsFolder() => Directory.Delete(_skills, recursive: true);

    /// <summary>The turn that made the skill ends with its event, its name and what it does.</summary>
    [Test]
    public async Task ATurnThatMadeASkill_EndsWithItsEvent()
    {
        var events = await TurnAsync(drafts: true);

        var drafted = events.OfType<SkillDrafted>().ToList();
        Assert.Multiple(() =>
        {
            Assert.That(drafted.Select(skill => skill.Name), Is.EqualTo(new[] { "line-count" }));
            Assert.That(drafted.Single().Description, Is.EqualTo("Counts lines."));
            Assert.That(drafted.Single().Hash, Is.EqualTo(SkillDraftHash.Of("line-count",
                Path.Combine(_skills, "drafts", "line-count")).Value));
            Assert.That(events[^1], Is.TypeOf<MessageStopped>(), "the turn still ends as a turn does");
        });
    }

    /// <summary>A turn that made no skill has no such event.</summary>
    [Test]
    public async Task ATurnThatMadeNone_HasNoSuchEvent() =>
        Assert.That((await TurnAsync(drafts: false)).OfType<SkillDrafted>(), Is.Empty);

    /// <summary>One turn streamed through the API's turn stream, its events read as a chat reads them.</summary>
    private async Task<List<SessionEvent>> TurnAsync(bool drafts)
    {
        var first = drafts
            ? new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("c1", "Draft")]))
            : new ChatResponse(new ChatMessage(ChatRole.Assistant, "nothing to make"));
        var model = new FakeChatClient(_ => first, _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([new DraftingTools()]).WithSkillsDirectory(_skills).Build();
        var session = new AgentSession("sess_drafted", engine, [TestToolset.Web.Wire()], 0, UsageTags.None,
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits());
        Assert.That(session.TryStartTurn(CancellationToken.None, out var turn), Is.True);

        var events = new List<SessionEvent>();
        await foreach (var item in TurnStream.StreamTurnAsync(engine, session, "make one", turn))
            events.Add(SessionEvent.From(item.EventType ?? "", JsonDocument.Parse(item.Data).RootElement.Clone()));
        return events;
    }
}
