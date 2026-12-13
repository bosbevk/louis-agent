using LouisAgent.Core.Sessions;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using System.Net;
using System.Text;
using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Delegation;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Tests.Config.Settings;

namespace LouisAgent.Core.Tests.Delegation.Lookups;

/// <summary>
/// A pretend peer and a cook's turn for the lookup tests, so nothing goes over the network: the lookup agent's
/// answer, the handler that plays its instance and the tools that ask it.
/// </summary>
internal static class LookupPeer
{
    /// <summary>The lookup agent every test hands work to, by its address.</summary>
    public const string Address = "testprod.lookup";

    /// <summary>That lookup agent's role file, which the session opens with.</summary>
    public const string Role = "testprod.lookup";

    /// <summary>The identity the cook's turn runs as: it may ask that lookup agent and its own voice, nothing
    /// else.</summary>
    public static readonly FakeIdentity Testprod =
        new("testprod", voice: "testprod/voice-en", calls: [Address, "testprod"]);

    /// <summary>This instance as its own peer, where a lookup agent's session opens.</summary>
    public static readonly Dictionary<string, Uri> Self = new()
    {
        [SampleIdentity.Alpha] = new Uri("http://puls-agent.test/")
    };

    /// <summary>Every role's models, cheapest first: the local model, then the instance's own.</summary>
    public static readonly Dictionary<string, IReadOnlyList<string>> Cascade = new()
    {
        ["*"] = ["ollama-puls", "instance"]
    };

    /// <summary>The host's pairs: the local model's profile is the one it runs, beside a cloud one at low.</summary>
    public static readonly ModelPairs Pairs = BoundSettings.Llm(("Profile", "ollama-puls"),
        ("Profiles:ollama-puls:Provider", "ollama"), ("Profiles:ollama-puls:Alias", "puls"),
        ("Profiles:anthropic:Alias", "haiku"), ("Profiles:anthropic:Thinking", "low")).Pairs();

    /// <summary>A lookup agent's answer: one shop and its price, and what it used on the local model.</summary>
    public const string LookupStream = """
                                       event: content_block_delta
                                       data: {"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"shop: Checkers\nprice: R35.99"}}

                                       event: message_delta
                                       data: {"type":"message_delta","delta":{"stop_reason":"end_turn"},"usage":{"input_tokens":1500,"cache_creation_input_tokens":0,"cache_read_input_tokens":0,"output_tokens":40,"requests":2,"cost":0,"currency":"USD"}}

                                       """;

    /// <summary>A JSON reply with the status given.</summary>
    public static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    /// <summary>
    /// The subagent's own instance: it opens sess_lookup, answers with the stream and accepts the delete, and keeps
    /// every body it was asked to open a session with.
    /// </summary>
    public static StubHandler Peer(List<JsonDocument> creates, Func<HttpResponseMessage>? answer = null) =>
        new(request =>
        {
            if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == "/v1/sessions")
            {
                creates.Add(JsonDocument.Parse(request.Content!.ReadAsStringAsync().Result));
                return Json(HttpStatusCode.Created,
                    $$"""{"session_id":"sess_lookup","role":"{{Role}}"}""");
            }

            return request.Method.Method switch
            {
                "POST" => answer?.Invoke() ?? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(LookupStream, Encoding.UTF8, "text/event-stream")
                },
                "DELETE" => Json(HttpStatusCode.OK, """{"deleted":true}"""),
                _ => new HttpResponseMessage(HttpStatusCode.NotFound),
            };
        });

    /// <summary>
    /// <c>AskAgent</c> on the stub peer, as a subagent asks its lookup agent, with the default models unless a test
    /// gives its own.
    /// </summary>
    public static LookupAsker Tools(StubHandler handler,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? llms = null, DelegationLimits? limits = null,
        IUsageSink? sink = null) =>
        new(new AskAgentTools(Self, [Testprod], "the-key", limits ?? new DelegationLimits(),
            http: new HttpClient(handler), usageSink: sink, lookupLlms: llms ?? Cascade, pairs: Pairs));

    /// <summary>The model and effort a create body carries, each none when the body has none.</summary>
    public static (string? Model, string? Effort) SentPair(JsonDocument create)
    {
        var body = create.RootElement;
        string? model = body.TryGetProperty("model", out var m) && m.ValueKind == JsonValueKind.String
            ? m.GetString()
            : null;
        string? effort = body.TryGetProperty("effort", out var e) && e.ValueKind == JsonValueKind.String
            ? e.GetString()
            : null;
        return (model, effort);
    }

    /// <summary>
    /// The cook's turn: its tools as the host sets them, run as its identity one level down, under Puls's turn as the
    /// parent.
    /// </summary>
    public static IDisposable CooksTurn(string session = "sess_cook", int turn = 2, string parent = "sess_puls#1",
        params string[] tools)
    {
        var scope = UsageScope.Begin(host: "api", session: session, turn: turn,
            tags: new UsageTags(null, null, null, parent));
        var mine = AgentTools.Use(tools.Length == 0
            ? ["FetchUrl", "ReadRenderedPage", "WebSearch", "ReloadSkills"]
            : tools);
        return new All([scope, mine, TurnIdentity.Use(TurnIdentity.Of(Testprod)), TurnDepth.Use(1)]);
    }

    /// <summary>A lookup agent asked through <c>AskAgent</c>, its arguments in the order these tests write
    /// them.</summary>
    public sealed class LookupAsker(AskAgentTools tools)
    {
        /// <summary>Asks the lookup agent at the address with one of the caller's tools.</summary>
        public Task<string> AskLookupAgent(string address, string tool, string task, bool stronger = false) =>
            tools.AskAgent(address, task, tool: tool, stronger: stronger);

        /// <summary>
        /// Hands a tool to an address that is no lookup agent's here, on the host's default pair, so what is refused
        /// is the tool.
        /// </summary>
        public Task<string> AskAgentWithATool(string address, string tool, string task) =>
            tools.AskAgent(address, task, TestPairs.Model, TestPairs.Effort, tool: tool);
    }

    /// <summary>Scopes that end together, the last begun first.</summary>
    private sealed class All(IReadOnlyList<IDisposable> scopes) : IDisposable
    {
        /// <summary>Ends every scope, in the reverse of the order they began.</summary>
        public void Dispose()
        {
            foreach (var scope in scopes.Reverse()) scope.Dispose();
        }
    }
}
