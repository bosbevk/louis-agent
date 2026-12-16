namespace LouisAgent.SiteNow.Reading.Commits;

/// <summary>
/// One commit on main as the page needs it: its subject and the day it was made. Its subject names the item it was
/// for in its scope, <c>feat(f169.7): …</c>, and the commit knows how to read that.
/// </summary>
/// <remarks>
/// Plain string methods read the scope: the type is the letters before the bracket, the scope what stands between
/// the brackets, and a colon follows, with an optional "!" for a breaking change before it, as Conventional Commits
/// writes a subject.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: a regular expression is the last option</seealso>
/// <seealso href="https://www.conventionalcommits.org/en/v1.0.0/">Conventional Commits 1.0.0</seealso>
public sealed record Commit(string Subject, DateOnly Day)
{
    /// <summary>How a scope opens and closes after the commit's type, <c>feat(f169)</c>.</summary>
    private const char ScopeOpen = '(';

    private const char ScopeClose = ')';

    /// <summary>What ends the type and scope, and the mark of a breaking change that may stand before it.</summary>
    private const char SubjectBreak = ':';

    private const char BreakingMark = '!';

    /// <summary>
    /// The item the subject's scope names, upper-cased as the work feed writes it. A subject with no scope, a merge or a
    /// scope that is no item's id, such as <c>docs(roadmap)</c>, names none.
    /// </summary>
    public ItemId? Scope
    {
        get
        {
            int open = Subject.IndexOf(ScopeOpen);
            if (open < 1) return null;
            if (!Subject[..open].All(char.IsAsciiLetter)) return null;

            int close = Subject.IndexOf(ScopeClose, open);
            if (close < 0) return null;
            if (!Subject[(close + 1)..].TrimStart(BreakingMark).StartsWith(SubjectBreak)) return null;

            return ItemId.TryParse(Subject[(open + 1)..close].ToUpperInvariant(), out var id) ? id : null;
        }
    }
}
