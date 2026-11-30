namespace LouisAgent.Web.Controls.Now.Parts;

/// <summary>
/// The parts of a /now page's body whose words the page gives the live board: what it says while it waits, when the
/// report was read, and what it says when there is none.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public enum LiveNowPart
{
    /// <summary>What the page says while it waits for its host's answer.</summary>
    Waiting,

    /// <summary>When the report was read, its day and its time.</summary>
    ReadAt,

    /// <summary>What the page says when its host couldn't answer with a report.</summary>
    Unreachable
}
