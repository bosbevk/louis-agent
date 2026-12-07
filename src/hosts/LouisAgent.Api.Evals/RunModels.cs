using LouisAgent.Evals.Contracts.Runs.Models;

namespace LouisAgent.Api.Evals;

/// <summary>
/// The models this host's runs are played on, as it resolved them at start-up: the agent's, which a live run and a
/// replay record, and the judge's, which every run it grades records.
/// </summary>
/// <param name="Agent">The model the host's agent answers on.</param>
/// <param name="Judge">The model the judge marks criteria with.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
public sealed record RunModels(ResolvedModel Agent, ResolvedModel Judge);
