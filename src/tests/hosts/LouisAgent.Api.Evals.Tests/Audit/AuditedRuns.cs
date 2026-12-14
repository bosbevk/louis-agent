using LouisAgent.Testing.Audit;

namespace LouisAgent.Api.Evals.Tests.Audit;

/// <summary>
/// How the audit coverage has the evals host run: the API's key on, which the runner sends as an app does, the host's
/// record kept in a sink of the test's own, and the eval's agent holding the desk's tools.
/// </summary>
/// <param name="ApiKey">The API's key, and the one the run's client sends.</param>
/// <param name="Sink">The host's own record.</param>
internal sealed record AuditedRuns(string ApiKey, InMemoryAuditSink Sink);
