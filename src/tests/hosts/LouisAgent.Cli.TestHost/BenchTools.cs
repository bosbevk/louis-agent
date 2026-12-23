using LouisAgent.Abstractions.Tools;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Cli.TestHost;

/// <summary>Tools that do nothing real, so any answer to a question is safe to try.</summary>
public sealed class BenchTools
{
    /// <summary>Says it paid, and pays nothing. It is marked destructive, so the chat asks first.</summary>
    [Description("Pays an amount.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string Pay([Description("The amount.")] int amount, [Description("What it is for.")] string note = "") =>
        note.Length == 0 ? $"paid {amount}" : $"paid {amount}, with a note of {note.Length} characters";
}
