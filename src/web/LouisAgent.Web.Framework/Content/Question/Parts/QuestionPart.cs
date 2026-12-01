namespace LouisAgent.Web.Framework.Content.Question.Parts;

/// <summary>
/// The parts of the Overview's band on the question behind the framework, each with its words in
/// <see cref="QuestionWords"/>.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public enum QuestionPart
{
    /// <summary>The small label over the band's heading.</summary>
    Topic,

    /// <summary>The band's heading.</summary>
    Title,

    /// <summary>The words under the heading.</summary>
    Summary,

    /// <summary>The band's link to the roadmap's section on the question.</summary>
    RoadmapLink
}
