using System.Text;
using System.Text.Json;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Answers;
using LouisAgent.Core.Config.Models;
using LouisAgent.Evals.Contracts.Transcripts;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Evals.Transcripts;

/// <summary>
/// Writes down what happened in a turn from its stream: the answer as the person read it, its text and the answer a
/// call that asks them carries, each tool call with its result as the agent got it, the turn's error, and what it
/// cost. That is all the facts and the judge read.
/// </summary>
/// <remarks>
/// It reads only this turn's own events. An asked agent's events come nested under the call that asked it
/// (<c>sub_session</c>), and they are that agent's work: the call to it is already among this turn's calls, with
/// its answer as the result, and that is what the facts about another agent read. The events are read as the web's
/// chat reads them (<c>TurnStream</c>), from the shared reader's records. The one thing taken from them is the model
/// and effort each asked agent's own start names, kept on the call that asked it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0007-measure-every-request.md">ADR 0007: measure every request</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
public static class TurnTranscripts
{
    private const string ContentBlock = "content_block";
    private const string ToolUse = "tool_use";
    private const string ToolResult = "tool_result";
    private const string TextDelta = "text_delta";
    private const string Usage = "usage";
    private const string ParagraphBreak = "\n\n";

    /// <summary>
    /// The turn written down: what was asked, its stream's events, how long it took, and the page it was asked on when
    /// it carried one.
    /// </summary>
    public static TurnTranscript Of(string ask, IReadOnlyList<SessionEvent> events, TimeSpan took,
        PageRequest? page = null)
    {
        var blocks = events.OfType<ContentBlockStarted>().Select(start => start.Data.GetProperty(ContentBlock))
            .ToList();
        var results = blocks.Where(block => TypeOf(block) == ToolResult)
            .ToLookup(block => block.GetProperty("tool_use_id").GetString() ?? "");
        var pairs = PairsOfAskedAgents(events);
        var calls = blocks.Where(block => TypeOf(block) == ToolUse)
            .Select(call => CallOf(call, results[call.GetProperty("id").GetString() ?? ""].LastOrDefault(),
                pairs[call.GetProperty("id").GetString() ?? ""].ToList()))
            .ToList();

        // The person reads the text, then the answer a call that asks them carries, as the chat draws it.
        var carried = calls.Select(call => call.Failed ? "" : CarriedOf(call)).ToList();
        var parts = calls.Select((call, at) => PartOf(call, carried[at])).ToList();
        string answer = AnswerOf(WrittenAfterCalls(events).ToList(), carried, parts);
        string? error = events.OfType<ErrorReported>().Select(MessageOf).LastOrDefault();
        var shown = page is null ? null : new PageTranscript(page.Url, page.Title, page.Text);
        return new TurnTranscript(ask, answer, calls, took, error, shown);
    }

    /// <summary>
    /// What the turn cost, from the last usage it reported: on its end, or on its error when it failed. Nobody
    /// could price it, or it reported none: a null cost, never 0.
    /// </summary>
    public static TurnCost CostOf(IReadOnlyList<SessionEvent> events)
    {
        var usage = events.Where(e => e is MessageDelta or ErrorReported)
            .Select(e => e.Data.TryGetProperty(Usage, out var used) ? used : default)
            .LastOrDefault(used => used.ValueKind == JsonValueKind.Object);
        if (usage.ValueKind != JsonValueKind.Object) return TurnCost.None;

        decimal? amount = usage.TryGetProperty("cost", out var cost) && cost.ValueKind == JsonValueKind.Number
            ? cost.GetDecimal()
            : null;
        string? currency = usage.TryGetProperty("currency", out var code) && code.ValueKind == JsonValueKind.String
            ? code.GetString()
            : null;
        return new TurnCost(amount, currency);
    }

    /// <summary>
    /// The pair each asked agent started on, as people say it, under the call that asked it; an agent whose start
    /// names no pair is left out.
    /// </summary>
    private static ILookup<string, string> PairsOfAskedAgents(IReadOnlyList<SessionEvent> events) =>
        events.OfType<SubSessionStreamed>()
            .Where(asked => asked.Inner is MessageStarted)
            .Select(asked => (Call: asked.ToolUseId, Pair: PairOf((MessageStarted)asked.Inner)))
            .Where(asked => asked.Pair is not null)
            .ToLookup(asked => asked.Call, asked => asked.Pair!);

    /// <summary>The pair a start names, as people say it; none when it names half a pair or none.</summary>
    private static string? PairOf(MessageStarted started) =>
        ModelPair.TryParse(started.Model, started.Effort, out var pair) ? pair!.Text : null;

    /// <summary>One tool call with its result, empty when no result came back, and the pairs its asks ran on.</summary>
    private static ToolCallTranscript CallOf(JsonElement call, JsonElement result, List<string> ranOn)
    {
        string tool = call.GetProperty("name").GetString() ?? "";
        string input = call.GetProperty("input").GetRawText();
        var pairs = ranOn.Count == 0 ? null : ranOn;
        if (result.ValueKind != JsonValueKind.Object) return new ToolCallTranscript(tool, input, "", false, pairs);

        return new ToolCallTranscript(tool, input, result.GetProperty("content").GetString() ?? "",
            result.GetProperty("is_error").GetBoolean(), pairs);
    }

    /// <summary>What a call is to the answer: refused, carrying the words the person reads, or other work.</summary>
    private static AnswerPart PartOf(ToolCallTranscript call, string carried)
    {
        if (call.Failed) return AnswerPart.Refused;
        return carried.Length > 0 ? AnswerPart.Carries : AnswerPart.Work;
    }

    /// <summary>The answer a call that asks the person carries in its input; none for any other call.</summary>
    private static string CarriedOf(ToolCallTranscript call)
    {
        using var input = JsonDocument.Parse(call.Input);
        if (input.RootElement.ValueKind != JsonValueKind.Object) return "";
        if (!input.RootElement.TryGetProperty(EndsTurnAttribute.Answer, out var answer)) return "";
        return answer.ValueKind == JsonValueKind.String ? answer.GetString()?.Trim() ?? "" : "";
    }

    /// <summary>
    /// The answer as the chat draws it: the text, then what the calls carried, the text written beside the call read
    /// only when it says more than the call's answer.
    /// </summary>
    private static string AnswerOf(List<(int Calls, string Text)> written, List<string> carried,
        List<AnswerPart> parts)
    {
        string carriedWords = Paragraphs(carried);
        if (carriedWords.Length == 0) return Paragraphs(written.Select(said => said.Text));

        int lastOther = AnswerBeside.FindLastWork(parts) + 1;
        string before = Paragraphs(written.Where(said => said.Calls < lastOther).Select(said => said.Text));
        string beside = Paragraphs(written.Where(said => said.Calls >= lastOther).Select(said => said.Text));
        var both = new AnswerBeside(beside, carriedWords);
        string[] read = both.Kept switch
        {
            AnswerKept.Text => [before, beside],
            AnswerKept.Carried => [before, carriedWords],
            _ => [before, beside, carriedWords]
        };
        return Paragraphs(read);
    }

    /// <summary>Pieces of the answer as the chat draws them, each a paragraph; an empty one draws nothing.</summary>
    private static string Paragraphs(IEnumerable<string> pieces) =>
        string.Join(ParagraphBreak, pieces.Select(words => words.Trim()).Where(words => words.Length > 0));

    /// <summary>Each block of text the turn wrote, whole, with how many of its calls came before it.</summary>
    private static IEnumerable<(int Calls, string Text)> WrittenAfterCalls(IReadOnlyList<SessionEvent> events)
    {
        int calls = 0;
        var block = new StringBuilder();
        foreach (var e in events)
        {
            if (e is ContentBlockStarted start)
            {
                // Any new block ends the text before it: the stream opens one whenever the kind changes.
                if (block.Length > 0) yield return (calls, block.ToString());
                block.Clear();
                if (TypeOf(start.Data.GetProperty(ContentBlock)) == ToolUse) calls++;
            }

            if (e is ContentBlockDelta delta) block.Append(TextOf(delta));
        }

        if (block.Length > 0) yield return (calls, block.ToString());
    }

    /// <summary>The piece of the answer a delta carries; thinking is never part of the answer.</summary>
    private static string TextOf(ContentBlockDelta delta)
    {
        var change = delta.Data.GetProperty("delta");
        return TypeOf(change) == TextDelta ? change.GetProperty("text").GetString() ?? "" : "";
    }

    /// <summary>The failure's own message.</summary>
    internal static string? MessageOf(ErrorReported error) =>
        error.Data.GetProperty("error").GetProperty("message").GetString();

    /// <summary>What kind of block or delta this is.</summary>
    private static string? TypeOf(JsonElement element) =>
        element.TryGetProperty("type", out var type) ? type.GetString() : null;
}
