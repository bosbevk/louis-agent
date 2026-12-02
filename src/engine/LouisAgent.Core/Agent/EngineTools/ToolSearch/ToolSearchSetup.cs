using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Config.ToolSearch;
using LouisAgent.Core.Llm.ToolSearch;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.EngineTools.ToolSearch;

/// <summary>
/// An engine's tool search, set up in one place: the provider's search wraps the model before the turn's pipeline is
/// built, and once the engine's tools are in, it decides which of them wait to be found and adds <c>FindTool</c> when
/// any do.
/// </summary>
/// <remarks>
/// Extract Class (Fowler): the engine's constructor hands this one concern to its own class, as it hands its skills
/// to <c>EngineSkills</c>. The two halves happen at two moments of the constructor, so this keeps what they share,
/// the decision of which tools wait, between them.
/// </remarks>
/// <seealso href="https://refactoring.com/catalog/extractClass.html">Fowler: Extract Class</seealso>
internal sealed class ToolSearchSetup
{
    /// <summary>The provider's way of letting tools wait to be found.</summary>
    private readonly IToolSearch _search;

    /// <summary>Which tools wait, decided once the tools are in.</summary>
    private readonly ToolDeferral _deferral;

    /// <summary>Sets up the search for an engine.</summary>
    /// <param name="search">The provider's search; none sends every tool, as a provider without one.</param>
    /// <param name="mode">Agent:ToolSearch: on, off, or auto past a number of tools.</param>
    /// <param name="kept">The tools the toolsets keep loaded when the rest wait (<c>metadata.loaded</c>).</param>
    public ToolSearchSetup(IToolSearch? search, ToolSearchMode mode, IReadOnlySet<string>? kept)
    {
        _search = search ?? NoToolSearch.Instance;
        _deferral = new ToolDeferral(mode, kept ?? new HashSet<string>());
    }

    /// <summary>The model, its requests marked for the tools that wait.</summary>
    public IChatClient Around(IChatClient model) => _search.Around(model, () => _deferral.Deferred);

    /// <summary>Decides which of the registered tools wait, and adds <c>FindTool</c> when any do.</summary>
    public void Decide(ToolRegistry registry)
    {
        _deferral.Decide(registry.Live.Select(tool => tool.Name), _search.Available);
        if (_deferral.On) registry.AddPublicMethods(new ToolSearchTools(() => TurnTools.Current?.Tools ?? []));
    }
}
