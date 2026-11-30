using System.Net;
using System.Net.Http.Headers;
using System.Text;
using LouisAgent.Api.Contracts;
using LouisAgent.Testing;
using LouisAgent.Web.Api;
using LouisAgent.Web.Storage;

namespace LouisAgent.Web.Testing;

/// <summary>
/// A stub of LouisAgent.Api for a page rendered in a test: fixed JSON for what the apps read at start-up, one session
/// opened on request, the recorded Puls turn streamed for its message, and the code-review app's workspace and git
/// reads answered empty. The API client is the real <see cref="AgentApi"/> over it, so a page's requests go the way
/// they go in a browser, minus the network. No rates: costs show as charged and the currency switcher stays hidden.
/// </summary>
public static class FixtureApi
{
    public const string SessionId = "sess_fixture";

    /// <summary>The client the pages use, on a stub that answers from the fixture.</summary>
    public static AgentApi Client(ChatSettings settings) => Client(settings, out _);

    /// <summary>
    /// The same, with the stub's request log, for a test that checks what was asked of the API; a turn's answer says
    /// the server paced it when the test asks; the first message stops at a budget that asks to go on when the test
    /// asks, the ones after it answered as recorded; and the chat's approvals are busy, as while a turn runs, when the
    /// test asks.
    /// </summary>
    public static AgentApi Client(ChatSettings settings, out StubHandler handler, bool sessionGone = false,
        bool paced = false, bool cutShort = false, bool asksToGoOn = false, bool approvalsBusy = false)
    {
        int messages = 0;
        handler = new StubHandler(request =>
        {
            if (approvalsBusy && request.RequestUri!.AbsolutePath == $"/v1/sessions/{SessionId}/approvals")
                return ApprovalsBusy();
            bool message = request.RequestUri!.AbsolutePath == $"/v1/sessions/{SessionId}/messages";
            bool firstAsks = asksToGoOn && message && messages++ == 0;
            var answer = (sessionGone, cutShort, firstAsks) switch
            {
                (true, _, _) => AnswerSessionGone(request),
                (_, true, _) when message => StreamCutShort(),
                (_, _, true) => StreamAsksToGoOn(),
                _ => Answer(request)
            };
            if (paced && request.RequestUri!.AbsolutePath == $"/v1/sessions/{SessionId}/messages")
                answer.Headers.Add(ApiHeaders.StreamPaced, ApiHeaders.StreamPacedOn);
            return answer;
        });
        return new AgentApi(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") }, settings);
    }

    /// <summary>As the API answers after a restart: the session a chat remembers is gone (404 on a message).</summary>
    /// <summary>The API's 409 for the chat's approvals while a turn runs.</summary>
    private static HttpResponseMessage ApprovalsBusy() => new(HttpStatusCode.Conflict)
    {
        Content = new StringContent(
            """{"type":"error","error":{"type":"conflict","message":"A turn is running."}}""",
            Encoding.UTF8, "application/json"),
    };

    private static HttpResponseMessage AnswerSessionGone(HttpRequestMessage request) =>
        request.RequestUri!.AbsolutePath == $"/v1/sessions/{SessionId}/messages"
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent(
                    """{"type":"error","error":{"type":"not_found_error","message":"No session 'sess_fixture'."}}""",
                    Encoding.UTF8, "application/json"),
            }
            : Answer(request);

    /// <summary>What the API answers for each route the pages call; anything else is a 404.</summary>
    public static HttpResponseMessage Answer(HttpRequestMessage request)
    {
        string path = request.RequestUri!.AbsolutePath;
        bool get = request.Method == HttpMethod.Get, post = request.Method == HttpMethod.Post;
        return (path, get, post) switch
        {
            ($"/v1/sessions/{SessionId}/cancel", _, true) =>
                Json($$"""{"session_id":"{{SessionId}}","cancelled":true}"""),
            ($"/v1/sessions/{SessionId}", _, _) when request.Method == HttpMethod.Delete =>
                Json($$"""{"session_id":"{{SessionId}}","deleted":true}"""),
            ("/v1/model", true, _) => Json("""{"provider":"anthropic","model":"claude-haiku-5-5"}"""),
            ("/v1/roles", true, _) => Json("""
                                           {"default":"louis-agent/voice","agent":["louis-agent/voice","puls/voice-af","puls/voice-en"],
                                            "subagents":["puls.cook"],"lookups":[]}
                                           """),
            ("/v1/toolsets", true, _) => Json("""
                                              {"default":["skills"],"toolsets":[{"name":"files","available":true},{"name":"git","available":true},
                                               {"name":"web","available":true},{"name":"agents","available":true},
                                               {"name":"shops","available":true}]}
                                              """),
            ("/v1/sessions", _, true) =>
                Json($$"""{"session_id":"{{SessionId}}","toolsets":["agents","web"]}"""),
            ($"/v1/sessions/{SessionId}/messages", _, true) => Stream(),
            ($"/v1/sessions/{SessionId}/budget", true, _) => Json("""{"limit_usd":5.00,"spent_usd":0.42}"""),
            ($"/v1/sessions/{SessionId}/budget/ask", true, _) => Json("""{"state":"go_on"}"""),
            ($"/v1/sessions/{SessionId}/budget/ask/go-on", _, true) =>
                new HttpResponseMessage(HttpStatusCode.NoContent),
            ("/v1/git/status", true, _) => Json("""{"branch":"main","files":[],"committed":null}"""),
            ("/v1/git/branches", true, _) => Json("""{"current":"main","branches":[],"message":null}"""),
            ("/v1/git/commits", true, _) => Json("""{"commits":[]}"""),
            ("/v1/workspace/entries", true, _) => Json("""{"path":"","entries":[]}"""),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent(
                    """{"type":"error","error":{"type":"not_found_error","message":"not in the fixture"}}""",
                    Encoding.UTF8, "application/json"),
            },
        };
    }

    /// <summary>A 200 with this body as JSON.</summary>
    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    /// <summary>A 200 streaming the recorded turn.</summary>
    private static HttpResponseMessage Stream()
    {
        var content = new StreamContent(File.OpenRead(SessionStreamFixture.StreamFile));
        content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>A turn stopped before its first request by a budget that asks to go on (F7.3).</summary>
    private static HttpResponseMessage StreamAsksToGoOn()
    {
        const string stopped = """
                               event: message_start
                               data: {"type":"message_start","message":{"session_id":"sess_fixture","role":"assistant","toolsets":["agents","web"],"session_role":null}}

                               event: error
                               data: {"type":"error","error":{"type":"budget_ask_error","message":"This chat has reached its spending limit. Go on to give it one more of its limit."}}


                               """;
        var content = new StringContent(stopped, Encoding.UTF8, "text/event-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>
    /// The recorded turn's stream closing before its end (FX252): everything up to the event that carries the stop
    /// reason, as a connection dropped mid-turn would leave it.
    /// </summary>
    private static HttpResponseMessage StreamCutShort()
    {
        string recorded = File.ReadAllText(SessionStreamFixture.StreamFile);
        string cut = recorded[..recorded.IndexOf("event: message_delta", StringComparison.Ordinal)];
        var content = new StringContent(cut, Encoding.UTF8, "text/event-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }
}
