using System.Text.Json;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Sessions.Replay;

namespace LouisAgent.Core.Tests.Sessions.Replay;

/// <summary>
/// A session's replay settings belong to its flow, as its user's place does, and a sub-session is sent them.
/// </summary>
public class SessionReplayTests
{
    /// <summary>Settings used inside others give the outer ones back when they end.</summary>
    [Test]
    public void Use_RestoresThePreviousValue()
    {
        Assert.That(SessionReplay.Current, Is.Null);
        var outer = new SessionReplay(WebReplayMode.Record, "run_1:a:1/bobotie", false);
        var inner = new SessionReplay(WebReplayMode.Replay, "run_0:a:1/bobotie", false);

        using (SessionReplay.Use(outer))
        {
            using (SessionReplay.Use(inner)) Assert.That(SessionReplay.Current, Is.SameAs(inner));
            Assert.That(SessionReplay.Current, Is.SameAs(outer));
        }

        Assert.That(SessionReplay.Current, Is.Null);
    }

    /// <summary>
    /// A sub-session is sent this flow's settings as the API reads them, and nothing when there are none.
    /// </summary>
    [Test]
    public void ForSubSession_IsThisFlowsSettingsAsTheApiReadsThem_AndNullWithNone()
    {
        Assert.That(SessionReplay.ForSubSession(), Is.Null);

        using (SessionReplay.Use(new SessionReplay(WebReplayMode.Record, "run_1:a:1/bobotie", false)))
            Assert.That(JsonSerializer.Serialize(SessionReplay.ForSubSession(), JsonSerializerOptions.Web),
                Is.EqualTo("""{"web":"record","of":"run_1:a:1/bobotie","model":false}"""));
    }
}
