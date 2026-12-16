using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Config.Settings;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Prompts;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Api.Testing;
using LouisAgent.Choices;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Sessions.Prompts;

/// <summary>
/// An attached text is cut at the host's length, one rule for what a chat keeps and what the prompt shows: a new
/// attachment, one read back from the store, and the length a host sets in its configuration all keep to it.
/// </summary>
public class AttachmentCutTests
{
    /// <summary>A text that fits is kept whole; a longer one keeps its start, and says how long it was.</summary>
    [Test]
    public void AText_IsKeptWhole_OrCutAtTheHostsLength()
    {
        var limits = new ApiLimits { AttachmentCharacters = 10 };

        var fits = AttachmentCut.Of("short", limits);
        var cut = AttachmentCut.Of(new string('x', 20), limits);

        Assert.That((fits.Kept, fits.IsCut, cut.Kept, cut.Whole, cut.IsCut),
            Is.EqualTo(("short", false, new string('x', 10), 20, true)));
    }

    /// <summary>
    /// A session remembers its attachments by name, whatever the case, keeps the newest, and cuts a long one at the
    /// host's length, so a later turn can still hand an earlier attachment to a subagent.
    /// </summary>
    [Test]
    public async Task ASession_RemembersItsAttachments_ByName_Capped()
    {
        var capped = new ApiLimits { AttachmentCharacters = 10 };
        var session = await AgentSessionsTests.Sessions(apiLimits: capped)
            .CreateAsync(new SessionRequest([TestToolset.Files.Wire()]));

        session.Remember("Verslag.txt", "eerste");
        session.Remember("verslag.txt", "tweede");
        session.Remember("groot.txt", new string('x', 20));

        Assert.That(session.Attachments["VERSLAG.TXT"], Is.EqualTo("tweede"), "names ignore case; the newest wins");
        Assert.That(session.Attachments["groot.txt"], Has.Length.EqualTo(10), "cut at the host's length");
    }

    /// <summary>
    /// A chat read back from the store keeps its attachments to the host's length too: one saved whole is cut as it
    /// is restored, as a new one is when it is sent.
    /// </summary>
    [Test]
    public async Task ARestoredChat_KeepsItsAttachments_ToTheHostsLength()
    {
        var store = new InMemorySessionStore();
        var opened = new StoredSession("sess_kept", new SessionRequest([TestToolset.Files.Wire()]),
            DateTimeOffset.UtcNow, "system");
        var sent = new Dictionary<string, string> { ["groot.txt"] = new('x', 20) };
        await store.SaveOpeningAsync(opened);
        await store.AppendTurnAsync(opened.Id, new StoredTurn(1, DateTimeOffset.UtcNow, [], sent, null));
        var capped = new ApiLimits { AttachmentCharacters = 10 };

        var restarted = AgentSessionsTests.Sessions(apiLimits: capped, store: store);
        var restored = await restarted.GetAsync(opened.Id, SessionCaller.Operator);

        Assert.That(restored.Session!.Attachments["groot.txt"], Has.Length.EqualTo(10));
    }

    /// <summary>
    /// A turn is saved with its attachments cut at the host's length too, so the store never keeps more of a file
    /// than a chat can use.
    /// </summary>
    [Test]
    public async Task ASavedTurn_KeepsItsAttachments_ToTheHostsLength()
    {
        var capped = new ApiLimits { AttachmentCharacters = 10 };
        var sessions = AgentSessionsTests.Sessions(apiLimits: capped);
        var session = await sessions.CreateAsync(new SessionRequest([TestToolset.Files.Wire()]));
        var sent = new SendMessageRequest("read it", [new AttachmentRequest("groot.txt", new string('x', 20))]);

        var save = sessions.TurnSaveFor(session, sent);

        Assert.That(save!.Attachments["groot.txt"], Has.Length.EqualTo(10));
    }

    /// <summary>
    /// The attachment length a host sets in <c>Api:Limits</c> reaches the sessions the API makes: bound at start,
    /// handed to the sessions, and kept by the chat.
    /// </summary>
    [Test]
    public async Task TheHostsConfiguredAttachmentLength_ReachesItsChats()
    {
        await using var app = ApiTestHost.Build("key", services: (builder, _) =>
            builder.Configuration[$"{ApiSettingsBinding.LimitsSection}:AttachmentCharacters"] = "10");
        var sessions = app.Services.GetRequiredService<AgentSessions>();

        var session = await sessions.CreateAsync(new SessionRequest([TestToolset.Files.Wire()]));
        session.Remember("groot.txt", new string('x', 20));

        Assert.That(session.Attachments["groot.txt"], Has.Length.EqualTo(10));
    }
}
