using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Core.Agent.Commands;
using LouisAgent.Core.Agent.EngineTools.Skills;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Prompting.Headers.Agent.Door;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Running;

namespace LouisAgent.Core.Agent.EngineTools;

/// <summary>
/// An engine's own skills, set up in one place: the skills' library, which the host's engines share, the script
/// runners a skill runs with, the door every skill is reached through, the drafting of a new one, the reload, and
/// the commands a person types that the model never sees.
/// </summary>
/// <remarks>
/// Extract Class (Fowler): the engine's constructor hands this one concern to its own class, as it hands a turn to
/// <c>TurnRunner</c>. The library is reached when first used, not when this is made, so an engine that never reaches
/// a skill never reads the folder or asks its owner.
/// </remarks>
/// <seealso href="https://refactoring.com/catalog/extractClass.html">Fowler: Extract Class</seealso>
internal sealed class EngineSkills
{
    /// <summary>The skills, kept by their owner, reached when first needed.</summary>
    private readonly Lazy<ISkillLibrary> _library;

    /// <summary>The door every skill is reached through, the model's <c>UseSkill</c>.</summary>
    private readonly SkillDoorTools _door;

    /// <summary>The drafting of a new skill, the model's <c>CreateSkill</c>.</summary>
    private readonly SkillMakingTools _making;

    /// <summary>Sets up the skills for an engine whose scripts run in this folder.</summary>
    /// <param name="workspaceRoot">Where a skill's script runs.</param>
    /// <param name="library">The skills' library, reached when first needed, maybe shared.</param>
    /// <param name="display">The currency the user commands show a cost in; none shows it as charged.</param>
    /// <param name="limits">The host's limits, of which a skill's script reads how long it may run.</param>
    /// <param name="scripts">The interpreters a skill's script runs with, the same a shell tool's does.</param>
    /// <param name="tools">The engine's tools, as the user commands list them.</param>
    public EngineSkills(string workspaceRoot, Lazy<ISkillLibrary> library, DisplayCurrency? display, HostLimits limits,
        ScriptInterpreters scripts, ToolList tools)
    {
        _library = library;
        var runner = SkillRunner.For(workspaceRoot, scripts, limits);
        var door = new Lazy<SkillDoor>(() => new SkillDoor(_library.Value, runner));
        _door = new SkillDoorTools(() => door.Value);
        _making = new SkillMakingTools(() => _library.Value);
        Reload = new SkillReloadTools(cancellationToken => _library.Value.ReloadAsync(cancellationToken));
        Decisions = new SkillDecisions(() => _library.Value);
        Commands = new UserCommands(() => _library.Value, Decisions, () => display, tools);
    }

    /// <summary>The skills' library, reached on this first call.</summary>
    public ISkillLibrary Library => _library.Value;

    /// <summary>
    /// The person's decision about a skill the agent made, for the chat's buttons and the typed commands.
    /// </summary>
    public SkillDecisions Decisions { get; }

    /// <summary>What the user types that the model never sees.</summary>
    public UserCommands Commands { get; }

    /// <summary>The reload of the skills folder, the model's <c>ReloadSkills</c> and the engine's.</summary>
    public SkillReloadTools Reload { get; }

    /// <summary>
    /// The skill tools the engine registers: the door, with the approved skills listed, drafting and reload.
    /// </summary>
    public AgentSkillTools Tools() =>
        OwnTools.AgentSkills(_door, () => SkillListing.LinesFor(Library.Approved), _making, Reload);
}
