using System.Text.Json;
using LouisAgent.Abstractions.Drafts;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;
using LouisAgent.Core.Prompting.Headers.Agent.Arguments;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Prompting.Headers.Agent.Reading;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Drafting;
using LouisAgent.Core.Prompting.Messages.Holes.Problems;

namespace LouisAgent.Core.Prompting.Headers.Agent.Drafting;

/// <summary>
/// Makes a draft of a skill the agent wrote, once it is proved aside in four stages: its name, its files read back
/// as a skill, its example checked against its parameters, and the example run. Only a skill that passes is
/// published to <c>drafts/{name}/</c>; otherwise the answer lists every problem of the first stage that has any.
/// </summary>
/// <remarks>
/// Verify, then commit, as a self-improving agent's skill library keeps a skill only once a check confirms it works
/// (Voyager), and Anthropic's skill-creator tests a skill before it is done. Each stage collects all its problems, a
/// Notification, so the model fixes them in one round; a later stage runs only once the earlier ones found nothing,
/// so the script never runs on files or an example that are wrong. The name becomes a folder, so it is held to the
/// Agent Skills spec's shape before anything is written.
/// </remarks>
/// <seealso href="https://arxiv.org/abs/2305.16291">Voyager: an open-ended embodied agent with large language models</seealso>
/// <seealso href="https://agentskills.io/specification">Agent Skills: the specification</seealso>
/// <seealso href="https://martinfowler.com/articles/replaceThrowWithNotification.html">Fowler: replacing throwing exceptions with notification in validations</seealso>
public sealed class SkillDrafting(SkillLibrary library, SkillRunner runner)
{
    /// <summary>The skills folder the library reads, where a draft is proved and published.</summary>
    private readonly string _skillsFolder = library.Folder;

    /// <summary>Where a waiting draft goes while a new one of its name takes its place; no skill is named so.</summary>
    private const string ReplacedFolder = "-replaced";

    /// <summary>The skill drafted and proved, or every problem of the first stage that has any.</summary>
    /// <exception cref="OperationCanceledException">It was stopped through its token, and nothing is kept.</exception>
    public SkillAnswer Draft(SkillDraft draft, CancellationToken cancellationToken = default)
    {
        // The name and the two JSON fields' shape are checked first, together, before anything is written.
        List<DraftProblem> first = [.. NameProblems(draft.Name), .. ShapeProblems(draft)];
        if (first.Count > 0) return Refused(draft.Name, first);

        // Proved in a folder of its own, under its name since a skill's folder carries it, and published only clean.
        string staging = Path.Combine(_skillsFolder, SkillFiles.Staging(Guid.NewGuid().ToString("N")));
        try
        {
            var answer = Prove(Path.Combine(staging, draft.Name), draft, cancellationToken);
            if (!answer.Succeeded) return answer;

            // Stopped just as its example ended: the chat never hears of this draft, so it isn't kept either.
            cancellationToken.ThrowIfCancellationRequested();
            library.Publish(staging, draft.Name, ReplacedFolder);
            return answer;
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }
    }

    /// <summary>The name's problems: not the spec's shape, or an approved or a built-in skill's already.</summary>
    private List<DraftProblem> NameProblems(string name)
    {
        if (!SkillName.IsValid(name))
        {
            var invalid = new SkillNameInvalidHoles(name, SkillName.Longest);
            return [NameProblem(MessageText.Format(SkillToolMessage.SkillNameInvalid, invalid))];
        }

        var problems = new List<DraftProblem>();
        if (library.IsApproved(name))
        {
            var approved = new SkillAlreadyApprovedHoles(name);
            problems.Add(NameProblem(MessageText.Format(SkillToolMessage.SkillAlreadyApproved, approved)));
        }

        // A built-in skill's name stays its own, so the door never finds two skills of one name.
        if (BuiltInSkills.Has(name))
        {
            var builtIn = new SkillNameBuiltInHoles(name);
            problems.Add(NameProblem(MessageText.Format(SkillToolMessage.SkillNameBuiltIn, builtIn)));
        }

        return problems;
    }

    /// <summary>
    /// The parameters or the example that isn't a JSON object, each its own field's problem: sent as text, or left
    /// out or sent as anything else, which is said apart since its cure differs.
    /// </summary>
    private static IEnumerable<DraftProblem> ShapeProblems(SkillDraft draft)
    {
        if (ShapeProblem(draft.Parameters, SkillToolMessage.ParametersSentAsText,
                SkillToolMessage.ParametersNotAnObject) is { } parameters)
            yield return FieldProblem(SkillDraftField.Parameters, parameters);
        if (ShapeProblem(draft.Example, SkillToolMessage.ExampleSentAsText,
                SkillToolMessage.ExampleNotAnObject) is { } example)
            yield return FieldProblem(SkillDraftField.Example, example);
    }

    /// <summary>What is wrong with a field that must be an object; none when it is one.</summary>
    private static SkillToolMessage? ShapeProblem(JsonElement field, SkillToolMessage asText,
        SkillToolMessage notAnObject) => field.ValueKind switch
        {
            JsonValueKind.Object => null,
            JsonValueKind.String => asText,
            _ => notAnObject
        };

    /// <summary>A problem of one field, in its message's words.</summary>
    private static DraftProblem FieldProblem(SkillDraftField field, SkillToolMessage message) =>
        new(MessageText.Format(message)) { Field = field.Wire() };

    /// <summary>The files written and read back, the example checked, then run; its answer either way.</summary>
    private SkillAnswer Prove(string folder, SkillDraft draft, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, PromptFileName.Skill.Wire()), draft.SkillFile);
        // The skill's files are one wire, so the parameters take the example's options: indented, for a person.
        File.WriteAllText(Path.Combine(folder, SkillFiles.ParametersFile),
            JsonSerializer.Serialize(draft.Parameters, SkillExample.Options));
        WriteScript(folder, draft.SkillFile, draft.Script);

        if (SkillReader.Problems(folder) is { Count: > 0 } files) return Refused(draft.Name, files);

        var skill = SkillReader.Read(folder, SkillState.Drafted);
        var example = SkillArguments.Problems(skill.Parameters, draft.Example)
            .Select(problem => problem with { Field = SkillDraftField.Example.Wire() })
            .ToList();
        if (example.Count > 0) return Refused(draft.Name, example);

        var run = runner.Run(skill, draft.Example, cancellationToken);
        if (!run.Succeeded)
        {
            var failed = new ExampleFailedHoles(draft.Name, run.Text);
            var problem = new DraftProblem(MessageText.Format(SkillToolMessage.ExampleFailed, failed))
            {
                Field = SkillDraftField.Script.Wire()
            };
            return Refused(draft.Name, [problem]);
        }

        Keep(folder, draft.Example, run.Text);
        var drafted = new SkillDraftedHoles(draft.Name, run.Text);
        return new SkillAnswer(true, MessageText.Format(SkillToolMessage.SkillDrafted, drafted));
    }

    /// <summary>
    /// The script, at the path the header names, when the header reads and the path is inside the folder; otherwise
    /// nothing is written, and the reader says what is wrong.
    /// </summary>
    private static void WriteScript(string folder, string skillFile, string script)
    {
        string? named;
        try
        {
            named = PromptHeaders.Split(Path.Combine(folder, PromptFileName.Skill.Wire()), skillFile).Header?.Script;
        }
        catch (PromptHeaderException)
        {
            return;
        }

        if (named is null) return;

        string path = Path.GetFullPath(Path.Combine(folder, named));
        if (!path.StartsWith(Path.GetFullPath(folder) + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return;

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, script);
    }

    /// <summary>The example and its answer, beside the skill.</summary>
    private static void Keep(string folder, JsonElement example, string answer)
    {
        string path = Path.Combine(folder, SkillFiles.ExampleFile);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var kept = new SkillExample(example, answer);
        File.WriteAllText(path, JsonSerializer.Serialize(kept, SkillExample.Options));
    }

    /// <summary>A problem with the skill's name.</summary>
    private static DraftProblem NameProblem(string problem) => new(problem) { Field = SkillDraftField.Name.Wire() };

    /// <summary>A draft that wasn't kept, with each of its problems on a line of its own.</summary>
    private static SkillAnswer Refused(string name, IEnumerable<DraftProblem> problems)
    {
        var lines = problems.Select(problem =>
        {
            var listed = new DraftProblemListedHoles(problem.Field ?? "", problem.Problem);
            return MessageText.Format(SkillToolMessage.DraftProblemListed, listed);
        });
        var notKept = new DraftNotKeptHoles(name, string.Join("\n", lines));
        return new SkillAnswer(false, MessageText.Format(SkillToolMessage.DraftNotKept, notKept));
    }
}
