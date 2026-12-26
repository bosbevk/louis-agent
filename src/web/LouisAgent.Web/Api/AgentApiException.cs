using System.Net;

namespace LouisAgent.Web.Api;

/// <summary>Thrown for an API error; its status lets the page react (401 = key, 404 = session gone).</summary>
public sealed class AgentApiException(HttpStatusCode status, string message) : Exception(message)
{
    /// <summary>The status the reply came with.</summary>
    public HttpStatusCode Status { get; } = status;

    /// <summary>
    /// Whether the API itself said no, in its own words, and not something in front of it, such as a proxy.
    /// </summary>
    public bool IsTheApisOwn { get; init; }
}
