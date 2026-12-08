using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.Turns;

namespace LouisAgent.Api.Tests.Sessions.Skills;

/// <summary>
/// One skill a turn drafts, line-count, its files the same on every run so its hash is too, and the tool that marks it
/// drafted by the turn's chat, as CreateSkill does once its example ran.
/// </summary>
internal static class DraftedLineCount
{
    /// <summary>The draft's name.</summary>
    public const string Name = "line-count";

    /// <summary>The tool a scripted turn calls to draft it.</summary>
    public sealed class Tools
    {
        /// <summary>Marks the skill as drafted by the turn's chat.</summary>
        [System.ComponentModel.Description("Drafts the skill.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Draft()
        {
            TurnTools.Current!.Chat.AwaitDecision(Name);
            return "drafted";
        }
    }

    /// <summary>Writes the draft's folder into these skills, and gives back where it is.</summary>
    public static string WriteInto(string skills)
    {
        string folder = Path.Combine(skills, "drafts", Name);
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
        return folder;
    }
}
