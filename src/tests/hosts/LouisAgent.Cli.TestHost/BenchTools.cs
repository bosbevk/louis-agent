using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Cli.TestHost;

/// <summary>Tools that do nothing real, so any answer to a question is safe to try.</summary>
/// <param name="clock">Times the slow one; the computer's own, unless a test hands its own.</param>
public sealed class BenchTools(TimeProvider? clock = null)
{
    /// <summary>How long the slow one is busy before it writes its next line.</summary>
    public static readonly TimeSpan Step = TimeSpan.FromSeconds(1);

    /// <summary>What it writes in the end, a write each.</summary>
    private static readonly KeywordLogMessage[] Report =
        [KeywordLogMessage.ReportInOneWrite, KeywordLogMessage.LineByItself, KeywordLogMessage.OneMoreLine];

    /// <summary>Says it paid, and pays nothing. It is marked destructive, so the chat asks first.</summary>
    [Description("Pays an amount.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string Pay([Description("The amount.")] int amount, [Description("What it is for.")] string note = "") =>
        note.Length == 0 ? $"paid {amount}" : $"paid {amount}, with a note of {note.Length} characters";

    /// <summary>
    /// Takes three seconds over nothing. It says so on stderr as it goes and ends with a report there, as a program
    /// that drives a device does.
    /// </summary>
    [Description("Takes a while.")]
    [ToolEffect(ReadOnly = true)]
    public async Task<string> WorkSlowly(CancellationToken cancellationToken)
    {
        for (int step = 0; step < 3; step++)
        {
            await Task.Delay(Step, clock ?? TimeProvider.System, cancellationToken);
            await Console.Error.WriteLineAsync(MessageText.Format(KeywordLogMessage.StillWorking));
        }

        foreach (var part in Report) await Console.Error.WriteLineAsync(MessageText.Format(part));
        return "worked";
    }
}
