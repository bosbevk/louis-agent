using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Contracts.Info;
using LouisAgent.Choices;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.Web.Access;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Messages;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Usage;

namespace LouisAgent.Web.Api;

/// <summary>
/// How the web apps talk to LouisAgent.Api, which serves them from the same origin: it opens and ends sessions,
/// streams a turn, and reads and posts the apps' own routes, always with the right key.
/// </summary>
/// <remarks>
/// Gateway (Fowler, PoEAA): every call to the API goes through this one class, so the key and the error shape are
/// handled in one place. What it sends and reads is a named record: the opening the session wire's
/// (<see cref="CreateSessionRequest"/>), the message its own (<see cref="MessageBody"/>), the replies the
/// contract's (ADR 0045).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
/// <param name="access">What accounts say of the person; a site without them leaves it out.</param>
public sealed class AgentApi(HttpClient http, ChatSettings settings, IAccountAccess? access = null)
{
    /// <summary>What accounts say of the person, or a site's answers without them.</summary>
    private readonly IAccountAccess _access = access ?? NoAccountAccess.Instance;

    /// <summary>
    /// Whether the home or company the person chose is no longer theirs, so this page sends nothing more.
    /// </summary>
    public bool IsChoiceGone => _access.IsChoiceGone;

    /// <summary>
    /// Opens a session with the toolsets it keeps: one site asks for every available toolset, another only
    /// <c>subagents</c>, since it delegates. The role is its voice (none is the API's default), and the place is
    /// where the user is, only when they shared it.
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
        // A visitor's chat answers only to the secret it is given once, here.
        settings.Secrets.Keep(reply!.SessionId, reply.Secret);
        await MarkMineAsync(reply.SessionId);
        return reply.SessionId;
    }

    /// <summary>
    /// When this browser holds the admin key, tells the API the new session is the admin's own, so the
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

    /// <summary>The exchange rates the API loaded.</summary>
    public Task<RatesTable> GetRatesAsync() => GetAsync<RatesTable>("v1/rates");

    /// <summary>The server's display currency and a symbol for each currency.</summary>
    public Task<RatesDisplay> GetRatesDisplayAsync() => GetAsync<RatesDisplay>("v1/rates/display");

    /// <summary>The sizes the API holds a chat's files and an admin's upload to, checked here before sending.</summary>
    public Task<LimitsReply> GetLimitsAsync() => GetAsync<LimitsReply>("v1/limits", InfoJson.SnakeCase);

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
    /// Sends a message, with the page the visitor is reading when there is one, and hands back the answer's events
    /// as they arrive; says once, before the first, when the server already paced the answer's words.
    /// </summary>
    public async IAsyncEnumerable<SessionEvent> StreamMessageAsync(
        string sessionId, string message, IReadOnlyList<Attachment> attachments, Page? page = null,
        IReadOnlyList<WindowPage>? windows = null, Action? onServerPaced = null, bool carryOn = false,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var body = new MessageBody(message, attachments, page, windows is { Count: > 0 } ? windows : null, carryOn);
        await foreach (var streamEvent in StreamPostAsync($"v1/sessions/{sessionId}/messages", body, onServerPaced,
                           cancellationToken))
            yield return streamEvent;
    }

    /// <summary>
    /// A turn's events as the API streams them for a POST to this address, with this body or none; the page is told
    /// when the server already paced the words.
    /// </summary>
    public async IAsyncEnumerable<SessionEvent> StreamPostAsync(string url, object? body, Action? onServerPaced,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = body is null ? null : JsonContent.Create(body, body.GetType()),
        };

        using var response = await SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        // The server says before the first word whether it already paced them, so the page paces them once.
        if (response.Headers.TryGetValues(ApiHeaders.StreamPaced, out var paced) &&
            paced.Contains(ApiHeaders.StreamPacedOn))
            onServerPaced?.Invoke();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await foreach (var streamEvent in SessionStreamReader.ReadAsync(stream, cancellationToken))
            yield return streamEvent;
    }

    /// <summary>Reads plain text: the admin portal's saved stream events.</summary>
    public async Task<string> GetTextAsync(string url)
    {
        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, url));
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// Reads a file's bytes, such as the people's labels as a zip: through the client, because it carries the admin
    /// key and a plain link can't.
    /// </summary>
    public async Task<byte[]> GetBytesAsync(string url)
    {
        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, url));
        return await response.Content.ReadAsByteArrayAsync();
    }

    /// <summary>Posts to one of an app's own routes and hands back its JSON (the admin portal's runs).</summary>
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
    /// (the admin portal's snake_case, such as an upload's preview).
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
    /// Sends with the right key. If the API says no, it throws <see cref="AgentApiException"/> with the API's own
    /// words. A page whose person's home or company is gone sends nothing, whatever still waits in it.
    /// </summary>
    public async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        HttpCompletionOption completion = HttpCompletionOption.ResponseContentRead,
        CancellationToken cancellationToken = default)
    {
        if (IsChoiceGone)
            throw new AgentApiException(HttpStatusCode.NotFound, MessageText.Format(WebErrorMessage.ChoiceGone))
            {
                IsChoiceGone = true
            };

        // The admin portal's requests carry its own key, the chat's carry the chat's, and a call to a visitor's chat
        // its secret; every request says it is the app's own, which lets a signed-in person's cookie count as a key.
        if (settings.KeyFor(request.RequestUri) is { } key && !string.IsNullOrWhiteSpace(key))
            request.Headers.Add("x-api-key", key);
        if (settings.Secrets.For(request.RequestUri) is { } secret)
            request.Headers.Add(ApiHeaders.ChatSecret, secret);
        request.Headers.Add(ApiHeaders.RequestedWith, ApiHeaders.RequestedWithWeb);
        var response = await http.SendAsync(request, completion, cancellationToken);
        if (response.IsSuccessStatusCode) return response;

        // An error's reply is let go of however the read of its body ends, a cancellation included.
        using (response)
        {
            // A reply that isn't the API's error, such as a proxy's page, has only its status text to show.
            var error = await ReadErrorAsync(response, cancellationToken);
            string message = error?.Message ?? response.ReasonPhrase ?? response.StatusCode.ToString();
            // A type that is none of the API's, as a gateway may send in the same shape, leaves the kind unsaid.
            SettingChoice.TryParse(error?.Type, out ApiErrorKind? kind);
            bool isChoiceGone = await IsAboutTheChoiceAsync(request, response.StatusCode);
            throw new AgentApiException(response.StatusCode, message) { Kind = kind, IsChoiceGone = isChoiceGone };
        }
    }

    /// <summary>
    /// Whether a call wasn't found because the person's home or company is no longer theirs, which accounts are asked
    /// anew. An admin route answers whoever runs the host, whatever they chose, so its 404 is about something else.
    /// </summary>
    private async Task<bool> IsAboutTheChoiceAsync(HttpRequestMessage request, HttpStatusCode status) =>
        status == HttpStatusCode.NotFound && !ChatSettings.IsAdmins(request.RequestUri) &&
        await _access.LeaveIfChoiceIsGoneAsync(wasSending: request.Content is not null);

    /// <summary>
    /// The error the reply holds, its type and its words; none when the reply isn't in the API's error shape.
    /// </summary>
    private static async Task<ApiErrorDetail?> ReadErrorAsync(HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        // A proxy's page or an empty body isn't the API's error shape, and a body that breaks off can't be read. A
        // cancellation is the caller's, and always comes through.
        try
        {
            var error = await response.Content.ReadFromJsonAsync<ApiError>(JsonSerializerOptions.Web,
                cancellationToken);
            return error?.Error;
        }
        catch (Exception unreadable) when (unreadable is JsonException or NotSupportedException or IOException
                                               or HttpRequestException)
        {
            return null;
        }
    }
}
