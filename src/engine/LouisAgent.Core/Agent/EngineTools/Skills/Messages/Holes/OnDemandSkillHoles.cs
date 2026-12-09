namespace LouisAgent.Core.Agent.EngineTools.Skills.Messages.Holes;

/// <summary>One on-demand skill as the prompt lists it: its name, and the line that says when to read it.</summary>
public sealed record OnDemandSkillHoles(string Name, string Description);
