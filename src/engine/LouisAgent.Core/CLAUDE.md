# LouisAgent.Core: development guide

> **How-to.** What to know before changing `LouisAgent.Core`: tools and toolsets, the layout and message rules,
> another agent on core, a new model provider. **Elsewhere:** how to work, steps, commits and tests in the
> [development guide](../../docs/CLAUDE.md). Claude Code loads this file when it works on files in this folder.

## Adding a tool

A tool the model asks for is a pack's, and core has none ([ADR 0076](../../docs/adr/0076-core-ships-no-agent.md)).
The steps are [Build a pack](../../docs/guides/build-a-pack.md). What holds for any tool class:

- **Every public method on a tool class becomes a tool.** A helper must be `internal` or `private`.
- **Tool names are unique across all classes.** A duplicate stops the engine at start-up.
- **It returns a string the model can act on**: what went wrong, and what to do instead.
- **Its output is bounded.** A result over 50,000 characters gets summarised; most toolsets cap theirs at 12,000.
- **The texts a tool returns are members of its own `{Area}ToolMessage`**, errors and results alike (*Messages and
  logging*).
- **A new tool or text changes the golden files on purpose.** Regenerate them and review the diff
  ([golden files](../../docs/guides/write-tests.md#regenerate-a-golden-file)).

### A toolset: guide, then tools, then guide

- **Every toolset follows that one pattern.** A mode's routing sends a task to a toolset. The toolset's guide names
  its tools and when to use them. Each tool's `[Description]` stays short.
- **A guide is the toolset's built-in skill**, `skills/{name}/SKILL.md`, embedded, loaded only when a session has
  the toolset (`SkillLoader.Load(agent, toolsets)`). No provider class per toolset.
- **Core's own toolsets are `agents` and `skills`.** `agents` is in `Delegation/`, named in
  `Agent/Toolsets/ToolsetCatalog.cs`, and it asks lookup agents too. `skills` is in `Agent/EngineTools/`, registered by
  `AgentEngine` because it needs the registry. Only something that needs the engine's own insides belongs here.
  Anything else is a pack.

### Skill files we control are plain markdown, always

- **That covers every file in a project's prompt folders** (`agents/`, with its subagents' `subagents/` and its
  lookup agents' `lookups/` inside it, `skills/`, `shared/`, at the project's root; their names are
  `PromptFolder`), and the skills the agent makes in a demo's skills folder (`{name}/SKILL.md`, a draft in
  `drafts/{name}/`). `SkillFilesTests` fails if a provider class for one of them appears.
- **Every prompt opens with its front matter**: `name`, `description`, `metadata.level` and `toolsets`
  (ADR 0063). `PromptCatalog` reads it once and strips it before the model sees the file.
  `EveryPromptHasAHeaderTests` holds it.
- **An identity's skills sit beside its voice**, in `agents/{identity}/skills/`, each a folder holding its
  `SKILL.md`, named for the folder, with `metadata.load`, `always` or `on-demand` (ADR 0114). `SkillLoader` puts the
  always ones after the voice and lists the others, which the engine's `ReadSkill` reads. A model's file beside a
  voice or skill (`SKILL.qwen3.5.md`) alone may say `left-out`; `PromptVariantCheck` holds its rules at start.
- **The exception is a skill format we don't control.** A provider class of its own is only for reading someone
  else's skill format. A copy of `MarkdownSkillProvider` under another name is not one.

## Project layout

Folders split the code by concern, and the namespace is the folder path. Each concern of an agent has one home, so
a change to one (a new provider, a new tool, a new guard) touches one folder.

### The rules

1. **Namespace = folder path**, PascalCase, as in `LouisAgent.Core.Llm.Providers`. One top-level type per file,
   and the file is named after the type. No `Helpers/`, `Utils/`, `Common/` or `Interfaces/` folders: an interface
   lives beside its implementations, and a helper beside its one user.
2. **Dependencies point one way:** hosts → `Hosting` → `Agent` → `Llm`, `Delegation`, `Web`, `Skills`, `Usage`,
   `Pricing`, `Guardrails` → `Config`, `Messages`, `Logging`. Delegation and web access never reference the agent
   loop or a model. `Agent` never references a provider's SDK: provider differences stay in the
   provider's own library, as in *Changing the LLM*.
3. **Prompts are content, not code.** The system prompt's text and procedures stay in the prompt folders at a
   project's root: `agents/{identity}/` with its voice, its skills and its subagents (`subagents/{name}/voice.md`,
   ADR 0133) and its lookup agents (`lookups/{name}/voice.md`, ADR 0021), and `toolsets/` and `shared/` for what
   every level shares. They are embedded and read only from the assembly, and C# only loads them. `SkillsLayoutTests` fails on a misplaced file, and
   `EveryPromptHasAHeaderTests` on a header whose level isn't its place's.
4. **Hosts stay thin.** A host project maps the agent's stream to its protocol and holds no agent behaviour. Its
   `Program.cs` is start-up only. Its routes are in `Endpoints/`, one file per group. The rest sits in a folder
   per concern (the API: `Sessions/`, `Admin/`, `Evals/`, `Config/`, `Messages/`), never a `Services/` folder,
   which names a kind of thing, not a concern. Another agent on core, the orchestrator, keeps its own `Tools/` and
   `Skills/` the same way.
5. **Tests mirror the source:** `src/tests/engine/LouisAgent.Core.Tests/Llm/Caching/…` tests `Llm/Caching/…`.
6. **An architecture test enforces 1 and 2.**

**Held by a test.** `src/tests/engine/LouisAgent.Core.Tests/Layout/ArchitectureTests.cs` reads core's source. It fails
on a file whose namespace isn't its folder path, a file with two top-level types, a folder that isn't in its
layers, or a `using` against the arrow. A new concern is a new row in the table below and in the test's layers.

Every other project's namespace is PascalCase too (`LouisAgent.Api`, `LouisAgent.Orchestrator.Tools`). A type never
shares its namespace's name, hence `MessageText` in `Messages/`.

### The folders

This table is for looking a folder up.

| Folder (core) | Concern |
|---|---|
| `Agent/` | The engine (`AgentEngine`, the facade that wires one agent, its builder and `AgentEngineParts`, the one record of its parts) and the conversation at the top; one folder per thing it does, one layer: `Tools/` (what a tool is to the engine: the registry, how a method is described to the model, a tool frozen as a chat first sent it, a tool list's fingerprint, and in `Parameters/` the argument names a tool's schema declares), `Turns/` (one turn: `TurnRunner`, the `ChatPipeline` middleware order, a call's text for displays; in `Guards/` the tool-call guards and the oversized-result summary that calls the model), `Commands/` (what the user types that the model never sees: `/help`, `/tools`, `/skills`, `/approve`, `/reject`, `/usage`, each a member of `UserCommand` with its line in `/help`, and a command typed wrong, answered with the one it looks like), `EngineTools/` (what the engine registers itself: `EngineSkills`, the skills' wiring in one place, the skill tools in `Skills/`, and the `Clock/`), `Toolsets/` (a toolset's definition, context and core's catalogue), `EngineTools/ToolSearch/` (`ToolSearchSetup`, the engine's tool search in one place, and `FindTool`), `Replay/` (each tool recorded around, so a free replay plays back what the tools answered), `Audit/` (each tool audited around that, so every call is in the audit record, and the rule for what became of a call), `Catalog/` (the contracts an identity or a pack implements, and the catalogue built from them: the seam a later contracts project would be cut from) |
| `Llm/` | The model: the client factory at the top (`ILlmClientFactory`, `LlmClientFactory`, the registry of the providers a host gave) and `Providers/` (the `ILlmProvider` seam and `LlmLimits`; each SDK is a library on core, CL57); `Caching/` (how a provider marks a request for its prompt cache: the strategy, the no-op default, the middleware); `UsageMapping/` (a provider's usage into our record: the mapper and the recording middleware); `Thinking/` (what a resumed chat does with saved thinking once its tools moved: the strategy and the default that strips it); `ToolSearch/` (how a provider lets tools wait to be found, F97.3: the strategy and the default that sends every tool); `Failures/` (what a model's failure means, F8: the strategy that names it, the client that asks again before any words, the account limit's exception) |
| `Delegation/` | Asking another agent by its address or handing work to a lookup agent: `Agents/` (`AskAgent`, `ReadAgentWork`), `Addresses/` (an address resolved), `Sequences/` (an identity's fixed order of agents: its rules and the runner that asks each step, F176), the lookup agents' runner (`LookupAsk`), the sub-sessions (`SubSessions/`: their usage roll-up at the top, `Streams/` what passes between parent and child, `Peers/` a sub-session on another instance) and the usage they roll up. The engine's own (ADR 0031, ADR 0117) |
| `Web/` | The seam for what the engine needs from the web (CL33): `IWebAccess` (the search provider, the browser if any, the renderer, a fetcher per call), `NoWebAccess` (every part says it isn't set up) and `WebParts` (web access from parts given). The browser, search, rendering, robots and the recorders are `LouisAgent.Core.Web`'s, which a host hands in through `HostServices` |
| `Sessions/` | What a host sets for one session's turn and the tools read: the user's place (F22) and the attachments at the top; `SubSessions/` (the sub-sessions a chat keeps, F26, and the live feed of a child's events). Not what the model can do, and not the loop |
| `Prompting/` | Loading the markdown skills and a session's role into the prompt, and the skills the agent keeps: the contract at the top (`ISkillProvider`, the embedded files, `SkillFolder`: where a file comes from), its implementations in `Providers/`, in `Languages/` the script languages a fence can name (`ScriptLanguage`, a leaf every other folder may use), in `Headers/` every prompt's front matter (`PromptHeaders`, `PromptCatalog`, CL27), and in `Roles/` what a session is (`RoleCatalog`, CL13; `RoleFiles`: which roles this instance offers); `RoleLevel` sits at the top |
| `Guardrails/` | Pure safety checks, no model: `Auth/` (the hosts' key check, failing closed, FX18), `Network/` (the SSRF guard and the address it blocks). The workspace boundary and the sensitive files are `LouisAgent.Abstractions`', in its `Guardrails/Workspace/`. The guards that call a model are in `Agent/` |
| `Usage/` | The ledger: `Records/` (a record, its tokens and cost, its purpose, the turn's scope and tags, a visitor's day among them), `Sessions/` (a host session's finished turns), `Periods/` (a day or a month a record falls in, by its UTC day), `Sinks/` (where records go: the monthly JSONL file, and the running total over it a budget reads; in `Totals/` what that total is made of), `Reports/` (reading a ledger back: totals, the usage text every host shows, the lifetime cost, the cache gaps) |
| `Audit/` | The audit record of what an agent did, apart from the ledger and the logs: `Records/` (one line's record: the call, its effect, its stage and its outcome, and the one set of JSON options it is written with), `Integrity/` (the envelope each record is wrapped in, the hash that chains the lines and where a chain ends, the torn bytes a cut-off write leaves, which the next line names, and in `Reading/` the one strict reader of a line, with why a line fails it), `Sinks/` (what a host hands in, the sink that chains each record over a store, and the one that keeps none, so no tool runs), `Files/` (the default store, monthly files under a per-folder gate and an append lock, this process's writer of a folder, and recovery, which ends a gone writer's open starts as unknown and then clears away its lock file; in `Segments/` the files' names and their lines read as on the disk), `Verification/` (the verifier, naming the first place the chain breaks), `Platform/` (the OS's file lock, its folder sync, and the guarantee a flushed write gives here), `Messages/`. It never references `Agent/` |
| `Telemetry/` | A turn's span on our own source (`TurnSpans`, F52), the last-chance handler for a crash, and the seam for what a host does with telemetry (CL33): `IHostTelemetry` (the log sinks, start, flush) and `NoTelemetry`. The OpenTelemetry tracer and the collector's sink are `LouisAgent.Core.Telemetry`'s, handed in through `HostServices` |
| `Pricing/` | `Prices/` (the price table and its loader, a model's prices, the cost calculator, the sink that prices each record), `Rates/` (exchange rates and their loader, the display currency; `Mappers/`: a provider's reply into our format), `Highest/` (the most a request that ended early can have cost, for holding a limit) |
| `Hosting/` | Bootstrap shared by every host: `AgentHost` (the flow), its context, the engine factory, `HostServices` (what a program hands in: web, telemetry, discovery, approvals), the ledger and the tools-only client at the top; `Builder/` (the one call a host's program makes, `AddLouisAgent`, and the `LouisAgentBuilder` it names its parts and catalogue on; in `ProgramFiles/` the check that a program started in its folder); `Discovery/` (the seam for tools found outside the engine, with its Null Object; Rider's is the ACP server's); `Audit/` (the host's audit record: the program's own sink, else the file under the log folder, recovered at start and its guarantee logged); `Engines/` (the factory's parts, which `AgentHost` assembles, the `ProfileEngineBuilder` that makes one profile's engine, the cache and the key it holds engines by), `Prompts/` (the system prompt assembled from skill files), `SessionLlms/` (the LLM profiles a session may name, every one `Llm:Profiles` lists) |
| `Config/`, `Messages/`, `Logging/` | Settings; message enums; logging (`AgentLogging`: Serilog behind `ILogger`) |

## Messages and logging

**No message text inline in C#.** Every message is a member of a message enum. Its `[Description]` is the text, a
template with **named** holes, and the holes are a record the member names. From the engine's turn:

```csharp
public enum AgentLogMessage
{
    [Description("Reply cut off by the output limit ({MaxOutputTokens} tokens); asking the model to continue")]
    [Holes(typeof(ReplyCutOffHoles))]
    ReplyCutOff,
}

public sealed record ReplyCutOffHoles(int MaxOutputTokens);

var outputLimit = new ReplyCutOffHoles(MaxOutputTokens);
Log.Log(LogLevel.Warning, AgentLogMessage.ReplyCutOff, outputLimit);   // the holes are kept as fields
```

A text is built the same way, with `MessageText.Format(Member, holes)`. A `tag:` argument on a log call sets the
console's label: `tag: "MCP"` gives `[MCP] …`.

- **What counts:** exception messages, log lines, the error strings tools return to the model, and user-facing
  text (`/usage`, the usage line, CLI help).
- **Where an enum lives.** Enums go by kind and area. The shared `ErrorMessage` and `UserText` sit in core's
  `Messages/`, and the shared `ToolMessage` in `LouisAgent.Abstractions`'. An area's own sit in its `Messages/`
  folder, named `{Area}ToolMessage`, `{Area}LogMessage` or `{Area}ErrorMessage`. A text two areas use stays
  shared. Each member is named for what happened, not for its wording.
- **Each host keeps its own texts** in its own `Messages/` folder
  ([hosts-and-web.md](../../../.claude/rules/hosts-and-web.md#each-hosts-own-texts)).
- **Not messages:** prompts (the system prompt and procedures in the prompt folders, and the orchestrator's triage
  and fix prompts), keywords another program matches on (`FIX-RESULT`, `DECISION`, `PASS`/`FAIL`, `VERIFIED`), the comms
  log's Markdown layout, and key=value or table formatting.
- **Text the model reads is pinned.** `ToolMessageSnapshotTests` renders every `*ToolMessage` enum's template, the
  shared one and each area's, into `ToolMessageSnapshot.json`, keyed by member name, as the model-request snapshot
  does for the tools and the prompt. No two of them share a member name, and a test holds that. A deliberate
  change regenerates it ([golden files](../../docs/guides/write-tests.md#regenerate-a-golden-file)). Numbers in
  messages are invariant (`12,345`).
- **A unit test checks every message enum** (`MessageEnumTests`, with `LouisAgent.Abstractions.Testing`'s checks): a
  `[Description]` each, well-formed holes, a holes record that matches, none missing.

### Logging

- **Logging goes through `ILogger`** (Microsoft.Extensions.Logging), with Serilog behind it, configured in code
  by `Logging/AgentLogging`. `AgentHost` does it; another agent on core calls `ShowOnConsole`, then `Configure`.
- **Get a logger with `AgentLogging.For<T>()`**, and log a message member with its holes (`MessageLogging`).
  Values bind to holes by name, and a missing one throws.
- **The console is stderr only**, since stdout carries the ACP and MCP protocols. A line reads `[INFO] …`,
  `[WARN] …` or `[ERROR] …`, or carries the call's `tag:`, as `[TOOL]`, `[MCP]` or `[orchestrator]`.
- **With `Agent:LogDirectory`** there is a run file per process, `agent-{host}-{time}-{pid}.log`, with every
  line and the time. The records, `oversized-tool-results.jsonl` and `truncated-tool-calls.jsonl`, are written by
  `ToolCallRecords` as JSON lines in their own shape. `RecordFormatter` writes `timestamp` and the record's fields
  in camelCase, and nothing of Serilog's, since tools read them.
- **Screen text is not logging.** The CLI's usage line and the usage probe's errors are written to `Console.Error`
  directly, from their enums, so they stay out of the run file.

## Building an identity or a pack

The steps are [Build a pack](../../docs/guides/build-a-pack.md) and
[Build an identity](../../docs/guides/build-an-identity.md), each with its review checklist at the end. They follow
two rules:

- **Core is the engine, and names no product, shop or country**
  ([ADR 0027](../../docs/adr/0027-engine-identities-and-packs.md)). `ArchitectureTests` holds it in the
  model-visible text and in the comments, this file included.
- **Packs stay convertible to MCP** ([ADR 0028](../../docs/adr/0028-packs-stay-convertible-to-mcp.md)).
  `PackConvertibilityTests` holds the shapes, and the rest is reviewed by hand.

Only a demo's own project under `demos/` knows its identities and packs.

## Building another agent on core

- **One way in.** `AgentEngine.CreateBuilder(skills, model, options, limits)` (the host's `EngineLimits`, bound
  from its settings), a `With…` call per part, then `Build()`; a new part is an `AgentEngineParts` property and a
  builder call. `.WithToolsets(…)` gives an agent only your tool objects (plus `GetToday`), not a catalogue's.
- **Its prompt.** Build its system prompt from your own skill files, with `CompositeSkillProvider` and
  `MarkdownSkillProvider`.
- **Its usage and its audit.** `.WithUsage(UsageLedger.Open(options, limits.Host), clientFactory.CreateUsageMapper(llm))`,
  a `UsageScope` per turn with a `UsageTags` run id if it has one, and `.WithAudit(AuditRecord.Open(options, limits.Host, own: null))`: an engine with no sink runs no tool.

`LouisAgent.Orchestrator` does exactly this, and its `Program.cs` is the example.

## Changing the LLM

It is configuration only: see [MODELS.md](../../docs/MODELS.md). `Llm:Profile` picks one of the profiles a
program's `appsettings.json` lists under `Llm:Profiles`.

- **A new model also needs its prices** in each demo's `config/prices.json`. Without them its cost is recorded as
  unknown.
- **Run `src/tools/LouisAgent.UsageProbe`** before trusting a new provider's usage numbers.
- **Provider differences belong in the provider's own library on core**: `LouisAgent.Core.Anthropic`,
  `.Core.Ollama`, `.Core.OpenAi`. Each is an `ILlmProvider` with the client, the usage mapper and the prompt
  caching. Never in core, `AgentEngine` or the tools. A program names the providers it wants on the builder
  (`agent.Anthropic()`), or in a `HostServices` it builds by hand.
- **Where providers need different logic for the same concern, write it as a strategy**: an interface, one
  implementation per provider that differs, plus a default, chosen once by the provider's `ILlmProvider`, as
  `IUsageMapper` is
  ([Architecture: Provider strategies](../../docs/architecture/05-building-block-view.md#provider-strategies)).
  Never branch on the provider's name anywhere else.
