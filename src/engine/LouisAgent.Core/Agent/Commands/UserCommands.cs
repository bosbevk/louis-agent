using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Messages.Holes.Drafts;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Headers.Agent;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Reports;
using LouisAgent.SessionStream.Wire.Requests.Skills;

namespace LouisAgent.Core.Agent.Commands;

/// <summary>
/// What the user types that the model never sees: /skills, /skills &lt;Name&gt;, /approve &lt;Name&gt; &lt;Hash&gt;,
/// /reject &lt;Name&gt; and /usage, answered from the skills the agent made and the session's usage. /approve and
/// /reject are the chat's buttons' decision, taken through the same <see cref="SkillDecisions"/>; /approve names the
/// version it approves by the hash /skills shows, so the person approves what they read.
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
            "/skills" when argument.Length == 0 => Skills(),
            "/skills" => Shown(argument),
            "/approve" => Approve(chat, argument),
            "/reject" when argument.Length == 0 => MessageText.Format(UserText.RejectUsage),
            "/reject" => decisions.Decide(chat, argument, SkillDecision.Rejected, hash: null).Reply,
            "/usage" => sessionUsage is null
                ? MessageText.Format(UserText.UsageNotTracked)
                : UsageText.Summary(sessionUsage, display()),
            _ => null,
        };
    }

    /// <summary>
    /// The draft named and the hash typed after it, approved when the hash names the version waiting; how it is typed
    /// when either is missing, or the hash is too short to name one version.
    /// </summary>
    private string Approve(Conversation? chat, string argument)
    {
        string[] typed = argument.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (typed is not [var name, { Length: >= ShortHash.Length } hash])
            return MessageText.Format(UserText.ApproveUsage);

        return decisions.Decide(chat, name, SkillDecision.Approved, hash).Reply;
    }

    /// <summary>
    /// A draft whole, its SKILL.md, its parameters and its script under its short hash, so the person reads what
    /// /approve would approve; when no draft has the name, says so.
    /// </summary>
    private string Shown(string name)
    {
        var hash = library().HashOf(name);
        var draft = library().Drafts.FirstOrDefault(skill => skill.Name == name);
        if (hash is null || draft is null)
        {
            var missing = new NoDraftNamedHoles(name);
            return MessageText.Format(UserText.NoDraftNamed, missing);
        }

        var shown = new DraftShownHoles(name, hash.Short,
            File.ReadAllText(Path.Combine(draft.Folder, PromptFileName.Skill.Wire())),
            SkillFiles.ParametersFile, File.ReadAllText(Path.Combine(draft.Folder, SkillFiles.ParametersFile)),
            Path.GetRelativePath(draft.Folder, draft.Script).Replace('\\', '/'), File.ReadAllText(draft.Script));
        return MessageText.Format(UserText.DraftShown, shown);
    }

    /// <summary>
    /// The drafts waiting for /approve or /reject, each with its short hash and the call it was proved with, then
    /// the approved skills.
    /// </summary>
    private string Skills()
    {
        var drafts = library().Drafts;
        var lines = drafts.Count == 0
            ? [MessageText.Format(UserText.NoDraftsWaiting)]
            : drafts.Select(draft => Listed(draft, library().HashOf(draft.Name)))
                .Prepend(MessageText.Format(UserText.DraftsHeading));
        return string.Join('\n', lines.Append(ApprovedLine(library().Approved)));
    }

    /// <summary>The approved skills' names on one line, or a line saying there are none.</summary>
    private static string ApprovedLine(IReadOnlyList<Skill> approved)
    {
        if (approved.Count == 0) return MessageText.Format(UserText.NoApprovedSkills);

        var names = new ApprovedSkillsListedHoles(string.Join(", ", approved.Select(s => s.Name)));
        return MessageText.Format(UserText.ApprovedSkillsListed, names);
    }

    /// <summary>A draft's line: its name, its short hash, what it does, and its example.</summary>
    private static string Listed(Skill draft, SkillDraftHash? hash)
    {
        var listed = new DraftListedHoles(draft.Name, hash?.Short ?? "", draft.Description,
            SkillExample.TextOf(draft) ?? "");
        return MessageText.Format(UserText.DraftListed, listed);
    }
}
