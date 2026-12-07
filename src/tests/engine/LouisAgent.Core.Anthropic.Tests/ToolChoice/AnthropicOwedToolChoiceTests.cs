using System.Net;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Core;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Anthropic.ToolChoice;
using LouisAgent.Core.Llm.ToolChoice;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Anthropic.Tests.ToolChoice;

/// <summary>
/// Which Claude models may be made to call the tool an answer owes, and how the others are asked: left to choose,
/// with the tools sent as they are, since a model that refuses a forced tool takes any request that leaves it free.
/// </summary>
public class AnthropicOwedToolChoiceTests
{
    /// <summary>A Messages API reply with nothing in it but a word.</summary>
    private const string Reply = """
                                 {"id":"msg_1","type":"message","role":"assistant","model":"claude-opus-5-5",
                                  "content":[{"type":"text","text":"ok"}],"stop_reason":"end_turn","stop_sequence":null,
                                  "usage":{"input_tokens":10,"output_tokens":2}}
                                 """;

    /// <summary>A tool that ends the turn, as the guide's choices do.</summary>
    [EndsTurn]
    private static string Offer(string question) => "Offered.";

    /// <summary>A tool that doesn't.</summary>
    private static string ReadDoc(string path) => "A doc.";

    /// <summary>The models Anthropic lists as taking a forced tool are forced; every other is left to choose.</summary>
    [TestCase("claude-haiku-5-5", true)]
    [TestCase("claude-haiku-5-5-20261001", true)]
    [TestCase("claude-opus-5", true)]
    [TestCase("claude-sonnet-5", true)]
    [TestCase("claude-opus-5-5", false)]
    [TestCase("claude-sonnet-5-5", false)]
    [TestCase("claude-fable-5-2", false)]
    [TestCase("claude-fable-5-1", false)]
    [TestCase("claude-mythos-5-1", false)]
    [TestCase("claude-mythos-5-2", false)]
    [TestCase("claude-fable-5-3", false)]
    public void AModelIsForced_OnlyWhenAnthropicListsItAsTakingIt(string model, bool forced)
    {
        var choice = AnthropicOwedToolChoice.For(model);

        Assert.That(choice, forced ? Is.SameAs(ForcedToolChoice.Instance) : Is.SameAs(AutoToolChoice.Instance));
    }

    /// <summary>
    /// On a model that refuses a forced tool, the ask for the owed tool leaves the model free and sends every tool as
    /// it is, so no schema has to pass a strict grammar for the chat to go on.
    /// </summary>
    [Test]
    public async Task OnAModelLeftToChoose_TheAskSendsNoForcedChoice_AndNoToolStrict()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(Reply, System.Text.Encoding.UTF8, "application/json")
        });
        var anthropic = new AnthropicClient(new ClientOptions
        {
            ApiKey = "test",
            HttpClient = new HttpClient(handler)
        });
        var turn = new ChatOptions
        {
            Tools = [AIFunctionFactory.Create(Offer), AIFunctionFactory.Create(ReadDoc)]
        };
        var asked = AnthropicOwedToolChoice.For("claude-sonnet-5-5").Ask(turn, nameof(Offer));

        await anthropic.AsIChatClient("claude-sonnet-5-5", 1024).GetResponseAsync("Walk me through", asked);

        var sent = JsonNode.Parse(handler.Requests.Single().Body!)!;
        string? choice = sent["tool_choice"]?["type"]?.GetValue<string>();
        Assert.Multiple(() =>
        {
            Assert.That(choice, Is.Null.Or.EqualTo("auto"));
            Assert.That(sent["tools"]!.AsArray().Select(tool => tool!["strict"]), Has.All.Null);
        });
    }
}
