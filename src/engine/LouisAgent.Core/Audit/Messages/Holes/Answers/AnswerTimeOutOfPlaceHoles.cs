namespace LouisAgent.Core.Audit.Messages.Holes.Answers;

/// <summary>The model's call whose decision line says when the person answered where it shouldn't, or doesn't.</summary>
public sealed record AnswerTimeOutOfPlaceHoles(string? Call);
