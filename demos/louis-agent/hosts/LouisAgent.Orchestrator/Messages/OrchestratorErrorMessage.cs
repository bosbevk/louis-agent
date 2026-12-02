using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Orchestrator.Messages.Holes.Startup;

namespace LouisAgent.Orchestrator.Messages;

/// <summary>The orchestrator's exception messages.</summary>
public enum OrchestratorErrorMessage
{
    [Description("No runbooks for '{Service}': {Directory} does not exist.")]
    [Holes(typeof(NoRunbooksHoles))]
    NoRunbooks,

    [Description("Orchestrator:ServiceRoot is required: the service's git repository.")]
    ServiceRootRequired,
}
