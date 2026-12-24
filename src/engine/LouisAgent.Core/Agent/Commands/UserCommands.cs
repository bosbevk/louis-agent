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
/// Answers what the user types that the model never sees, each <see cref="UserCommand"/>. /approve names the version it
/// approves by the hash /skills shows, so the person approves what they read.
/// </summary>
/// <param name="library">The skills the agent made, drafts and approved, read when first needed.</param>
/// <param name="decisions">The one operation that decides about a draft, for the buttons and these commands.</param>
/// <param name="display">The currency /usage shows costs in, as the engine has it at the time.</param>
/// <param name="tools">The chat's tools as /tools lists them.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
internal sealed class UserCommands(
    Func<ISkillLibrary> library,
    SkillDecisions decisions,
    Func<DisplayCurrency?> display,
    ToolList tools)
{
    /// <summary>The reply to a command, typed right or wrong; null when it is a message for the model.</summary>
    /// <param name="input">What the user typed.</param>
    /// <param name="sessionUsage">
    /// The session's usage records so far, for /usage. The host keeps them: the engine serves every session of a host
    /// and doesn't know which one is asking. Null when the host doesn't track usage.
    /// </param>
    /// <param name="chat">
    /// The chat the command was typed in, whose tools /tools lists and whose model is told on its next turn what
    /// /approve or /reject did; none when the host doesn't say.
    /// </param>
    /// <param name="hostHelp">
    /// The host's own lines for the end of /help, such as how to leave it; none when it has nothing to add.
    /// </param>
    /// <param name="cancellationToken">Ends the wait for the skills' owner.</param>
    public async Task<string?> HandleAsync(string input, IReadOnlyList<UsageRecord>? sessionUsage,
        Conversation? chat = null, string? hostHelp = null, CancellationToken cancellationToken = default)
    {
        string[] parts = (input ?? "").Trim()
            .Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return null;

        // The parser also takes a command's name without its slash, and "help me with this" is a message.
        if (!parts[0].StartsWith('/')) return null;
        if (!SettingChoice.TryParse(parts[0], out UserCommand? typed) || typed is not { } command)
            return MistypedCommand.AnswerFor(parts[0], standsAlone: parts.Length == 1);

        string argument = parts.Length > 1 ? parts[1] : "";
        // A skills' owner that can't be reached refuses; the person reads why, and the chat goes on.
        try
        {
            return await AnswerAsync(command, argument, sessionUsage, chat, hostHelp, cancellationToken);
        }
        catch (SkillRefusedException refused)
        {
            return refused.Message;
        }
    }

    /// <summary>The command's reply.</summary>
    private async Task<string> AnswerAsync(UserCommand command, string argument,
        IReadOnlyList<UsageRecord>? sessionUsage, Conversation? chat, string? hostHelp,
        CancellationToken cancellationToken)
    {
        return command switch
        {
            UserCommand.Help => ListCommands(hostHelp),
            UserCommand.Tools => tools.DescribeFor(chat),
            UserCommand.Skills when argument.Length == 0 => await ListSkillsAsync(cancellationToken),
            UserCommand.Skills => await ShowDraftAsync(argument, cancellationToken),
            UserCommand.Approve => await ApproveAsync(chat, argument, cancellationToken),
            UserCommand.Reject when argument.Length == 0 => MessageText.Format(UserText.RejectUsage),
            UserCommand.Reject => (await decisions.DecideAsync(chat, argument, SkillDecision.Rejected, hash: null,
                cancellationToken)).Reply,
            UserCommand.Usage => sessionUsage is null
                ? MessageText.Format(UserText.UsageNotTracked)
                : UsageText.Summary(sessionUsage, display()),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, null),
        };
    }

    /// <summary>Every command's line, then the host's own.</summary>
    private static string ListCommands(string? hostHelp)
    {
        var lines = Enum.GetValues<UserCommand>().Select(command => MessageText.Format(command));
        return string.Join('\n', hostHelp is null ? lines : lines.Append(hostHelp));
    }

    /// <summary>
    /// The draft named and the hash typed after it, approved when the hash names the version waiting; how it is typed
    /// when either is missing, or the hash is too short to name one version.
    /// </summary>
    private async Task<string> ApproveAsync(Conversation? chat, string argument, CancellationToken cancellationToken)
    {
        string[] typed = argument.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (typed is not [var name, { Length: >= ShortHash.Length } hash])
            return MessageText.Format(UserText.ApproveUsage);

        var receipt = await decisions.DecideAsync(chat, name, SkillDecision.Approved, hash, cancellationToken);
        return receipt.Reply;
    }

    /// <summary>
    /// A draft whole, its SKILL.md, its parameters and its script under its short hash, so the person reads what
    /// /approve would approve; when no draft has the name, says so.
    /// </summary>
    private async Task<string> ShowDraftAsync(string name, CancellationToken cancellationToken)
    {
        // The files are read with the hash, in one step, so the hash shown is the version the person reads.
        var shown = await library().ReadDraftAsync(name, (draft, hash) => new DraftShownHoles(name, hash.Short,
            File.ReadAllText(Path.Combine(draft.Folder, PromptFileName.Skill.Wire())),
            SkillFiles.ParametersFile, File.ReadAllText(Path.Combine(draft.Folder, SkillFiles.ParametersFile)),
            Path.GetRelativePath(draft.Folder, draft.Script).Replace('\\', '/'), File.ReadAllText(draft.Script)),
            cancellationToken);
        if (shown is not null) return MessageText.Format(UserText.DraftShown, shown);

        var missing = new NoDraftNamedHoles(name);
        return MessageText.Format(UserText.NoDraftNamed, missing);
    }

    /// <summary>
    /// The drafts waiting for /approve or /reject, each with its short hash and the call it was proved with, then
    /// the approved skills.
    /// </summary>
    private async Task<string> ListSkillsAsync(CancellationToken cancellationToken)
    {
        var drafts = await library().DraftsAsync(cancellationToken);
        var heading = drafts.Count == 0 ? UserText.NoDraftsWaiting : UserText.DraftsHeading;
        var lines = new List<string> { MessageText.Format(heading) };
        foreach (var draft in drafts)
            lines.Add(DescribeDraft(draft, await library().HashOfAsync(draft.Name, cancellationToken)));
        return string.Join('\n', lines.Append(ListApproved(library().Approved)));
    }

    /// <summary>The approved skills' names on one line, or a line saying there are none.</summary>
    private static string ListApproved(IReadOnlyList<Skill> approved)
    {
        if (approved.Count == 0) return MessageText.Format(UserText.NoApprovedSkills);

        var names = new ApprovedSkillsListedHoles(string.Join(", ", approved.Select(s => s.Name)));
        return MessageText.Format(UserText.ApprovedSkillsListed, names);
    }

    /// <summary>A draft's line: its name, its short hash, what it does, and its example.</summary>
    private static string DescribeDraft(Skill draft, SkillDraftHash? hash)
    {
        var listed = new DraftListedHoles(draft.Name, hash?.Short ?? "", draft.Description,
            SkillExample.TextOf(draft) ?? "");
        return MessageText.Format(UserText.DraftListed, listed);
    }
}
