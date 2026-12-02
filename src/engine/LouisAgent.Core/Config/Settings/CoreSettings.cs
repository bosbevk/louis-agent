using LouisAgent.Core.Config.Limits;

namespace LouisAgent.Core.Config.Settings;

/// <summary>
/// Core's settings, bound and checked, handed to the host as one value: the agent's, the models' and the limits.
/// </summary>
/// <remarks>
/// A parameter object: whatever core's settings grow to, the host's build takes this one value, so a new section is a
/// new property here rather than a new argument on every way a host is built.
/// </remarks>
/// <seealso href="https://refactoring.com/catalog/introduceParameterObject.html">Fowler: Introduce Parameter Object</seealso>
/// <param name="Agent">The agent's settings.</param>
/// <param name="Llm">The models' settings.</param>
/// <param name="Limits">The limits the host set.</param>
public sealed record CoreSettings(AgentOptions Agent, LlmSettings Llm, EngineLimits Limits);
