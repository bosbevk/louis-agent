using System.Text.Json;

namespace LouisAgent.SessionStream.Wire.Requests.Skills;

/// <summary>A skill the model drafted, sent to the skills' owner to prove and keep.</summary>
/// <param name="Name">The skill's name, which becomes its folder.</param>
/// <param name="SkillFile">The <c>SKILL.md</c> as written.</param>
/// <param name="Parameters">The parameters' JSON Schema, a JSON object.</param>
/// <param name="Script">The script, written to the path the header names.</param>
/// <param name="Example">One call's arguments, run to prove the skill.</param>
public sealed record SkillDraftRequest(
    string Name,
    string SkillFile,
    JsonElement Parameters,
    string Script,
    JsonElement Example);
