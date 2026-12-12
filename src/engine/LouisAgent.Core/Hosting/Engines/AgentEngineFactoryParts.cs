using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Hosting.SessionLlms;
using LouisAgent.Core.Pricing.Rates;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Hosting.Engines;

/// <summary>
/// What the engine factory of one instance is made of, which the host assembles once: the model and the settings,
/// the defaults every engine starts from with the host's limits, and what only the factory needs, its services, the
/// rates, the LLM profiles a session may name and the catalogue.
/// </summary>
/// <remarks>
/// The three parts it can't be without come through its constructor, and every other part is an init property with
/// its default, set by name, so each part has one way in (Microsoft's Framework Design Guidelines, constructor
/// design).
/// Introduce Parameter Object (Fowler), holding the engines' defaults by composition: <see cref="EngineDefaults"/> is
/// a whole engine configuration, the one every engine of the instance starts from, so the parts an engine and the
/// factory share are declared once, in <see cref="AgentEngineParts"/>, and a profile changes only its own with
/// <c>with</c>. Some parts are references to things that hold a resource, such as the ledger that writes a file and
/// the recordings' store: the record carries them for the host, owns none of them and never disposes of them, and is
/// never compared, so it holds no resource in ADR 0040's sense.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/en-us/dotnet/standard/design-guidelines/constructor">Microsoft: constructor design</seealso>
/// <seealso href="https://refactoring.com/catalog/introduceParameterObject.html">Fowler: Introduce Parameter Object</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
/// <param name="Model">The instance's model client, without which no engine answers.</param>
/// <param name="Options">The instance's settings, without which no engine is made.</param>
/// <param name="EngineDefaults">
/// The configuration every engine of the instance starts from, whole as the host hands it over, the host's limits
/// among it: among them how many profiles the instance keeps built, past which the least recently used is dropped.
/// </param>
internal sealed record AgentEngineFactoryParts(IChatClient Model, AgentOptions Options, AgentEngineParts EngineDefaults)
{
    /// <summary>The instance's model client; given only to the constructor.</summary>
    public IChatClient Model { get; } = Model;

    /// <summary>The instance's settings; given only to the constructor.</summary>
    public AgentOptions Options { get; } = Options;

    /// <summary>
    /// The configuration every engine of the instance starts from: its tool support, ledger, usage mapping, display
    /// currency, thinking, stale-thinking and tool-search strategies, approval policy, the instance's one recordings
    /// store with its one clock, and the host's limits; given only to the constructor.
    /// </summary>
    public AgentEngineParts EngineDefaults { get; } = EngineDefaults;

    /// <summary>
    /// The name of the instance's model, whose own prompt files an engine on it reads; none reads only the base files.
    /// </summary>
    public string? ModelName { get; init; }

    /// <summary>The host's web, telemetry, discovery and providers; none is core alone.</summary>
    public HostServices Services { get; init; } = HostServices.None;

    /// <summary>The exchange rates the tools convert prices with; none when no rates were loaded.</summary>
    public ExchangeRates? Rates { get; init; }

    /// <summary>The LLM profiles a session may name besides the instance's own model.</summary>
    public IReadOnlyList<SessionLlm> SessionLlms { get; init; } = [];

    /// <summary>The pairs a session may open on, one for each profile; none when the host lists no profile.</summary>
    public ModelPairs Pairs { get; init; } = ModelPairs.From(new LlmSettings());

    /// <summary>The identities and packs this instance can load; core alone when the host names none.</summary>
    public AgentCatalog Catalog { get; init; } = AgentCatalog.CoreOnly;
}
