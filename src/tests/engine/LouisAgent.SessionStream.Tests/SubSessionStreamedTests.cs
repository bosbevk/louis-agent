using System.Text;

namespace LouisAgent.SessionStream.Tests;

/// <summary>
/// An asked agent's events come inside the asker's stream, and say who was asked and which session it answers on, so
/// whoever reads the stream can carry that conversation on in the agent's own window.
/// </summary>
public class SubSessionStreamedTests
{
    /// <summary>The asked agent's first event, as the API sends it inside the guide's stream.</summary>
    private const string Stream = """
        event: sub_session
        data: {"type":"sub_session","tool_use_id":"toolu_1","agent":"seemeeu-guesthouse","event":"message_start","data":{"type":"message_start","message":{"session_id":"sess_child","toolsets":[]}}}

        event: message_start
        data: {"type":"message_start","message":{"toolsets":[]}}


        """;

    /// <summary>The asked agent's event names its address, and its start names the session it answers on.</summary>
    [Test]
    public async Task ItsStart_NamesTheAgent_AndItsSession()
    {
        var events = await Read(Stream);

        var asked = (SubSessionStreamed)events[0];
        Assert.Multiple(() =>
        {
            Assert.That(asked.Agent, Is.EqualTo("seemeeu-guesthouse"));
            Assert.That(((MessageStarted)asked.Inner).SessionId, Is.EqualTo("sess_child"));
            Assert.That(((MessageStarted)events[1]).SessionId, Is.Null, "a start that names no session");
        });
    }

    /// <summary>Every event of the stream, read as the reader reads it.</summary>
    private static async Task<List<SessionEvent>> Read(string stream)
    {
        using var bytes = new MemoryStream(Encoding.UTF8.GetBytes(stream.ReplaceLineEndings("\n")));
        var events = new List<SessionEvent>();
        await foreach (var streamEvent in SessionStreamReader.ReadAsync(bytes, CancellationToken.None))
            events.Add(streamEvent);
        return events;
    }
}
