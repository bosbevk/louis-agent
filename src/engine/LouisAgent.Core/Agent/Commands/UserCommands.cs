using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Messages.Holes.Drafts;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Prompting.Headers.Agent;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using LouisAgent.Core.Usage.Reports;

namespace LouisAgent.Core.Agent.Commands;

/// <summary>
/// What the user types that the model never sees: /skills, /approve &lt;Name&gt;, /reject &lt;Name&gt; and /usage,
/// answered from the skills the agent made and the session's usage. /approve and /reject are the chat's buttons'
/// decision, taken through the same <see cref="SkillDecisions"/>.
/// </summary>
/// <param name="library">The skills the agent made, drafts and approved, read when first needed.</param>
/// <param name="decisions">The one operation that decides about a draft, for the buttons and these commands.</param>
/// <param name="display">The currency /usage shows costs in, as the engine has it at the time.</param>
internal sealed class UserCommands(
    Func<SkillLibrary> library,
    SkillDecisions decisions,
    Func<DisplayCurrency?> display)
{
    /// <summary>The reply, or null when the input is not one of the commands.</summary>
    /// <param name="input">What the user typed.</param>
    /// <param name="sessionUsage">
    /// The session's usage records so far, for /usage. The host keeps them: the engine serves every session of a host
    /// and doesn't know which one is asking. Null when the host doesn't track usage.
    /// </param>
    /// <param name="chat">
    /// The chat the command was typed in, whose model is told on its next turn what /approve or /reject did; none when
    /// the host doesn't say.
    /// </param>
    public string? Handle(string input, IReadOnlyList<UsageRecord>? sessionUsage, Conversation? chat = null)
    {
        string[] parts = (input ?? "").Trim()
            .Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return null;

        string command = parts[0].ToLowerInvariant();
        string argument = parts.Length > 1 ? parts[1] : "";
        return command switch
        {
            "/skills" => Skills(),
            "/approve" when argument.Length == 0 => MessageText.Format(UserText.ApproveUsage),
            "/reject" when argument.Length == 0 => MessageText.Format(UserText.RejectUsage),
            "/approve" => decisions.Decide(chat, argument, SkillDecision.Approved, library().HashOf(argument)?.Value)
                .Reply,
            "/reject" => decisions.Decide(chat, argument, SkillDecision.Rejected, hash: null).Reply,
            "/usage" => sessionUsage is null
                ? MessageText.Format(UserText.UsageNotTracked)
                : UsageText.Summary(sessionUsage, display()),
            _ => null,
        };
    }

    /// <summary>
    /// The drafts waiting for /approve or /reject, each with the call it was proved with, then the approved
    /// skills.
    /// </summary>
    private string Skills()
    {
        var drafts = library().Drafts;
        var lines = drafts.Count == 0
            ? [MessageText.Format(UserText.NoDraftsWaiting)]
            : drafts.Select(Listed).Prepend(MessageText.Format(UserText.DraftsHeading));
        return string.Join('\n', lines.Append(ApprovedLine(library().Approved)));
    }

    /// <summary>The approved skills' names on one line, or a line saying there are none.</summary>
    private static string ApprovedLine(IReadOnlyList<Skill> approved)
    {
        if (approved.Count == 0) return MessageText.Format(UserText.NoApprovedSkills);

        var names = new ApprovedSkillsListedHoles(string.Join(", ", approved.Select(s => s.Name)));
        return MessageText.Format(UserText.ApprovedSkillsListed, names);
    }

    /// <summary>A draft's line: its name, what it does, and its example.</summary>
    private static string Listed(Skill draft)
    {
        var listed = new DraftListedHoles(draft.Name, draft.Description, SkillExample.TextOf(draft) ?? "");
        return MessageText.Format(UserText.DraftListed, listed);
    }
}
