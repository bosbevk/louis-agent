using System.Text.Json;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Tests.Sessions.Skills;
using LouisAgent.Choices;
using LouisAgent.Core.Agent;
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

    /// <summary>Makes the skills folder, with one draft in it.</summary>
    [SetUp]
    public void MakeTheSkillsFolder()
    {
        _skills = Directory.CreateTempSubdirectory("skill-drafted-").FullName;
        DraftedLineCount.WriteInto(_skills);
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
            .WithToolsets([new DraftedLineCount.Tools()]).WithSkillsDirectory(_skills)
            .WithAudit(InMemoryAuditSink.Shared).Build();
        var session = new AgentSession("sess_drafted", engine, [TestToolset.Web.Wire()], 0, UsageTags.None,
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits());
        Assert.That(session.TryStartTurn(CancellationToken.None, out var turn), Is.True);

        var events = new List<SessionEvent>();
        await foreach (var item in TurnStream.StreamTurnAsync(engine, session, "make one", turn))
            events.Add(SessionEvent.From(item.EventType ?? "", JsonDocument.Parse(item.Data).RootElement.Clone()));
        return events;
    }
}
