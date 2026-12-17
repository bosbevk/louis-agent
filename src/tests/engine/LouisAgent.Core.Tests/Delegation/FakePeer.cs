using System.Net;
using System.Text;

namespace LouisAgent.Core.Tests.Delegation;

/// <summary>
/// A pretend peer for the delegation tests, so nothing goes over the network: the streams it answers with and the
/// handlers that play it.
/// </summary>
internal static class FakePeer
{
    /// <summary>The one peer the tests know: "coder".</summary>
    public static readonly Dictionary<string, Uri> Peers = new() { ["coder"] = new Uri("http://coder.test/") };

    /// <summary>A child's whole answer, in two pieces, with what it used: three requests and a cent.</summary>
    public const string AnswerStream = """
                                       event: message_start
                                       data: {"type":"message_start","message":{"session_id":"sess_child"}}

                                       event: content_block_delta
                                       data: {"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"Fixed the null check; "}}

                                       event: content_block_delta
                                       data: {"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"14/14 tests pass."}}

                                       event: message_delta
                                       data: {"type":"message_delta","delta":{"stop_reason":"end_turn"},"usage":{"input_tokens":1000,"cache_creation_input_tokens":0,"cache_read_input_tokens":9000,"output_tokens":200,"requests":3,"cost":0.0123,"currency":"USD"}}

                                       event: message_stop
                                       data: {"type":"message_stop"}

                                       """;

    /// <summary>
    /// The same answer as a replay reports it: the same requests, but every one answered from the recording, so no
    /// tokens and no cost.
    /// </summary>
    public const string ReplayedAnswerStream = """
                                               event: message_start
                                               data: {"type":"message_start","message":{"session_id":"sess_child"}}

                                               event: content_block_delta
                                               data: {"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"Fixed the null check; "}}

                                               event: content_block_delta
                                               data: {"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"14/14 tests pass."}}

                                               event: message_delta
                                               data: {"type":"message_delta","delta":{"stop_reason":"end_turn"},"usage":{"input_tokens":0,"cache_creation_input_tokens":0,"cache_read_input_tokens":0,"output_tokens":0,"requests":3,"cost":0,"currency":"USD"}}

                                               event: message_stop
                                               data: {"type":"message_stop"}

                                               """;

    /// <summary>A reply with a JSON body and the status given.</summary>
    public static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    /// <summary>
    /// A peer that creates sess_child, answers with <paramref name="answer"/> and accepts the delete.
    /// </summary>
    public static StubHandler Peer(Func<HttpResponseMessage>? answer = null) =>
        new(request => Answer(request, answer));

    /// <summary>
    /// How the peer answers one request: sess_child created, a message answered with <paramref name="answer"/>, the
    /// delete accepted; shared by a stub that plays more than one server.
    /// </summary>
    public static HttpResponseMessage Answer(HttpRequestMessage request, Func<HttpResponseMessage>? answer = null) =>
        request.Method.Method switch
        {
            "POST" when request.RequestUri!.AbsolutePath == "/v1/sessions" =>
                Json(HttpStatusCode.Created, """{"session_id":"sess_child"}"""),
            "POST" => answer?.Invoke() ?? new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(AnswerStream, Encoding.UTF8, "text/event-stream")
            },
            "DELETE" => Json(HttpStatusCode.OK, """{"deleted":true}"""),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        };

    /// <summary>A reply that failed after some work: the API's error event carries what was charged.</summary>
    public const string FailedStream = """
                                       event: error
                                       data: {"type":"error","error":{"type":"api_error","message":"the model refused"},"usage":{"input_tokens":500,"cache_creation_input_tokens":0,"cache_read_input_tokens":0,"output_tokens":50,"requests":2,"cost":0.002,"currency":"USD"}}

                                       """;

    /// <summary>
    /// A peer whose sessions get their own ids (sess_1, sess_2, …), so kept-open ones can be told apart.
    /// </summary>
    public static StubHandler PeerWithIds()
    {
        int created = 0;
        return new StubHandler(request => request.Method.Method switch
        {
            "POST" when request.RequestUri!.AbsolutePath == "/v1/sessions" =>
                Json(HttpStatusCode.Created, $$"""{"session_id":"sess_{{++created}}"}"""),
            "POST" => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(AnswerStream, Encoding.UTF8, "text/event-stream")
            },
            "DELETE" => Json(HttpStatusCode.OK, """{"deleted":true}"""),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        });
    }

    /// <summary>The calls the stub got, as "METHOD /path", in order.</summary>
    public static IEnumerable<string> Calls(StubHandler handler) =>
        handler.Requests.Select(r => $"{r.Method} {new Uri(r.Url).AbsolutePath}");

    /// <summary>
    /// A reply with usage and no text: what the delegation check's asked agent sent after its tenth tool round.
    /// </summary>
    public const string EmptyStream = """
                                      event: message_delta
                                      data: {"type":"message_delta","delta":{"stop_reason":"end_turn"},"usage":{"input_tokens":100,"cache_creation_input_tokens":0,"cache_read_input_tokens":0,"output_tokens":104,"requests":11,"cost":0.0081,"currency":"USD"}}

                                      event: message_stop
                                      data: {"type":"message_stop"}

                                      """;

    /// <summary>Answers each message with the next of the streams given, in order.</summary>
    public static Func<HttpResponseMessage> Replies(params string[] streams)
    {
        int next = 0;
        return () => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(streams[next++], Encoding.UTF8, "text/event-stream")
        };
    }

    /// <summary>
    /// Creates the child and answers its first messages, none unless a test says, then never answers another until
    /// cancelled; records the delete.
    /// </summary>
    public sealed class SlowPeer(int answers = 0) : HttpMessageHandler
    {
        /// <summary>How many messages it still answers.</summary>
        private int _answersLeft = answers;

        /// <summary>Whether the child was deleted.</summary>
        public bool Deleted { get; private set; }

        /// <summary>
        /// Creates the session, notes a delete, and waits on a message past the ones it answers until the call is
        /// cancelled.
        /// </summary>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Delete)
            {
                Deleted = true;
                return new HttpResponseMessage(HttpStatusCode.OK);
            }

            if (request.RequestUri!.AbsolutePath == "/v1/sessions")
                return Json(HttpStatusCode.Created, """{"session_id":"sess_child"}""");

            // Asked what the child did, it says at once that it doesn't know; only a message is waited on.
            if (request.Method == HttpMethod.Get || _answersLeft-- > 0) return Answer(request);

            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}
