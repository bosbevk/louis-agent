# LouisAgent.Core.OpenAi — design

> **Kind:** library (`net11.0`) · **Path:** `src/engine/LouisAgent.Core.OpenAi/` · **References:** LouisAgent.Core,
> Microsoft.Extensions.AI.OpenAI (over the OpenAI SDK) · **Used by:** every program whose agent may talk to a server
> that speaks OpenAI's chat API
> **Also shows:** `component`

![The OpenAI-compatible provider, and its parts: your endpoint and the standard usage](diagrams/LouisAgent.Core.OpenAi.svg)

## Purpose

This project lets the agent talk to any server that speaks OpenAI's chat API, at an address you name. That could be
LM Studio, vLLM, or OpenAI itself. It's the provider strategy for all of them, built on the OpenAI SDK.

Core ships no model SDK of its own. So a program that wants one of these names it on the builder, `agent.OpenAi()`,
which hands `OpenAiCompatibleProvider.Instance` to core (`OpenAiPart`). The rest of this doc follows the
client from the settings to the first reply: how it's made, what it does without a key, and what it adds to usage
and caching (nothing).

*Decided in:* CL57, [ADR 0092](../adr/0092-a-project-holds-what-is-reused-together.md).

## How it works

Here's how a client gets made.

![A client: refused without an endpoint, built with the key given or a placeholder](diagrams/LouisAgent.Core.OpenAi-flow.svg)

### 1. Making the client

`OpenAiCompatibleProvider` is core's `ILlmProvider` seam made real, and there's only ever one of it. Its name is
`openai-compatible`.

When core asks it for a client with `Create(options)`, it first checks the profile has an `Endpoint`. Without an
address there's nothing to talk to, so it refuses, with an error that names the setting,
`Llm:Profiles:<profile>:Endpoint`. With one, it builds the OpenAI SDK's client for the model the profile's `Model`
names.

A turn always says how long a reply may be, but a judge or a pack's tool may ask without saying. The client then sends
the engine's own limit, `LlmLimits.MaxOutputTokens` (16,000), as `max_completion_tokens`. Claude's client does the same,
so a reply has a known end, and what a stopped one can have cost has one too. A request that names a limit keeps it.

Only this library knows the OpenAI SDK. Core asks for a client by the provider's name, and the registry,
`LlmClientFactory`, finds this one and wraps what it builds.

![From a program to the OpenAI SDK: the program hands the provider in, core's client factory finds it by name, and it builds the SDK's chat client](diagrams/LouisAgent.Core.OpenAi-how-it-works.svg)

### 2. The key, or a placeholder

If you gave a key, the client uses it. If you didn't, it uses the placeholder `none`. That's because a local server
often wants no key at all, but the SDK insists on having something.

### 3. Usage and caching

These servers report token usage in the standard fields, and there's no prompt cache to mark. So this provider
adds nothing there, and the seam's defaults just hold. After the client is made, the provider is out of the picture:
the engine talks to your endpoint through the OpenAI SDK for every reply.

![One reply from your endpoint: no endpoint and the provider refuses, with one the engine talks to it through the OpenAI SDK](diagrams/LouisAgent.Core.OpenAi-sequence.svg)

These are the types involved:

![The types: OpenAiCompatibleProvider is core's provider seam over the OpenAI SDK](diagrams/LouisAgent.Core.OpenAi-interface.svg)

## Structure

```
src/engine/LouisAgent.Core.OpenAi/
├── OpenAiCompatibleProvider.cs   # ILlmProvider made real
├── OpenAiPart.cs                 # OpenAi() on the builder (F140.1)
└── Messages/OpenAiErrorMessage.cs
src/tests/engine/LouisAgent.Core.OpenAi.Tests/   # the endpoint rule, a client without a key, the seam's defaults
```

## Configuration

A model profile under `Llm:Profiles` picks it with `"Provider": "openai-compatible"` and names the model with
`Model`. Its `Endpoint` is required, and its `ApiKey` is optional. Core never picks this provider by itself, since a
profile that names none gets Anthropic, so the profile has to say it. Every model here is taken to accept tools,
unless the profile's `SupportsTools` set to `false` says otherwise.

## Tests

The tests are in `src/tests/engine/LouisAgent.Core.OpenAi.Tests`. They check that a missing endpoint is refused,
naming the setting, that an endpoint with no key still builds, and that the registry gives it the standard usage
mapper and no cache. A real request to a local address shows the output limit it's sent with, streamed and not.

## Related docs

[LouisAgent.Core](LouisAgent.Core.md) · [LouisAgent.Core.Anthropic](LouisAgent.Core.Anthropic.md) ·
[LouisAgent.Core.Ollama](LouisAgent.Core.Ollama.md) · [ADR 0003](../adr/0003-provider-strategies.md)

---
[Docs index](../README.md) · Related: [Projects](README.md) · [Plans](../plans/README.md)
