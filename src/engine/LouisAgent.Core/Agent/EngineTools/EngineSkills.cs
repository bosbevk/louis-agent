using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Core.Agent.Commands;
using LouisAgent.Core.Agent.EngineTools.Skills;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Prompting.Headers.Agent.Door;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Running;

namespace LouisAgent.Core.Agent.EngineTools;

/// <summary>
/// An engine's own skills, set up in one place: the skills folder's library, read when first needed, the script
/// runners a skill runs with, the door every skill is reached through, the drafting of a new one, the reload, and
/// the commands a person types that the model never sees.
/// </summary>
/// <remarks>
/// Extract Class (Fowler): the engine's constructor hands this one concern to its own class, as it hands a turn to
/// <c>TurnRunner</c>. The library is read when first used, not when this is made, so an engine that never reaches a
/// skill never reads the folder.
/// </remarks>
/// <seealso href="https://refactoring.com/catalog/extractClass.html">Fowler: Extract Class</seealso>
internal sealed class EngineSkills
{
    /// <summary>The skills in the skills folder, read when first needed.</summary>
    private readonly Lazy<SkillLibrary> _library;

    /// <summary>The door every skill is reached through, the model's <c>UseSkill</c>.</summary>
    private readonly SkillDoorTools _door;

    /// <summary>The drafting of a new skill, the model's <c>CreateSkill</c>.</summary>
    private readonly SkillMakingTools _making;

    /// <summary>Sets up the skills for an engine whose scripts run in this folder.</summary>
    /// <param name="workspaceRoot">Where a skill's script runs.</param>
    /// <param name="skillsDirectory">The skills folder; none leaves no skills.</param>
    /// <param name="display">The currency the user commands show a cost in; none shows it as charged.</param>
    /// <param name="limits">The host's limits, of which a skill's script reads how long it may run.</param>
    /// <param name="scripts">The interpreters a skill's script runs with, the same a shell tool's does.</param>
    public EngineSkills(string workspaceRoot, string? skillsDirectory, DisplayCurrency? display, HostLimits limits,
        ScriptInterpreters scripts)
    {
        string folder = skillsDirectory ?? "";
        _library = new Lazy<SkillLibrary>(() => SkillLibrary.Read(folder));
        var runner = SkillRunner.For(new PythonRunner(workspaceRoot, scripts),
            new PowerShellRunner(workspaceRoot, scripts), new BashRunner(workspaceRoot, scripts), limits);
        var door = new Lazy<SkillDoor>(() => new SkillDoor(_library.Value, runner));
        _door = new SkillDoorTools(() => door.Value);
        _making = new SkillMakingTools(() => new SkillDrafting(_library.Value, runner));
        Reload = new SkillReloadTools(() => _library.Value.Reload());
        Decisions = new SkillDecisions(() => _library.Value);
        Commands = new UserCommands(() => _library.Value, Decisions, () => display);
    }

    /// <summary>The skills folder's library, read on this first call.</summary>
    public SkillLibrary Library => _library.Value;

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
