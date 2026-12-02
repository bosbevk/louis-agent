using LouisAgent.Core.Config;

namespace LouisAgent.Core.Hosting.Messages.Holes.Llms;

/// <summary>A model profile a chat may name, and whether its tools and thinking are on.</summary>
public sealed record SessionLlmLoadedHoles(string Name, LlmOptions Llm, string Tools, string Thinking);
