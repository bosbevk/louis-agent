using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Api.Contracts.Info;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace LouisAgent.Web.Api;

/// <summary>
/// How the web apps talk to LouisAgent.Api, which serves them from the same origin: it opens and ends sessions,
/// streams a turn, and reads and posts the apps' own routes, always with the right key.
/// </summary>
/// <remarks>
/// Gateway (Fowler, PoEAA): every call to the API goes through this one class, so the key, the error shape and the
/// streaming switch are handled in one place. What it sends and reads is a named record: the opening the session
/// wire's (<see cref="CreateSessionRequest"/>), the message its own (<see cref="MessageBody"/>), the replies the
/// contract's (ADR 0045).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
public sealed class AgentApi(HttpClient http, ChatSettings settings)
{
    /// <summary>
    /// Opens a session with the toolsets it keeps (F5): one site asks for every available toolset, another only
    /// <c>subagents</c>, since it delegates. The role is its voice (F21; none is the API's default), and the
    /// place is where the user is, only when they shared it (F22).
    /// </summary>
    public async Task<string> CreateSessionAsync(IEnumerable<string> toolsets, string? role = null,
        string? location = null, string? timeZone = null, string? identity = null)
    {
        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Post, "v1/sessions")
        {
            Content = JsonContent.Create(new CreateSessionRequest(null, null, null, [.. toolsets], Location: location,
                TimeZone: timeZone, Role: role, Identity: identity)),
        });
        var reply = await response.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase);
        await MarkMineAsync(reply!.SessionId);
        return reply.SessionId;
    }

    /// <summary>
    /// When this browser holds the admin key, tells the API the new session is the admin's own (FX207), so the
    /// overview can tell the admin's talks from visitors'. A visitor's browser holds no key and says nothing.
    /// </summary>
    private async Task MarkMineAsync(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(settings.AdminKey)) return;
        try
        {
            using var _ =
                await SendAsync(new HttpRequestMessage(HttpMethod.Post, $"v1/admin/sessions/{sessionId}/mine"));
        }
        // An old or wrong key only loses the mark: the chat opens all the same.
        catch (AgentApiException)
        {
        }
    }

    /// <summary>The toolsets this API can load: the ones whose settings are set.</summary>
    public async Task<string[]> ListAvailableToolsetsAsync()
    {
        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, "v1/toolsets"));
        var reply = await response.Content.ReadFromJsonAsync<ToolsetsReply>(InfoJson.SnakeCase);
        return reply!.Toolsets.Where(t => t.Available).Select(t => t.Name).ToArray();
    }

    /// <summary>Stops the session's turn, if one is running.</summary>
    public async Task CancelAsync(string sessionId)
    {
        using var _ = await SendAsync(new HttpRequestMessage(HttpMethod.Post, $"v1/sessions/{sessionId}/cancel"));
    }

    /// <summary>Ends the session on the server; one the server no longer has is fine.</summary>
    public async Task DeleteSessionAsync(string sessionId)
    {
        try
        {
            using var _ = await SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"v1/sessions/{sessionId}"));
        }
        catch (AgentApiException ex) when (ex.Status == HttpStatusCode.NotFound)
        {
            // Already gone on the server; deleting the local copy is all that's left.
        }
    }

    /// <summary>The exchange rates the API loaded (F14).</summary>
    public Task<RatesTable> GetRatesAsync() => GetAsync<RatesTable>("v1/rates");

    /// <summary>The server's display currency and a symbol for each currency (F14).</summary>
    public Task<RatesDisplay> GetRatesDisplayAsync() => GetAsync<RatesDisplay>("v1/rates/display");

    /// <summary>
    /// A visitor's day by their session (F7.1): what they spent today and their limit; none where the site keeps no
    /// budgets, or the session is no visitor's, or the API can't be reached, since the day is only shown, never needed.
    /// </summary>
    public async Task<VisitorBudgetReply?> GetVisitorDayAsync(string sessionId)
    {
        try
        {
            return await GetAsync<VisitorBudgetReply>($"v1/sessions/{Uri.EscapeDataString(sessionId)}/budget",
                BudgetJson.Options);
        }
        catch (Exception ex) when (ex is AgentApiException or HttpRequestException)
        {
            return null;
        }
    }

    /// <summary>Reads JSON from one of a site's own routes.</summary>
    public Task<T> GetAsync<T>(string url) => GetAsync<T>(url, JsonSerializerOptions.Web);

    /// <summary>
    /// Reads a route's reply as its record, with the options of the wire it's on (the admin portal's snake_case).
    /// </summary>
    public async Task<T> GetAsync<T>(string url, JsonSerializerOptions options)
    {
        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, url));
        return await ReadAsync<T>(response, options);
    }

    /// <summary>
    /// Sends a message, with the page the visitor is reading when there is one (F115), and hands back the answer's
    /// events as they arrive; says once, before the first, when the server already paced the answer's words (F156).
    /// </summary>
    public async IAsyncEnumerable<SessionEvent> StreamMessageAsync(
        string sessionId, string message, IReadOnlyList<Attachment> attachments, Page? page = null,
        IReadOnlyList<WindowPage>? windows = null, Action? onServerPaced = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // The browser buffers a reply unless told to stream it, which would hold the whole turn back until its end.
        var request = new HttpRequestMessage(HttpMethod.Post, $"v1/sessions/{sessionId}/messages")
        {
            Content = JsonContent.Create(new MessageBody(message, attachments, page,
                windows is { Count: > 0 } ? windows : null)),
        };
        request.SetBrowserResponseStreamingEnabled(true);

        using var response = await SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        // The server says before the first word whether it already paced them, so the page paces them once (F156).
        if (response.Headers.TryGetValues(ApiHeaders.StreamPaced, out var paced) &&
            paced.Contains(ApiHeaders.StreamPacedOn))
            onServerPaced?.Invoke();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await foreach (var streamEvent in SessionStreamReader.ReadAsync(stream, cancellationToken))
            yield return streamEvent;
    }

    /// <summary>Reads plain text: the admin portal's saved stream events (F27).</summary>
    public async Task<string> GetTextAsync(string url)
    {
        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, url));
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// Reads a file's bytes, such as the people's labels as a zip (F18 step 6a.3): through the client, because it
    /// carries the admin key and a plain link can't.
    /// </summary>
    public async Task<byte[]> GetBytesAsync(string url)
    {
        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, url));
        return await response.Content.ReadAsByteArrayAsync();
    }

    /// <summary>Posts to one of an app's own routes and hands back its JSON (the admin portal's runs, F27).</summary>
    public async Task<JsonElement> PostAsync(string url, object body)
    {
        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(body)
        });
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>
    /// Posts a record to one of an app's own routes and reads the reply as its record, both on the wire's options
    /// (the admin portal's snake_case, such as an upload's preview, F55).
    /// </summary>
    public Task<T> PostAsync<T>(string url, object body, JsonSerializerOptions options) =>
        SendJsonAsync<T>(HttpMethod.Post, url, body, options);

    /// <summary>Replaces what's at one of an app's own routes, such as a form being saved, the same way.</summary>
    public Task<T> PutAsync<T>(string url, object body, JsonSerializerOptions options) =>
        SendJsonAsync<T>(HttpMethod.Put, url, body, options);

    /// <summary>Sends a record and reads the reply as its record, both on the wire's options.</summary>
    private async Task<T> SendJsonAsync<T>(HttpMethod method, string url, object body, JsonSerializerOptions options)
    {
        using var response = await SendAsync(new HttpRequestMessage(method, url)
        {
            Content = JsonContent.Create(body, body.GetType(), options: options)
        });
        return await ReadAsync<T>(response, options);
    }

    /// <summary>
    /// A reply as its record. A web page from a dev server or a proxy isn't JSON, and as an API error a page can show
    /// it, where a thrown JsonException nobody expects would take the whole app down.
    /// </summary>
    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, JsonSerializerOptions options)
    {
        try
        {
            return (await response.Content.ReadFromJsonAsync<T>(options))!;
        }
        catch (JsonException)
        {
            throw new AgentApiException(response.StatusCode, "The API's reply couldn't be read. Is the API running?");
        }
    }

    /// <summary>
    /// Follows a stream of server-sent events whose data is plain text, such as the admin portal's run lines (F27):
    /// each event's type and data.
    /// </summary>
    public async IAsyncEnumerable<(string Type, string Data)> StreamLinesAsync(string url,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.SetBrowserResponseStreamingEnabled(true);
        using var response = await SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await foreach (var item in SseParser.Create(stream).EnumerateAsync(cancellationToken))
            yield return (item.EventType, item.Data);
    }

    /// <summary>
    /// Sends with the right key. If the API says no, it throws <see cref="AgentApiException"/> with the API's own
    /// words.
    /// </summary>
    public async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        HttpCompletionOption completion = HttpCompletionOption.ResponseContentRead,
        CancellationToken cancellationToken = default)
    {
        // The admin portal's requests carry its own key, the chat's carry the chat's (F31); and every request says it
        // is the app's own, which is what lets a signed-in person's cookie count in place of a key (F61.2).
        if (settings.KeyFor(request.RequestUri) is { } key && !string.IsNullOrWhiteSpace(key))
            request.Headers.Add("x-api-key", key);
        request.Headers.Add(ApiHeaders.RequestedWith, ApiHeaders.RequestedWithWeb);
        var response = await http.SendAsync(request, completion, cancellationToken);
        if (response.IsSuccessStatusCode) return response;

        string message = await ReadErrorMessageAsync(response, cancellationToken);
        var status = response.StatusCode;
        response.Dispose();
        throw new AgentApiException(status, message);
    }

    /// <summary>
    /// The words the API sent with its error, or the status text when the reply isn't the API's error.
    /// </summary>
    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        string fallback = response.ReasonPhrase ?? response.StatusCode.ToString();
        // A proxy's page or an empty body isn't the API's error shape; the status text will do then.
        try
        {
            var error = await response.Content.ReadFromJsonAsync<ApiError>(JsonSerializerOptions.Web,
                cancellationToken);
            return error?.Error?.Message ?? fallback;
        }
        catch (Exception)
        {
            return fallback;
        }
    }
}
