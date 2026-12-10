namespace LouisAgent.Web.Evals.Public.Checks;

/// <summary>
/// One thing in a run that keeps it from being published, and where it is: the field's path in the run's JSON, such
/// as <c>conversations[0].repeats[0].turns[0].transcript.calls[1].result</c>.
/// </summary>
/// <param name="Kind">What was found.</param>
/// <param name="Where">The field it is in, as a path through the run's JSON.</param>
public sealed record PublishProblem(PublishProblemKind Kind, string Where);
