# LouisAgent.Core.Anthropic — design

> **Kind:** library (`net11.0`) · **Path:** `src/engine/LouisAgent.Core.Anthropic/` · **References:** LouisAgent.Core,
> Anthropic (the SDK) · **Used by:** every program whose agent may talk to Claude: the demos' hosts, the eval runners,
> the orchestrator, the usage probe
> **Also shows:** `component`

![Claude's provider, and its parts: the client, the usage mapper and prompt caching](diagrams/LouisAgent.Core.Anthropic.svg)

## Purpose

This project lets the agent talk to Claude. It holds three things: the provider strategy that builds the Claude
client from the settings, the usage mapper that reads Anthropic's cache writes, and Claude's two prompt-cache
markers.

Core ships no model SDK of its own. So a program that wants Claude names it on the builder, `agent.Anthropic()`,
which hands `AnthropicProvider.Instance` to core (`AnthropicPart`). A host that only runs a local model doesn't ship any of this. The rest
of this doc takes the four questions core asks the provider one at a time, then shows where core's client factory
ties them together.

*Decided in:* CL57, [ADR 0092](../adr/0092-a-project-holds-what-is-reused-together.md).

## How it works

Here's how a client gets made.

![A client: refused without a key, the SDK's client built, wrapped for a fixed thinking budget on older models, and for caching by the factory](diagrams/LouisAgent.Core.Anthropic-flow.svg)

`AnthropicProvider` is core's `ILlmProvider` seam made real, and there's only ever one of it. It answers four
questions for core, one at a time.

### 1. Its name

Its name is `anthropic`. That's what a model profile's `Provider` picks it by.

### 2. The client

When core asks for a client with `Create(options)`, it first checks the profile has a key, its `ApiKey`. Without one it
refuses, with an error that names the setting, `Llm:Profiles:<profile>:ApiKey`. With one, it builds the SDK's client
for the model the profile's `Model` names. The profile's `Endpoint`, when it's set, replaces the API's address. Its
`WorkspaceId`, when it's set, goes on every request as the `anthropic-workspace-id` header, because a key that isn't scoped to a workspace
is refused unless the request names one.

Claude models before 4.6 need one more thing. They reject adaptive thinking, which is what the SDK's adapter sends
when the engine asks for reasoning, and want a fixed `budget_tokens` instead. So for those (the Claude 3 models and
the 4.0, 4.1, 4.2 and 4.5 ones), the client is wrapped with `ThinkingBudget`, which swaps one for the other on every
request, one-shot or streamed. The budget follows the effort asked for: 2,048 tokens for low, 8,192 for high, and
4,096 otherwise. Thinking tokens count towards the reply's maximum, so the budget leaves room for the answer and its
tool calls.

### 3. Reading usage

`CreateUsageMapper()` gives back `AnthropicUsageMapper`. Anthropic reports cache writes outside the standard usage
fields, and splits them by how long they're kept, on the SDK's own usage object. The mapper reads them from there.

Claude counts the prompt before it writes a word: a stream's opening event, `message_start`, already holds the input,
the cache reads and the cache writes. A stream that is stopped never reaches the event that closes it, where the rest
of the usage is. So `MapPrompt` reads the opening, and the ledger's line for a stopped answer can say exactly how long
its prompt was, with only the reply left as a bound.

### 4. Prompt caching

`CreatePromptCaching(options)` gives back `AnthropicPromptCaching`. The API reads a request as the tools, then the
system prompt, then the messages, and caches the exact bytes up to each marker. So it places two markers.

The first goes at the end of the system prompt. It covers the tools and the system prompt, the start every request
and every session shares, and it's kept for the lifetime the profile's `CacheTtl` names. The second is the automatic one: the
API puts it on the last block it can cache and moves it forward as the conversation grows, so each round reads the
round before. It's always kept five minutes, because only the next round, seconds later, uses it.

The marker is put on a copy of the last message, never on the history itself. The engine's `PromptCachingChatClient`
applies the markers on every request, and only when the profile's `Cache` is on: with it off, the factory gives no markers at
all, whoever the provider is.

*Decided in:* F4.

### 5. A resumed chat's thinking

Claude binds each thinking block to everything sent before it, the tools included. When a release changes a tool and
a chat saved before it comes back, its saved thinking no longer matches, and a request carrying it is refused with a
400 that says the block "is bound to a different conversation". Core gives every provider a way to deal with that,
and `CreateStaleThinking(options)` gives Claude's: on the models Anthropic lists as taking it (the Fable, Mythos 5.1
and 5.2 ones, and Opus, Sonnet and Haiku 5.5), `AnthropicDropBlock`; on any other, core's default, which strips the
thinking.

`AnthropicDropBlock` sends the saved turns as they were, and asks on each request of that chat for the API to drop the
blocks that fail instead of refusing: the beta header `thinking-binding-controls-2026-08-01` and
`thinking.block_binding.prefix_mismatch_behavior: "drop_block"`. Those fields aren't typed on the regular Messages
request the adapter builds, so they go through its raw data, the SDK's way of sending a field it doesn't name. Once a
request names its own thinking, the adapter stops adding the turn's effort and how thinking is shown, so the strategy
carries them too. A request with thinking off is left alone, since the API refuses the setting there. The API then
answers, and lists what it dropped as `thinking_dropped` in the reply's `input_transformations`.

### 6. Finding a tool on demand

Claude can be sent a tool it doesn't see yet: a tool marked `defer_loading` stays out of the model's context, and out
of the cached prefix, until a search loads it. Core decides which tools wait and offers its own `FindTool`
([core's part 16](LouisAgent.Core.md#16-finding-a-tool-when-its-needed)), and `CreateToolSearch(options)` gives
Claude's way of doing the rest, `AnthropicToolSearch`.

On each request its client works on copies, so the chat's own history and options never change. The tools that wait
go as `DeferredFunction`s, the same tools with the one key the SDK's adapter reads to send `defer_loading`. And each of
`FindTool`'s answers goes back as Anthropic's tool references, one `tool_reference` block per name, carried as the raw
block the adapter passes into a tool result. The API expands each into its tool's definition, so the model calls it
by its own name in the same answer. This is the custom search Anthropic documents. Its own server-side search isn't
used, because the SDK's adapter drops its blocks from the next request. A run on Haiku 5.5 with thinking on proved
that the found tool is called, the request after it is accepted with its thinking, and the cache is read.

### 7. Asking for a tool an answer owes

An identity may end every answer with one tool, as the guide ends with its choices, and when an answer ends without
it core asks the model for it again ([core's turn](LouisAgent.Core.md)). Claude's models don't all take the same
request for that. Haiku 5.5, and the first Opus 5 and Sonnet 5, may be made to call one tool, and
`CreateOwedToolChoice(options)` gives them core's forced way. Fable 5.1 and 5.2, Mythos 5.1 and 5.2, Opus 5.5 and
Sonnet 5.5 answer such a request with an error, so they are left to choose. That is the way `AnthropicOwedToolChoice`
gives every model it doesn't list, a new one too. Anything it doesn't name is left to choose, which every model takes,
so the worst a missing name costs is one more request.

A model left to choose gets core's `AutoToolChoice`: it is asked with the very same tools the chat always sent, its
thinking kept, since Claude checks its thinking against them. No tool is sent `strict`. Strict only holds a call's
arguments to its schema once the model makes the call; it never makes the model call. And it compiles every strict
schema into a grammar with limits of its own, so one schema the grammar refuses, such as a choice that may be left
empty, fails every request of the chat with a 400. What strict would catch, core's guards already catch: a call
missing an argument is refused with words the model can act on, and while the tool is owed only it runs.

### 8. Its failures, named

Claude fails in a few ways that core treats differently, and `CreateFailures(options)` gives `AnthropicFailures`, which
reads the SDK's own exceptions. The SDK already waits and asks again when a request fails before its stream starts,
as many times as the profile's `MaxRetries` says, but not when an `overloaded_error` or `api_error` arrives inside a stream that
has begun, so that one is named worth asking again, and core's retrying client does it before any words.

An account limit comes three ways, all named the same: a spend limit a person set answers 400 with a message that
starts "You have reached your specified", the tier's monthly cap answers 429 with `enforced_spend_limit_reached`, and a
billing problem answers 402. The time access comes back is read from Anthropic's own sentence, "You will regain access
on 2026-12-01 at 00:00 UTC", with plain string methods. Anything else, a bad request or an ordinary rate limit the SDK
already waited out, is neither.

### 9. Where the factory comes in

`LlmClientFactory`, in core, is the registry that ties this together. It finds the provider by its name, wraps the
client for caching, and asks the provider for its mapper and its markers. If a program handed it no providers at
all, it says every name is unknown.

![Claude's provider: from a program through the client factory to the SDK and its parts](diagrams/LouisAgent.Core.Anthropic-diagrams.svg)

![Making Claude's client: the factory asks the provider for the SDK's client, then wraps the cache markers round it](diagrams/LouisAgent.Core.Anthropic-diagrams-2.svg)

These are the types involved:

![The types: AnthropicProvider makes core's six seams real, the client, the usage mapper, the cache marks, a resumed chat's thinking, tool search and its failures](diagrams/LouisAgent.Core.Anthropic-interface.svg)

## Structure

```
src/engine/LouisAgent.Core.Anthropic/
├── AnthropicPart.cs            # Anthropic() on the builder (F140.1)
├── AnthropicProvider.cs        # ILlmProvider made real: the client, the mapper, the markers
├── AnthropicUsageMapper.cs     # cache writes, split by lifetime, from the SDK's usage
├── AnthropicPromptCaching.cs   # the two cache markers (F4)
├── Thinking/ThinkingBudget.cs      # the budget swap for Claude models before 4.6
├── Thinking/AnthropicDropBlock.cs  # a resumed chat's thinking: the API asked to drop the blocks that fail
├── ToolSearch/                 # tool search (F97.3): AnthropicToolSearch, its client, DeferredFunction, ToolReferences
├── ToolChoice/                 # an owed tool: AnthropicOwedToolChoice (which models are forced, and which are left to choose)
├── Failures/AnthropicFailures.cs  # a failure named (F8): an overload in a stream, the three account limits
└── Messages/AnthropicErrorMessage.cs
src/tests/engine/LouisAgent.Core.Anthropic.Tests/   # the provider, the budget and drop_block, the markers on the wire, the mapper, the lifetimes
```

## Configuration

A model profile under `Llm:Profiles` picks it with `"Provider": "anthropic"`, and `Llm:Profile` names the profile a
host runs. The profile's other settings are `Model`, `ApiKey` (a secret, from the user secrets or the vault),
`Endpoint`, `WorkspaceId`, `Cache`, `CacheTtl`, `Thinking` and `MaxRetries`. Core's `LlmOptions` reads them all. A
profile that names no provider gets this one, and one that names no model gets `claude-haiku-5-5`. The
[Models](../MODELS.md) doc shows a whole profile.

## Tests

The tests are in `src/tests/engine/LouisAgent.Core.Anthropic.Tests`, and they need no network. They check that the
provider answers to its setting's name, refuses without a key, and gives its own mapper and its markers with the
lifetime named, or no markers when caching is off. They check the thinking-budget swap and which models get it.
And on a stub handler, they check the markers as they go over the wire and the cache-write lifetimes. They check
which models are made to call an owed tool and which are left to choose, and that on the latter the ask sends no
forced `tool_choice` and no tool `strict`.

## Limits and plans

Only Anthropic's own API is served. Claude through Bedrock or Vertex has no provider here.

## Related docs

[LouisAgent.Core](LouisAgent.Core.md) · [LouisAgent.Core.Ollama](LouisAgent.Core.Ollama.md) ·
[LouisAgent.Core.OpenAi](LouisAgent.Core.OpenAi.md) · [ADR 0003](../adr/0003-provider-strategies.md) ·
[ADR 0092](../adr/0092-a-project-holds-what-is-reused-together.md)

---
[Docs index](../README.md) · Related: [Projects](README.md) · [Plans](../plans/README.md)
