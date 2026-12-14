using System.Net.Http.Json;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.Testing.Audit;

namespace LouisAgent.Api.Evals.Tests.Audit;

/// <summary>
/// Opens every session the runner asks for with the desk's toolset, which the runner never names, since a session that
/// names none gets only the skills door. A real eval session holds only the skills toolset, so this proves the shared
/// key's principal and the lines' shapes, not that an eval run can call a desk tool.
/// </summary>
/// <remarks>
/// Decorator (Gang of Four) on the test server's handler: only the body that opens a session changes, and the key, the
/// path and everything else the runner sends reach the API as they were.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/decorator">Refactoring.Guru: Decorator</seealso>
internal sealed class DeskToolsHandler(HttpMessageHandler server) : DelegatingHandler(server)
{
    /// <summary>The path a session is opened at.</summary>
    private const string OpenPath = "/v1/sessions";

    /// <summary>Sends the request on, a session's opening with the desk's toolset added.</summary>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        bool opening = request.Method == HttpMethod.Post && request.RequestUri?.AbsolutePath == OpenPath;
        if (opening && request.Content is not null)
        {
            var body = await request.Content.ReadFromJsonAsync<CreateSessionRequest>(SessionJson.SnakeCase,
                cancellationToken);
            request.Content = JsonContent.Create(body! with { Toolsets = [HostAuditTools.ToolsetName] },
                options: SessionJson.SnakeCase);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
