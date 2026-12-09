namespace LouisAgent.Core.Hosting.Messages.Holes;

/// <summary>The model an engine was built for, and the keys of the files beside a prompt it reads first.</summary>
public sealed record PromptFilesForModelHoles(string Model, string Exact, string Family);
