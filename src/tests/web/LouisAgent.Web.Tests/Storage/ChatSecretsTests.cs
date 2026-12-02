using System.Net;
using System.Text;
using LouisAgent.Api.Contracts;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Testing;
using LouisAgent.Web.Text;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Tests.Storage;

/// <summary>
/// A visitor's chat answers only to the secret the API gave it as it opened. The browser keeps it with the chat and
/// sends it on every call to that chat, and on no other call.
/// </summary>
public class ChatSecretsTests
{
    /// <summary>The secret a chat's calls carry: its own, under its address, and none anywhere else.</summary>
    [TestCase("v1/sessions/sess_1", "s1")]
    [TestCase("v1/sessions/sess_1/messages", "s1")]
    [TestCase("http://localhost/v1/sessions/sess_1/approvals/continue", "s1")]
    [TestCase("v1/sessions/sess_1?after=2", "s1")]
    [TestCase("v1/sessions/a%20chat/budget", "s2")]
    [TestCase("v1/sessions", null)]
    [TestCase("v1/sessions/sess_9/messages", null)]
    [TestCase("v1/admin/sessions/sess_1/mine", null)]
    [TestCase("v1/rates", null)]
    public void AChatsCalls_CarryItsSecret_AndNoOthers(string address, string? secret)
    {
        var secrets = new ChatSecrets();
        secrets.Keep("sess_1", "s1");
        secrets.Keep("a chat", "s2");

        Assert.That(secrets.For(new Uri(address, UriKind.RelativeOrAbsolute)), Is.EqualTo(secret));
    }

    /// <summary>A chat the API opened for a visitor sends its secret on its own calls, and on no others.</summary>
    [Test]
    public async Task AVisitorsNewChat_SendsItsSecret_OnItsCallsOnly()
    {
        var sent = new List<(string Path, string? Secret)>();
        var api = Api(new ChatSettings(), sent);

        string id = await api.CreateSessionAsync([]);
        await api.CancelAsync(id);
        using var _ = await api.SendAsync(new HttpRequestMessage(HttpMethod.Get, "v1/rates"));

        Assert.That(sent, Is.EqualTo(new[]
        {
            ("/v1/sessions", (string?)null),
            ("/v1/sessions/sess_1/cancel", "s1"),
            ("/v1/rates", (string?)null)
        }));
    }

    /// <summary>
    /// A new chat is kept with its secret, so it is saved with it, and a chat read back from the browser's storage
    /// sends its own secret, in an app that never saw it opened.
    /// </summary>
    [Test]
    public async Task ANewChat_KeepsItsSecret_AndASavedOneSendsIt()
    {
        var sent = new List<(string Path, string? Secret)>();
        var opened = new ChatSettings();
        var opening = Runner(Api(opened, sent), new ChatStore(new RecordingJSRuntime(), opened));
        await opening.StartTurnAsync("Hello", []);
        var reloaded = new ChatSettings();
        var store = new ChatStore(new SavedChats(), reloaded);
        await store.LoadAsync();
        var taking = Runner(Api(reloaded, sent), store);
        taking.Chat = store.Find("sess_kept");

        await taking.StopAsync();

        Assert.Multiple(() =>
        {
            Assert.That(opening.Chat?.Secret, Is.EqualTo("s1"));
            Assert.That(sent.Last(), Is.EqualTo(("/v1/sessions/sess_kept/cancel", (string?)"kept")));
        });
    }

    /// <summary>A browser whose storage holds one visitor's chat, with its secret.</summary>
    private sealed class SavedChats : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => Saved<TValue>(args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args) => Saved<TValue>(args);
    }

    /// <summary>
    /// What the saved browser answers: the chats as the store saves them, and nothing else. It is the test's, not
    /// the browser's, so a call to it is no call into the browser.
    /// </summary>
    private static ValueTask<TValue> Saved<TValue>(object?[]? args)
    {
        object? saved = args is [string key] && key.EndsWith("chats", StringComparison.Ordinal)
            ? """[{"sessionId":"sess_kept","secret":"kept","title":"Kept"}]"""
            : null;
        return ValueTask.FromResult((TValue)saved!);
    }

    /// <summary>A runner over this API and store, which share their settings as a site's do.</summary>
    private static ChatRunner Runner(AgentApi api, ChatStore store) =>
        new(api, store, new ChatText(), () => api.CreateSessionAsync([]));

    /// <summary>The API's client on a stub that opens <c>sess_1</c> with secret <c>s1</c>, noting each call.</summary>
    private static AgentApi Api(ChatSettings settings, List<(string Path, string? Secret)> sent)
    {
        var handler = new StubHandler(request =>
        {
            string path = request.RequestUri!.AbsolutePath;
            sent.Add((path, request.Headers.TryGetValues(ApiHeaders.ChatSecret, out var s) ? s.Single() : null));
            return path == "/v1/sessions"
                ? new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent("""{"session_id":"sess_1","secret":"s1"}""", Encoding.UTF8,
                        "application/json")
                }
                : new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        return new AgentApi(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") }, settings);
    }
}
