using System.ComponentModel;
using System.Text.Json;
using LouisAgent.SessionStream.Wire.Requests.Skills;

namespace LouisAgent.Core.Prompting.Headers.Agent.Drafting;

/// <summary>
/// A skill the model proposes, as one value: its name, its <c>SKILL.md</c>, its parameters, its script and the call
/// that proves it. The model fills it in one tool call, and code checks it before anything is kept.
/// </summary>
/// <param name="Name">The skill's name, which becomes its folder.</param>
/// <param name="SkillFile">The <c>SKILL.md</c> as written.</param>
/// <param name="Parameters">The parameters' JSON Schema, a JSON object.</param>
/// <param name="Script">The script, written to the path the header names.</param>
/// <param name="Example">One call's arguments, run to prove the skill.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed record SkillDraft(
    [property: Description("The skill's name: lowercase letters, digits and hyphens, such as word-count.")]
    string Name,
    [property: Description("""
                           The SKILL.md: YAML front matter with name (the skill's name), description (what it does,
                           then when to use it) and metadata.script (its script's path, such as scripts/count.py, a
                           .py, .ps1 or .sh file), then a body saying how to use it.
                           """)]
    string SkillFile,
    [property: Description("""
                           The parameters, a JSON Schema object: type object, each parameter under properties with its
                           type and description, and the ones a call must give under required.
                           """)]
    [property: JsonObjectValue]
    JsonElement Parameters,
    [property: Description("The script, written to the path metadata.script names.")]
    string Script,
    [property: Description("One example call's arguments, a JSON object of the parameters, run to prove the skill.")]
    [property: JsonObjectValue]
    JsonElement Example)
{
    /// <summary>The draft a host sent the skills' owner, as the model wrote it.</summary>
    public static SkillDraft Of(SkillDraftRequest request) =>
        new(request.Name, request.SkillFile, request.Parameters, request.Script, request.Example);

    /// <summary>This draft as a host sends it to the skills' owner to prove and keep.</summary>
    public SkillDraftRequest Request() => new(Name, SkillFile, Parameters, Script, Example);
}
