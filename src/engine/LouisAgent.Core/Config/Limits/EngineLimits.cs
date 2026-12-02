using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Config.Limits;

/// <summary>
/// The limits a host may tune, the <c>Limits</c> section of its configuration, today's values the defaults: a turn's,
/// asking another agent's, the host's own and reading the web's, each part a section of its own
/// (<c>Limits:Turns:ToolRounds</c>). A model's limits are its profile's, in <c>Llm:Profiles</c>.
/// </summary>
/// <remarks>
/// Microsoft's options pattern, as core's settings are: each part checked at start against its ranges, zero and
/// negatives refused, so a host with a limit that can't work stops and names it.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options-validation-generator">Options validation source generator</seealso>
public sealed class EngineLimits
{
    /// <summary>How far one turn may go.</summary>
    [ValidateObjectMembers]
    public TurnLimits Turns { get; set; } = new();

    /// <summary>How far asking another agent may go.</summary>
    [ValidateObjectMembers]
    public DelegationLimits Delegation { get; set; } = new();

    /// <summary>How long the host's own work may take.</summary>
    [ValidateObjectMembers]
    public HostLimits Host { get; set; } = new();

    /// <summary>How much of the web one read may take.</summary>
    [ValidateObjectMembers]
    public WebLimits Web { get; set; } = new();
}
