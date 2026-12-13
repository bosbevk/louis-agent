namespace LouisAgent.Packs.Triage.Messages.Holes.Departments;

/// <summary>The department name that was refused, and the file it was read from.</summary>
public sealed record BadDepartmentHoles(string Name, string File);
