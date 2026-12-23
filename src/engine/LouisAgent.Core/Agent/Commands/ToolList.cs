using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Messages.Holes.Tools;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Commands;

/// <summary>
/// The chat's tools as a person reads them: each by its name and a few of its own words, under what the program's rule
/// says of it. A tool's name and words may come from another's server, so they never leave their backticks, in a
/// terminal or where a host draws the reply as Markdown.
/// </summary>
/// <param name="live">The engine's tools, as they are at the time.</param>
/// <param name="approvals">The host's rule for which tools run, wait or are refused; none runs every tool.</param>
/// <param name="toolsetNotes">What the toolsets say about themselves at the time; none when nobody asks them.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed class ToolList(
    IReadOnlyList<AITool> live,
    IApprovalPolicy? approvals,
    Func<IReadOnlyList<ToolsetReason>>? toolsetNotes)
{
    /// <summary>
    /// The most cells a row takes: one less than a terminal's usual 80, since what goes on at the start of the next row
    /// could pass for a row of its own.
    /// </summary>
    private const int MostCells = 79;

    /// <summary>The first character of those that may be two cells wide, as a Japanese letter or an emoji is.</summary>
    private const int FirstWideCharacter = 0x1100;

    /// <summary>What words that were cut end with.</summary>
    private const string Cut = "...";

    /// <summary>The headings, in the order they are listed: what waits for the person comes first.</summary>
    private static readonly UserText[] Headings =
        [UserText.ToolsThatWaitHeading, UserText.ToolsThatRunHeading, UserText.ToolsRefusedHeading];

    /// <summary>The tools this chat was first sent, or the engine's when it sent nothing yet, then any notes.</summary>
    /// <param name="chat">The chat the person is in; none when the host doesn't say.</param>
    public string DescribeFor(Conversation? chat)
    {
        var tools = chat?.Tools ?? live;
        // The very gate a turn's tools pass, for whom the chat runs as, so the list can't say anything else than that.
        var gated = approvals is null ? tools : ToolGate.Gate(tools, approvals, TurnIdentity.Current);
        var underHeading = gated.ToLookup(HeadingOf);

        var blocks = Headings.Where(underHeading.Contains).Select(heading => string.Join('\n',
            underHeading[heading].Select(DescribeTool).Prepend(MessageText.Format(heading))));
        if (tools.Count == 0) blocks = [MessageText.Format(UserText.NoTools)];
        // Markdown takes a line right under a tool's row for more of that row, so a blank line ends each block.
        return string.Join("\n\n", blocks.Concat((toolsetNotes?.Invoke() ?? []).Select(DescribeNote)));
    }

    /// <summary>What the program's rule says of a tool that has passed the gate.</summary>
    private static UserText HeadingOf(AITool gated) => gated switch
    {
        RefusedTool => UserText.ToolsRefusedHeading,
        // Asked of the tool and not of its type, since one that was made to wait has others around it by now.
        _ when gated.GetService<ApprovalRequiredAIFunction>() is not null => UserText.ToolsThatWaitHeading,
        _ => UserText.ToolsThatRunHeading
    };

    /// <summary>A tool's row: its name, and as much of what it says of itself as fits beside it.</summary>
    private static string DescribeTool(AITool tool)
    {
        string name = QuoteInBackticks(tool.Name);
        var bare = new ToolListedHoles(name, "");
        int room = MostCells - CountCells(MessageText.Format(UserText.ToolListed, bare));
        if (QuoteWhatFits(tool.Description, room) is { } quoted)
        {
            var listed = new ToolListedHoles(name, quoted);
            return MessageText.Format(UserText.ToolListed, listed);
        }

        var named = new ToolNamedHoles(name);
        return MessageText.Format(UserText.ToolNamed, named);
    }

    /// <summary>
    /// A note on one line, its hidden characters written as codes, which opens with whether the toolset is off.
    /// </summary>
    private static string DescribeNote(ToolsetReason reason)
    {
        string words = VisibleText.Escape(string.Join(' ', WordsOf(reason.Words))).TrimEnd('.');
        if (reason.IsOff)
        {
            var off = new ToolsetOffHoles(words);
            return MessageText.Format(UserText.ToolsetOff, off);
        }

        var note = new ToolsetNoteHoles(words);
        return MessageText.Format(UserText.ToolsetNote, note);
    }

    /// <summary>
    /// The text between backticks, which Markdown draws as it is written. A backtick of its own is written as its code
    /// and a backslash is doubled, so the text can't end early or pass for a code.
    /// </summary>
    private static string QuoteInBackticks(string text) =>
        $"`{VisibleText.Escape(text.Replace(@"\", @"\\")).Replace("`", VisibleText.EscapeCharacter('`'))}`";

    /// <summary>
    /// The first sentence in backticks, or as many whole words of it as fit; none when not even one does.
    /// </summary>
    private static string? QuoteWhatFits(string description, int room)
    {
        string[] words = WordsOf(description);
        int sentence = CountFirstSentence(words);
        if (sentence == 0) return null;

        string whole = QuoteInBackticks(string.Join(' ', words[..sentence]));
        if (CountCells(whole) <= room) return whole;

        return Enumerable.Range(1, sentence)
            .Select(count => QuoteInBackticks($"{string.Join(' ', words[..count])}{Cut}"))
            .TakeWhile(quoted => CountCells(quoted) <= room)
            .LastOrDefault();
    }

    /// <summary>The words of a text, however it breaks its lines.</summary>
    private static string[] WordsOf(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// How many words the first sentence has. A dot before a small letter ends none, as in <c>e.g. a note</c>.
    /// </summary>
    private static int CountFirstSentence(string[] words)
    {
        int last = Array.FindIndex(words, word => word[^1] is '.' or '!' or '?');
        while (last >= 0 && last + 1 < words.Length && char.IsLower(words[last + 1][0]))
            last = Array.FindIndex(words, last + 1, word => word[^1] is '.' or '!' or '?');
        return last < 0 ? words.Length : last + 1;
    }

    /// <summary>The most cells a text takes on a terminal.</summary>
    private static int CountCells(string text) =>
        text.EnumerateRunes().Sum(letter => letter.Value >= FirstWideCharacter ? 2 : 1);
}
