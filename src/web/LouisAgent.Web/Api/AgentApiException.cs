using System.Net;
using LouisAgent.Api.Contracts;

namespace LouisAgent.Web.Api;

/// <summary>Thrown for an API error; its status lets the page react (401 = key, 404 = session gone).</summary>
public sealed class AgentApiException(HttpStatusCode status, string message) : Exception(message)
{
    /// <summary>The status the reply came with.</summary>
    public HttpStatusCode Status { get; } = status;

    /// <summary>
    /// The kind of error the API said it is; none when the reply named none of the API's kinds, as one from something
    /// in front of it, such as a proxy or a gateway.
    /// </summary>
    public ApiErrorKind? Kind { get; init; }

    /// <summary>
    /// Whether the call was refused because the home or company the person chose is no longer theirs. They are on their
    /// way to choose another, so nothing is sent again or kept to send.
    /// </summary>
    public bool IsChoiceGone { get; init; }
}
