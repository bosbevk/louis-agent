using System.Text.Json;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Json;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Contracts.Transcripts;

namespace LouisAgent.Evals.Tests.Runs.Json;

/// <summary>A run's file is read strictly: a field written twice is refused, never read as one of the two.</summary>
public class RunJsonTests
{
    private static readonly DateTimeOffset Started = new(2026, 11, 23, 6, 36, 33, TimeSpan.Zero);

    /// <summary>A run whose agent is written twice is refused, so no reader and no check can see a different one.</summary>
    [Test]
    public void ARunWithAFieldWrittenTwice_IsRefused()
    {
        var model = new ResolvedModel("anthropic", "claude-haiku-5-5", "low");
        var run = new EvalRun("20261123-063633-guide", "guide", "louis-agent-guide", model, null, RunKind.Live, 1,
            Started, []);
        string written = JsonSerializer.Serialize(run, RunJson.Options);
        string twice = $$"""{"agent":"someone-else",{{written.TrimStart()[1..]}}""";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<EvalRun>(twice, RunJson.Options));
    }

    /// <summary>A call written before a run kept the pairs reads, with none, and a call's pairs come back as written.</summary>
    [Test]
    public void ACall_ReadsWithOrWithoutItsPairs()
    {
        const string old = """{"tool":"AskAgent","input":"{}","result":"ok","failed":false}""";
        var kept = new ToolCallTranscript("AskAgent", "{}", "ok", false, ["haiku at low"]);

        var read = JsonSerializer.Deserialize<ToolCallTranscript>(old, RunJson.Options);
        var back = JsonSerializer.Deserialize<ToolCallTranscript>(JsonSerializer.Serialize(kept, RunJson.Options),
            RunJson.Options);

        Assert.That(read!.RanOn, Is.Null);
        Assert.That(back!.RanOn, Is.EqualTo(new[] { "haiku at low" }));
    }
}
