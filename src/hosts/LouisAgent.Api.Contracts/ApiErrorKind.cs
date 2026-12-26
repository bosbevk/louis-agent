using System.Text.Json.Serialization;

namespace LouisAgent.Api.Contracts;

/// <summary>
/// What kind of error the API is sending, in the words the web apps and the orchestrator already read. Each kind is
/// named once, here, so a typo can't reach a client and a client never types one. Its wire names are .NET's own
/// attribute, since the contract references no project.
/// </summary>
/// <remarks>
/// Replace Primitive with Object (Fowler): the error's type was a string typed at every refusal, so a misspelt one
/// compiled and went out. As an enum it is checked by the compiler, and its wire text is today's text, so no client
/// sees a change. One member per text on the wire: a 400 and a 415 both say <c>invalid_request_error</c>, so they
/// share <see cref="InvalidRequest"/>, and <c>ApiErrors</c>' methods say which status goes with it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0043-repeated-names-are-enums.md">ADR 0043: repeated names are enums</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
public enum ApiErrorKind
{
    /// <summary>The request asked for something we can't do as asked (a 400, or a 415 for a binary file).</summary>
    [JsonStringEnumMemberName("invalid_request_error")]
    InvalidRequest,

    /// <summary>git refused, and its words go back as the message.</summary>
    [JsonStringEnumMemberName("git_error")]
    Git,

    /// <summary>No key, or the wrong one.</summary>
    [JsonStringEnumMemberName("authentication_error")]
    Authentication,

    /// <summary>The caller may not have this, whatever key it sends (a secret file, a closed portal).</summary>
    [JsonStringEnumMemberName("permission_error")]
    Permission,

    /// <summary>There's nothing by that name.</summary>
    [JsonStringEnumMemberName("not_found_error")]
    NotFound,

    /// <summary>It can't happen now, because something else is going on (a run, a turn, a branch in use).</summary>
    [JsonStringEnumMemberName("conflict_error")]
    Conflict,

    /// <summary>It's too big to send.</summary>
    [JsonStringEnumMemberName("request_too_large")]
    RequestTooLarge,

    /// <summary>Something on our side isn't there or didn't answer (the store, a turn that broke).</summary>
    [JsonStringEnumMemberName("api_error")]
    Api,

    /// <summary>
    /// A visitor past the day's conversations or a chat's messages: a 429, as the model providers name it.
    /// </summary>
    [JsonStringEnumMemberName("rate_limit_error")]
    RateLimit,
}
