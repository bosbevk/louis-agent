using LouisAgent.Evals.Contracts.Runs;

namespace LouisAgent.Evals.Contracts.Api;

/// <summary>
/// What a run is started with: live or a replay, one repeat or three, and the model and effort it plays on, or none
/// for the host's own.
/// </summary>
/// <param name="Kind">Live, which spends money, or a replay of the eval's last live run, which is free.</param>
/// <param name="Repeats">How many times each conversation is played: 1 or 3.</param>
/// <param name="Model">The model word of the pair the run plays on, such as <c>sonnet</c>; none for the host's own.</param>
/// <param name="Effort">The effort word of that pair, such as <c>low</c>; none for the host's own.</param>
public sealed record StartRunRequest(RunKind Kind, int Repeats, string? Model = null, string? Effort = null);
