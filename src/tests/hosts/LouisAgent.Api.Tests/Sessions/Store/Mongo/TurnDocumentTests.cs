using System.Text.Json;
using System.Text.Json.Nodes;
using LouisAgent.Api.Sessions.Store.Mongo;
using LouisAgent.Api.Sessions.Store.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Tests.Sessions.Store.Mongo;

/// <summary>
/// A turn as the <c>turns</c> collection keeps it reads back with its tool results as the model was first sent
/// them: a failed result still failed, a string result still a string, a JSON result unchanged, and a second save
/// of a turn read back is the same JSON. No database.
/// </summary>
public class TurnDocumentTests
{
    /// <summary>An exception that was thrown, so it has a stack trace.</summary>
    private static Exception Thrown()
    {
        try
        {
            throw new InvalidOperationException("the disk is full");
        }
        catch (InvalidOperationException error)
        {
            return error;
        }
    }

    /// <summary>A turn whose tools ran: a failed result, a multi-line string result and a JSON result.</summary>
    private static StoredTurn ToolsRan() =>
        new(1, DateTimeOffset.UnixEpoch,
        [
            new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("call_failed", "write")]),
            new ChatMessage(ChatRole.Tool,
            [
                new FunctionResultContent("call_failed", "Error: the disk is full") { Exception = Thrown() },
                new FunctionResultContent("call_plain", "line one\nline two"),
                new FunctionResultContent("call_json", JsonDocument.Parse("""{"count":2}""").RootElement.Clone()),
            ]),
        ],
        new Dictionary<string, string>(), null);

    /// <summary>The turn as it comes back from its document.</summary>
    private static StoredTurn Saved(StoredTurn turn) => TurnDocument.Of("sess_t", turn).ToStored();

    /// <summary>The tool results of a turn, by their call.</summary>
    private static Dictionary<string, FunctionResultContent> Results(StoredTurn turn) =>
        turn.Messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>()
            .ToDictionary(result => result.CallId);

    /// <summary>A failed result comes back failed, with its own text, and one that worked as one.</summary>
    [Test]
    public void AFailedResult_ComesBackFailed()
    {
        var results = Results(Saved(ToolsRan()));

        Assert.Multiple(() =>
        {
            Assert.That(results["call_failed"].Exception, Is.Not.Null);
            Assert.That(results["call_failed"].Exception!.Message, Is.EqualTo("Error: the disk is full"));
            Assert.That(results["call_plain"].Exception, Is.Null);
            Assert.That(results["call_json"].Exception, Is.Null);
        });
    }

    /// <summary>A result that is a string comes back a string, with its line breaks.</summary>
    [Test]
    public void APlainTextResult_ComesBackAsAString()
    {
        var results = Results(Saved(ToolsRan()));

        Assert.Multiple(() =>
        {
            Assert.That(results["call_plain"].Result, Is.EqualTo("line one\nline two"));
            Assert.That(results["call_failed"].Result, Is.EqualTo("Error: the disk is full"));
        });
    }

    /// <summary>A result that is JSON comes back as the same JSON element.</summary>
    [Test]
    public void AJsonResult_ComesBackAsItWas()
    {
        var result = Results(Saved(ToolsRan()))["call_json"].Result;

        Assert.That(result, Is.TypeOf<JsonElement>());
        Assert.That(((JsonElement)result!).GetProperty("count").GetInt32(), Is.EqualTo(2));
    }

    /// <summary>The saved JSON holds the failure as a mark, never the exception's type, message or stack.</summary>
    [Test]
    public void TheSavedJson_HoldsNoExceptionTypeOrStack()
    {
        string json = TurnDocument.Of("sess_t", ToolsRan()).Messages;

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.Not.Contain("InvalidOperationException"));
            Assert.That(json, Does.Not.Contain("StackTrace"));
            Assert.That(json, Does.Not.Contain("TurnDocumentTests"));
            Assert.That(json, Does.Not.Contain("\"exception\""));
        });
    }

    /// <summary>A turn read back and saved again is the same JSON.</summary>
    [Test]
    public void ASecondRoundTrip_IsTheSameJson()
    {
        string first = TurnDocument.Of("sess_t", ToolsRan()).Messages;

        string second = TurnDocument.Of("sess_t", Saved(ToolsRan())).Messages;
        string third = TurnDocument.Of("sess_t", TurnDocument.Of("sess_t", Saved(ToolsRan())).ToStored()).Messages;

        Assert.That((second, third), Is.EqualTo((first, first)));
    }

    /// <summary>The marks and the result read the same in whatever order the properties come.</summary>
    [Test]
    public void TheMarks_ReadInAnyOrder()
    {
        var document = TurnDocument.Of("sess_t", ToolsRan());
        var reversed = new JsonArray();
        foreach (JsonNode? message in JsonNode.Parse(document.Messages)!.AsArray())
            reversed.Add(ReversedResults(message!.DeepClone().AsObject()));

        var rewritten = document with { Messages = reversed.ToJsonString() };
        var results = Results(rewritten.ToStored());

        Assert.Multiple(() =>
        {
            Assert.That(results["call_failed"].Exception, Is.Not.Null);
            Assert.That(results["call_plain"].Result, Is.EqualTo("line one\nline two"));
            Assert.That(results["call_plain"].Exception, Is.Null);
        });
    }

    /// <summary>A message with each content's properties in reverse, its type first as the reader needs.</summary>
    private static JsonObject ReversedResults(JsonObject message)
    {
        var contents = new JsonArray();
        foreach (JsonNode? content in message["contents"]!.AsArray())
        {
            var original = content!.AsObject();
            var type = original.First();
            var copy = new JsonObject { [type.Key] = type.Value!.DeepClone() };
            foreach (var property in original.Skip(1).Reverse())
                copy[property.Key] = property.Value!.DeepClone();
            contents.Add(copy);
        }

        message["contents"] = contents;
        return message;
    }
}
