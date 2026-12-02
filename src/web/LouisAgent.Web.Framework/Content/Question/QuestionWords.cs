using LouisAgent.Abstractions.Words;
using LouisAgent.Web.Framework.Content.Question.Parts;

namespace LouisAgent.Web.Framework.Content.Question;

/// <summary>
/// What the Overview says of the question behind the framework: how AI agents are best organised. It's a belief
/// still to be measured, so the words say so, and the roadmap holds the experiments.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class QuestionWords
{
    /// <summary>Each part's words.</summary>
    public static readonly PartWords<QuestionPart, string> Words = PartWords<QuestionPart, string>.Of(part =>
        part switch
        {
            QuestionPart.Topic => "The question behind it",
            QuestionPart.Title => "Agents, organised like people.",
            QuestionPart.Summary =>
                """
                Most agents today are built around workflows, and we believe that can't be optimal. Agents should work the way people do. Each has a role, work it owns and decisions it may make, inside a hierarchy. It's a belief, not a result yet. The plan is to measure it on the framework against workflows and single agents, and publish the numbers either way.
                """,
            QuestionPart.RoadmapLink => "The question, and how it's measured",
            _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
        });
}
