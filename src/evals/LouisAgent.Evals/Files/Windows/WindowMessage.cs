using System.ComponentModel;
using LouisAgent.Core.Delegation.Addresses;

namespace LouisAgent.Evals.Files.Windows;

/// <summary>
/// What the person wrote in an asked agent's own window, as a visitor carries on with a business on its demo page.
/// </summary>
/// <param name="Agent">The agent whose window it was, which an earlier turn asked.</param>
/// <param name="Message">What they wrote there.</param>
public sealed record WindowMessage(
    [property: Description("The address of the agent whose window it was, which an earlier turn asked.")]
    AgentAddress Agent,
    [property: Description("What the person wrote in that agent's own window.")]
    string Message);
