namespace LouisAgent.SessionStream.Wire.Replies;

/// <summary>
/// What a session opened with: its id and time, its toolsets, depth, role, the model and effort it runs on and its
/// lookup agent tool, and the usage tags it puts on every record, and a visitor's chat's secret.
/// </summary>
/// <remarks>
/// Shared: the API writes it, and core's sub-sessions, the browser, the eval runner and the orchestrator
/// read it typed, never a property picked out by name.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
public sealed record SessionCreatedReply(
    string SessionId,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> Toolsets,
    int Depth,
    string? Role,
    string? Identity,
    string? Model,
    string? Effort,
    string? Tool,
    string? Task,
    string? Run,
    string? Service,
    string? Parent)
{
    /// <summary>
    /// A visitor's chat's secret, sent back once as it opens: every later call to the chat carries it in the
    /// <c>X-Chat-Secret</c> header; none for any other chat.
    /// </summary>
    public string? Secret { get; init; }
}
