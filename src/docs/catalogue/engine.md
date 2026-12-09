# The engine

> **Reference.** Every feature of the engine, `LouisAgent.Core` and the libraries on it: what each does, how far it is
> built, and where it lives. **Elsewhere:** how the engine works inside in
> [LouisAgent.Core](../projects/LouisAgent.Core.md); what it costs and how budgets stop it in
> [Usage, costs and budgets](usage-and-budgets.md); its guards in [Safety](safety.md).

![The engine: the turn loop in the middle, the tools and skills it hands the model, the agents it asks, and the providers and web it runs on](diagrams/engine.svg)

The engine is the part that does the agent's work. You hand it a message, and it talks to the model, runs the tools
the model asks for, and gives you back the answer as a stream. It names no product, no country and no pack, and it
ships no agent of its own: an application brings its identities and packs, and the engine runs them. Under the
engine, each model's SDK is a library of its own (`LouisAgent.Core.Anthropic`, `.Core.OpenAi`, `.Core.Ollama`), and
so is the web (`LouisAgent.Core.Web`) and the tracer (`LouisAgent.Core.Telemetry`). A host opts into each one.

The tables follow the order a turn runs in. The loop comes first, then the tools it offers, the skills and the
prompt. After those come the other agents it can ask and the models underneath, and last the web, files and
replay. A path below is under `src/engine/LouisAgent.Core/` unless it names another project.

## The turn loop

One message from the person is one turn. The loop asks the model, runs the tool calls it gets back, sends the
results, and goes round again until the model answers in words or a limit is reached. It runs on Microsoft's
`IChatClient` (Microsoft.Extensions.AI), with `FunctionInvokingChatClient` running the tool calls, so every
provider is reached the same way ([ADR 0002](../adr/0002-messages-api-tier-with-our-own-loop.md)).

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| The agent loop | Sends the conversation to the model, runs the tools it asks for, and goes round until it answers | Built | `Agent/AgentEngine.cs`, `Agent/Turns/TurnRunner.cs` |
| Streaming and one-shot answers | The same turn streams its text, thinking and tool calls as they come, or returns the whole answer once | Built | `Agent/AgentEngine.cs` |
| Tool rounds limit | Stops after `ToolRounds` rounds of tools (10 by default), then asks the model once more with no tools so it still answers in words | Built | `Agent/Turns/TurnRunner.cs`, `Config/` |
| Cut-off calls continued | When the model's output is cut off in the middle of a tool call, the engine asks it to carry on, up to `CutOffContinuations` times (3), and never runs a half-written call | Built | `Agent/Turns/Guards/` |
| An answer's ending tool | An identity may say every answer ends with one tool, as the guide ends with its choices; an answer without it is asked for it again, the model made to call it or, where a model refuses that, left to choose with only that tool running, up to `EndingAsks` times (2), and the turn then fails with `ending_missing_error`. A tool that ends the turn carries the person's words in its own `answer` (`EndsTurnAttribute.Answer`), so they reach them as written on every model | Built | `Agent/Turns/Ending/`, `Llm/ToolChoice/`, `LouisAgent.Core.Anthropic/ToolChoice/` |
| Output limit | Caps one answer at `OutputTokens` (16,000 by default) | Built | `Config/` |
| Append-only history | Nothing edits the system prompt, the tools or an earlier message mid-conversation; a finished streamed turn is kept whole, thinking included ([ADR 0008](../adr/0008-history-is-append-only.md)) | Built | `Agent/Conversation.cs` |
| Tools frozen per chat | A chat keeps the tool list it opened with; a fingerprint of the list tells a resumed chat whether its tools changed | Built | `Agent/AgentEngine.cs`, `Agent/Turns/TurnRunner.cs` |
| Cancellation | A cancelled turn stops at once, and the caller's cancellation always comes through | Built | `Agent/Turns/` |
| Pacing | Evens out a fast stream of text so it reads smoothly, on a clock a test can hold | Built | `Agent/Turns/Pacing/` |
| One builder for an engine | An engine is made only through `AgentEngine.CreateBuilder`, its parts one `AgentEngineParts` record ([ADR 0137](../adr/0137-a-host-composes-through-one-builder.md)) | Built | `Agent/AgentEngineBuilder.cs`, `Agent/AgentEngineParts.cs` |
| An engine per toolset list | A host keeps one engine per list of toolsets, so sessions with the same tools share one, up to `Engines` (16) | Built | `Hosting/AgentEngineFactory.cs`, `Hosting/Engines/` |
| Commands in the chat | `/skills`, `/skills <name>`, `/approve <name> <hash>`, `/reject <name>` and `/usage`, answered by the engine without the model | Built | `Agent/Commands/UserCommands.cs` |

## Tools

A tool is a public C# method on a pack's class, with a `[Description]` the model reads. The engine turns it into a
function with a JSON schema, so the model's arguments arrive as typed parameters, never as a command line
([ADR 0004](../adr/0004-arguments-as-data.md)).

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Typed tools from methods | A pack's public methods become tools, their parameters and descriptions the schema the model sees | Built | `Agent/Tools/` |
| Toolsets | Tools come in named groups; a session names its toolsets when it opens and keeps them ([ADR 0006](../adr/0006-toolsets-per-session.md)) | Built | `Agent/Toolsets/` |
| A role adds its toolsets | A role's prompt file can add toolsets of its own, `?` marking one used only where the host has it ([ADR 0025](../adr/0025-a-role-declares-its-toolsets.md)) | Built | `Prompting/Roles/` |
| Tool effects | Each tool declares its effect with `[ToolEffect]`: read-only, destructive, idempotent, open-world, MCP's four hints | Built | `LouisAgent.Abstractions` |
| Unique names, fixed order | Two tools with one name stop the start; the tools are always sent in the same order, which keeps the prompt cache warm | Built | `Agent/Tools/ToolRegistry.cs` |
| Failures as results | A tool that throws hands the model its reason as the result, so the model can try another way ([ADR 0005](../adr/0005-guard-the-context.md)) | Built | `Agent/Turns/Guards/` |
| Missing arguments named | A call missing a required argument is not run, and the model is told which one | Built | `Agent/Turns/Guards/` |
| Oversized results summarised | A result over `ToolResultCharacters` (50,000) is summarised by the model before it enters the chat, reading at most `SummaryInputCharacters` (200,000), as a typed record of its facts checked in code, and cut instead when it isn't one | Built | `Agent/Turns/Guards/` |
| The engine's own tools | `GetToday` (the date and time where the user is), and the skill tools below | Built | `Agent/EngineTools/` |
| Tools found from Rider | The ACP host asks Rider's MCP server for its tools and logs each one; they can't be called yet | Partial: found and logged, not callable (F36) | `Agent/Tools/ToolRegistry.cs` (`RegisterDiscovered`), `LouisAgent.Acp/Rider/` |

## Tool search

A chat with many tools spends prompt on each one. Tool search sends only the tools a chat keeps loaded, and lets the
model find the rest when it needs them.

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Deferred tools | Tools that can wait are sent with `defer_loading`, and the model finds them by search | Built (Anthropic) | `LouisAgent.Core.Anthropic/ToolSearch/` |
| `FindTool` | The engine's own search: scores the chat's tools by the words of what the model wants done and names the best five | Built | `Agent/EngineTools/ToolSearch/` |
| Modes | `Agent:ToolSearch` is `Auto` (on when a chat has more than ten tools that could wait), `On` or `Off` | Built | `Config/ToolSearch/ToolSearchMode.cs` |
| Other providers | A provider with no search gets every tool, as before | Built | `Llm/ToolSearch/` |

## Skills

A skill is a markdown procedure the agent reads when a job needs it. Some ship inside an identity or a pack; others
the agent writes itself, and a person approves them before any chat can use them.

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Embedded skills | An identity's and a pack's skills are markdown files embedded in their assembly, read with `ReadSkill` | Built | `Prompting/Providers/`, `Agent/EngineTools/Skills/SkillReadTools.cs` |
| A prompt file per model | A voice or a skill may have a file per model beside it (`voice.qwen3.5-4b.md`), found exact, then family, then the base, which rewords it or leaves a skill out for that model only ([ADR 0114](../adr/0114-an-identitys-skills-load-always-or-on-demand.md)) | Built | `Prompting/Headers/Variants/PromptVariant.cs`, `Hosting/Prompts/SkillLoader.cs` |
| Skills the agent keeps | `UseSkill` lists the approved skills and runs one by name, its script run by the configured interpreter with a timeout (`SkillScriptTimeout`, 60 s) | Built | `Agent/EngineTools/Skills/AgentSkillTools.cs` |
| The agent writes a skill | `CreateSkill` takes one typed `SkillDraft` (name, instructions, parameters, script, example), checks it in stages that each list every problem, runs its example aside, and offers it whole ([ADR 0140](../adr/0140-a-typed-draft-is-one-record-checked-whole.md)) | Built | `Agent/EngineTools/Skills/SkillMakingTools.cs`, `Prompting/Headers/Agent/Drafting/` |
| Approval bound to the version read | The person approves a draft by its hash, from the chat's card or `/approve <name> <hash>`; a stale hash is refused; a draft can also be kept for this chat only, or rejected | Built | `Agent/Commands/SkillDecisions.cs` |
| `ReloadSkills` | Reads the skills folder again, so a skill added outside the chat appears | Built | `Agent/EngineTools/Skills/SkillReloadTools.cs` |
| One process owns the skills | Only the API opens the skills folder; every other host asks it over `/v1/skills` and runs a snapshot of the version a hash names; no answer from it is a refusal ([ADR 0141](../adr/0141-one-process-owns-the-skills.md)) | Built | `Prompting/Headers/Agent/Library/Remote/RemoteSkillLibrary.cs` |
| Skills listed live over MCP | An approval or a reload changes `UseSkill`'s list, and the MCP server tells its clients | Built | `LouisAgent.Mcp/Tools/EngineToolSync.cs` |

## The prompt

The system prompt is content, not code: markdown files embedded in each project, which C# only loads
([ADR 0011](../adr/0011-prompts-are-content.md), [ADR 0018](../adr/0018-built-in-prompts-embedded.md)).

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Principles first | Every agent's prompt opens with the shared `principles.md` ([ADR 0020](../adr/0020-principles-for-every-agent.md)) | Built | `shared/` |
| An identity's voice and modes | An identity's `voice.md`, one mode file per product ([ADR 0019](../adr/0019-modes-one-file-per-product.md)) | Built | `Prompting/Roles/` |
| Roles and levels | A role's file says its level in its header (a level-0 session, a subagent, a lookup agent), and a test fails a header in the wrong place | Built | `Prompting/RoleLevel.cs`, `Prompting/Headers/` |
| Toolset instructions | A toolset brings its own instructions into the prompt when a session has it | Built | `Prompting/` |
| Where the user is | A session's location and time zone go into the turn, so "today" is the user's | Built | `Sessions/UserPlace.cs` |
| The page the visitor reads | The web chat sends the page and the agents' windows on screen with a message | Built | `Sessions/WindowPages.cs` |
| The prompt catalogue | Every built-in prompt listed for the admin | Built | `Hosting/Prompts/`, `GET /v1/admin/prompts` |

## Asking other agents

An agent can hand work to another agent by its address. The engine runs the ask, keeps the child's own conversation
apart, and rolls its cost into the parent's ([ADR 0031](../adr/0031-orchestration-is-an-engine-function.md),
[ADR 0133](../adr/0133-subagents-live-inside-their-agent.md)).

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| `AskAgent` by address | Asks a subagent, a lookup agent, a peer or a sequence, all by one kind of address | Built | `Delegation/AgentTools.cs`, `Delegation/Addresses/` |
| `ReadAgentWork` | Reads what an asked agent did, its tool calls and answer, up to `ReadAgentWorkCharacters` (12,000) | Built | `Delegation/Agents/` |
| Subagents | An identity's subagents live inside it, each with its own voice, tools and conversation (a sub-session), kept open for follow-ups, up to `OpenSubSessions` (3) | Built | `Delegation/SubSessions/`, `Sessions/SubSessions/` |
| Lookup agents | Small agents for one quick job, often on a cheaper or local model, that answer short; up to `LookupsPerTurn` (16) a turn, `LookupTimeout` (2 min) each | Built | `Delegation/LookupAsk.cs` |
| Peers | An agent on another louis-agent host, asked over its API with a key, waited for up to `PeerTimeout` (5 min) | Built | `Delegation/` |
| Who may ask whom | An identity names the addresses it may ask; anything else is refused | Built | `Delegation/Addresses/` |
| Depth and loops | Asks nest at most `MaxDepth` (4) deep, an agent can't ask itself round in a circle, and a turn asks at most `AsksPerTurn` (3) | Built | `Delegation/CallSlots.cs` |
| Sub-session budget | A child's prompt may hold at most `SubSessionPromptBudget` (80,000) tokens | Built | `Delegation/SubSessions/` |
| Sequences | An identity names a fixed order of agents; the engine runs it in code, each step sent what its `StepInput` says (the first message, the previous answer, or both), each answer framed and the whole held to `SequenceStepInputCharacters` (50,000); a failed step stops the sequence unless the identity says to retry it once or skip it | Built | `Delegation/Sequences/` |
| The child's work shown | A child's events stream live inside the parent's, nested, so a host can show what it is doing | Built | `Sessions/SubSessions/` |
| Child cost in the parent | A child's usage is rolled into its parent's totals | Built | `Usage/Sessions/` |

## Models and providers

Where providers differ, there is one interface with an implementation per provider, picked in `LlmClientFactory`,
and nothing else branches on a provider's name ([ADR 0003](../adr/0003-provider-strategies.md)).

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Anthropic (Claude) | Claude through Anthropic's SDK: adaptive and older thinking, prompt caching, deferred tools, its usage mapped | Built | `LouisAgent.Core.Anthropic` |
| OpenAI-compatible | Any server that speaks OpenAI's chat completions, the key optional for a local server | Built | `LouisAgent.Core.OpenAi` |
| Ollama | Local models through Ollama, with a long timeout for slow machines | Built | `LouisAgent.Core.Ollama` |
| Model profiles | A host names several profiles, each its provider, model, address and key; a session picks one, and a lookup agent can use another | Built | `Hosting/SessionLlms/`, `Config/` |
| A model for a tool | A pack is handed Microsoft's `IChatClient` through `ToolModels`, never a provider of ours, so a tool can ask a model (to read an attachment into a record, say) and its use is measured | Built | `Hosting/SessionLlms/ToolModels.cs` |
| Prompt caching | Each provider marks what it can cache; a provider without caching gets none | Built | `Llm/Caching/`, `LouisAgent.Core.Anthropic/AnthropicPromptCaching.cs` |
| Stale thinking | Thinking blocks a resumed chat can't send back are dropped the way the provider needs | Built | `Llm/Thinking/`, `LouisAgent.Core.Anthropic/Thinking/` |
| Retries | A passing failure is retried with growing waits, but only before any of the answer has been shown | Built | `Llm/Failures/RetryingChatClient.cs` |
| Account limits | A provider's "out of credit" or rate cap is told apart from other failures and reaches the host as its own error | Built | `Llm/Failures/AccountLimitException.cs` |
| Request timeout | One model request may take `Llm:Timeout` (10 min by default) | Built | `Config/LlmOptions.cs` |
| A second model on failure | When the first model keeps failing, another takes over | Planned (F180) | |

## The web the engine reads

The engine needs the web through one seam, `IWebAccess`, and the browser, search and renderers are a library of their
own, `LouisAgent.Core.Web`, that a host opts into. A pack such as Web uses them; the engine itself fetches nothing
for the model on its own.

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Search | Tavily, Google, SearXNG or DuckDuckGo, picked by setting | Built | `LouisAgent.Core.Web/Search/` |
| Fetching a page | Fetches a page and reads its text, a page's own data (JSON-LD) first ([ADR 0067](../adr/0067-a-pages-own-data-before-its-text.md)), up to `PageBytes` (5 MB), `Redirects` (5) and `FetchTimeout` (20 s) | Built | `LouisAgent.Core.Web/Fetching/` |
| Rendered pages | Reads a page after its JavaScript runs, in headless Chrome through PuppeteerSharp, or through Tavily, up to `BrowserPages` (4) at once | Built | `LouisAgent.Core.Web/Rendering/`, `Browsing/` |
| Obeys the site | Every fetch obeys `robots.txt` and the page's no-AI signals, in code ([ADR 0068](../adr/0068-every-fetch-obeys-robots-txt.md)) | Built | `LouisAgent.Core.Web/Robots/` |
| Says what it is | The browser sends Chrome's own user agent or an honest name, never a disguise ([ADR 0038](../adr/0038-the-browser-says-what-it-is.md)) | Built | `LouisAgent.Core.Web/Browsing/` |
| Recorded and replayed | Searches, fetches and browser visits can be recorded and played back, so an eval replays for free | Built | `LouisAgent.Core.Web/Replay/` |

## Files a chat is sent

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Text attachments | An attached text goes into the message, cut at `AttachmentCharacters` (100,000) | Built | `Sessions/SessionAttachments.cs`, `LouisAgent.Api/Sessions/Prompts/` |
| Photos and PDFs | JPEG, PNG, GIF, WebP and PDF files are kept for the chat (10 MB each, 20 MB a chat) and handed to tools through `ISessionFiles`; the model sees a reference, not the bytes | Built | `Sessions/Files/`, `LouisAgent.Api/Sessions/Files/SessionFileStore.cs` |
| The model sees an image itself | The coding agent sees a photo or PDF you attach, in its own prompt | Planned (F179, FX59) | |

## Replay

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Model replay | Every model request and answer of a run can be recorded and played back, keyed by what was asked | Built | `Llm/Replay/` |
| Session replay | A session opened with a replay plays back its model, its tools' models and the web | Built | `Sessions/Replay/`, `Agent/Replay/` |
| Replay misses | A request with no recording fails as `replay_miss_error`, never silently goes live | Built | `Llm/Replay/` |

---
[Docs index](../README.md) · Related: [the catalogue](README.md), [LouisAgent.Core](../projects/LouisAgent.Core.md),
[Safety](safety.md), [Usage, costs and budgets](usage-and-budgets.md)
