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
/// with the tools that end a turn sent strict on every request, so the call that comes is checked against its schema.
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

        Assert.That(choice is ForcedToolChoice, Is.EqualTo(forced));
    }

    /// <summary>
    /// On a model left to choose, every request sends the tools that end a turn strict and the others as they are,
    /// and the chat's own options are never changed.
    /// </summary>
    [Test]
    public async Task OnAModelLeftToChoose_TheEndingToolsGoStrict_OnEveryRequest()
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
        var client = AnthropicOwedToolChoice.For("claude-opus-5-5")
            .Around(anthropic.AsIChatClient("claude-opus-5-5", 1024));
        var options = new ChatOptions
        {
            Tools = [AIFunctionFactory.Create(Offer), AIFunctionFactory.Create(ReadDoc)]
        };

        await client.GetResponseAsync("Walk me through", options);

        var tools = JsonNode.Parse(handler.Requests.Single().Body!)!["tools"]!.AsArray();
        var strict = tools.ToDictionary(tool => tool!["name"]!.GetValue<string>(),
            tool => tool!["strict"]?.GetValue<bool>() == true);
        Assert.Multiple(() =>
        {
            Assert.That(strict[nameof(Offer)], Is.True);
            Assert.That(strict[nameof(ReadDoc)], Is.False);
            Assert.That(options.Tools.OfType<AIFunction>().Any(tool => tool.AdditionalProperties.ContainsKey("Strict")),
                Is.False, "the chat's own tools are left as they were");
        });
    }
}
