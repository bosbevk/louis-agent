using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Questions;

/// <summary>
/// A tool the host's policy asks about every time. It waits for a yes as any asked tool does, and the turn knows by it
/// which questions to mark.
/// </summary>
/// <remarks>
/// Decorator (Gang of Four), on Microsoft.Extensions.AI's <see cref="DelegatingAIFunction"/>, as
/// <see cref="RefusedTool"/> is, so the model reads the tool as it was. It goes only around a tool that already waits
/// for approval, since one it went around by itself would run unasked.
/// </remarks>
/// <param name="waiting">The tool, made to wait for approval.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed class EachTimeTool(ApprovalRequiredAIFunction waiting) : DelegatingAIFunction(waiting);
