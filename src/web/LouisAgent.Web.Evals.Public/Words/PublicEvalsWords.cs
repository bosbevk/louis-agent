using System.Globalization;
using LouisAgent.Web.Evals.Public.Words.Parts;
using LouisAgent.Web.Words;

namespace LouisAgent.Web.Evals.Public.Words;

/// <summary>
/// What the public Evals page says: how an agent is tested, the line over the run it shows, and what it says with no
/// run, and how a day is written on it.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class PublicEvalsWords
{
    /// <summary>Each part's words.</summary>
    public static readonly PartWords<PublicEvalsPart, string> Words = PartWords<PublicEvalsPart, string>.Of(part =>
        part switch
        {
            PublicEvalsPart.PageTitle => "{0} · {1}",
            PublicEvalsPart.PageDescription =>
                """
                How an AI agent is tested before it goes on a website, and one real run of it, misses included.
                """,
            PublicEvalsPart.Name => "Evals",
            PublicEvalsPart.NameInPlainWords => "How an AI agent is tested",
            PublicEvalsPart.TopTopic => "Evals",
            PublicEvalsPart.TopTitle => "How we test the agent you'd put on your site.",
            PublicEvalsPart.TopSummary =>
                """
                An eval is a set of conversations the agent must handle well. Each one is played against the real agent, and every answer is marked. Below is how, then one real run, misses included.
                """,
            PublicEvalsPart.PartsTopic => "How it works",
            PublicEvalsPart.PartsTitle => "What an eval is made of.",
            PublicEvalsPart.VisitorWordsTitle => "A visitor's words",
            PublicEvalsPart.VisitorWordsText =>
                """
                Each conversation is what a visitor might type, turn by turn. They are kept in one file, beside the agent they test.
                """,
            PublicEvalsPart.FactsTitle => "Facts, checked in code",
            PublicEvalsPart.FactsText =>
                """
                Did it use the right tool, answer in time, and never say what it mustn't? Code checks these, so they cost nothing to mark.
                """,
            PublicEvalsPart.JudgeTitle => "A judge, with its reason",
            PublicEvalsPart.JudgeText =>
                """
                A second model marks each plain criterion yes or no, and says why. A person who disagrees can overrule it.
                """,
            PublicEvalsPart.RepeatsTitle => "Several times over",
            PublicEvalsPart.RepeatsText =>
                """
                A model never answers the same way twice. So each conversation is played several times, and it passes only if every time does.
                """,
            PublicEvalsPart.ReplayNote =>
                """
                Every run is recorded as it happens. Played back, a recorded run costs nothing, since the model's and the tools' answers come from the recording.
                """,
            PublicEvalsPart.RunTopic => "A real run",
            PublicEvalsPart.RunTitle => "One run, as it came out.",
            PublicEvalsPart.Snapshot =>
                """
                A published snapshot, not a live test. Its figures count this one run, and another run can score differently. It ran on {0}, on commit {1}. {2}
                """,
            PublicEvalsPart.SnapshotWithoutNote =>
                """
                A published snapshot, not a live test. Its figures count this one run, and another run can score differently. It ran on {0}.
                """,
            PublicEvalsPart.Models => "The agent answered on {0}, and {1} judged it.",
            PublicEvalsPart.Loading => "Reading the run.",
            PublicEvalsPart.NoRun =>
                """
                No run is published here yet. When one is, it shows here, conversation by conversation.
                """,
            PublicEvalsPart.CouldNotRead => "The run couldn't be read just now. Try again in a moment.",
            PublicEvalsPart.ConversationsTopic => "Conversations",
            PublicEvalsPart.ConversationsTitle => "Every conversation, the failed ones first.",
            PublicEvalsPart.ConversationsSummary =>
                """
                Each row says whether the conversation passed and what a visitor asked first. A miss names the first mark it missed, and the figure says how many repeats passed.
                """,
            PublicEvalsPart.ConversationPageTitle => "{0}, a conversation the agent was tested on · {1}",
            PublicEvalsPart.ConversationPageDescription =>
                """
                One conversation an AI agent was tested on, turn by turn, with every mark and the judge's reason.
                """,
            PublicEvalsPart.ConversationTopic => "A conversation",
            PublicEvalsPart.NoConversationToShow =>
                "No run is published here yet, so there is no conversation to show.",
            PublicEvalsPart.BackToEvals => "‹ Back to how the agent is tested",
            PublicEvalsPart.TurnsTopic => "Turn by turn",
            PublicEvalsPart.TurnsTitle => "What was asked, and how each answer was marked.",
            _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
        });

    /// <summary>A part's words with its holes filled, in order, the same in every culture.</summary>
    public static string Fill(PublicEvalsPart part, params object[] holes) =>
        string.Format(CultureInfo.InvariantCulture, Words[part], holes);

    /// <summary>A day in the browser's own time, as a person writes it: "9 December 2026".</summary>
    public static string FormatDay(DateTimeOffset at) =>
        at.ToLocalTime().ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
}
