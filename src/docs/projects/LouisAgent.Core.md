# LouisAgent.Core — design

> **Kind:** library (`net11.0`) · **Path:** `src/engine/LouisAgent.Core/` · **References:** LouisAgent.Abstractions,
> LouisAgent.Core.Web.Abstractions, LouisAgent.Choices, LouisAgent.SessionStream, Microsoft.Extensions.AI, dotenv.net, Serilog, YamlDotNet (a prompt's
> header, CL27); no model's SDK · **Used by:** every host, the orchestrator, the tests
> **Also shows:** `composite-structure`, `component`

![The engine, and its parts: the loop, the guards, usage, skills and prompts, providers and bootstrap](diagrams/LouisAgent.Core.svg)

## Purpose

Core is the engine. It's everything that makes louis-agent an agent, no matter how you talk to it. That's the loop
that runs the model's tool calls, the guards around them, the skills and prompts, the seam to the model's provider,
the usage ledger, the settings, the logging and the start-up.

The hosts are the doors in. The terminal (CLI), Rider, the HTTP API and the MCP server each speak their own
protocol, and all they do is translate it to and from `AgentEngine`. So when you want the agent to behave
differently, the change belongs here, not in a host.

Core holds no tool the model asks for, and no model's SDK. The tools come in packs, and each provider's SDK comes as
its own small library, which a host's program hands in. So core alone is the loop and its rules.

This doc first walks you through one turn, from a message coming in to the answer going out. Then it tells the
parts that make a turn work, one at a time. At the end there's a table of every folder and type, for when you need
to find something.

## How it works

Here's one turn from start to finish, before we look at each part on its own.

![One turn: the message is appended, the model asked, each tool call run behind the guards round after round, and the whole turn appended at the end](diagrams/LouisAgent.Core-flow.svg)

![LouisAgent.Core: How it works](diagrams/LouisAgent.Core-how-it-works.svg)

### 1. Starting up

A program names what its host is made of in one call on .NET's host builder, `builder.AddLouisAgent(agent => …)`:
its catalogue of identities and packs, and the parts core doesn't ship, which are how to reach the web, the
telemetry, a tool discovery, and the model providers (part 18 tells the builder). Beneath it, every host starts the
engine the same way, with `AgentHost.Build()`, handing over that catalogue and a `HostServices` that holds the parts.
Whatever the program leaves out is replaced by one that does nothing, so core alone runs with no web, no tracer and
no model.

A program whose packs need a model of their own hands over its catalogue as a function instead:
`AgentHost.Build(models => …, services)`. The host calls that function once, partway through starting up, with the
models a pack's tool may be given, and the function builds the catalogue with them, so each pack gets the model the
program picked for it in code. Part 15 tells that story. A program that passes a finished catalogue goes the same
way, its catalogue simply ignoring the models.

The settings are already read by then. The program's builder read its `appsettings.json`, its environment's file,
the developer's user secrets in a local run, and the environment, a later one winning, and `AddLouisAgent` bound
them once into one `CoreSettings`: the engine's `AgentOptions`, the models' `LlmSettings` and the engine's limits,
each checked as the host starts. So `AgentHost` starts with finished values, and starts logging, then the telemetry.

Next it creates the chat client (the thing that talks to the model), loads the prices and the exchange rates, and
picks the display currency. It loads every LLM profile the settings list, which a session may name by its pair, and checks the
lookup agents' models.

Then it opens the usage ledger and the eval's store of recordings, once each, and wraps the instance's model and
each profile's into the models a pack's tool may be given (`ToolModels`). Only now does it have the catalogue: it
calls the program's function with those models, or takes the catalogue it was handed. It registers the prompts of
the catalogue's identities and packs, and checks that every role named in `Agent:RolesEnabled` and the default mode can
be found, and that every model and effort a prompt's header names is a pair this host runs. A missing identity or a
pair the host doesn't run stops the host here, not at its first chat.

Then it assembles, once, what every engine of the instance shares: one `AgentEngineFactoryParts`, which takes the
model, the settings and the engines' defaults through its constructor. The defaults are one `AgentEngineParts`,
built on the host's limits and handed over whole: the tool support, the ledger, the usage mapping, the display currency, the thinking, the
provider's stale-thinking and tool-search strategies, the approval policy, and the same recordings store with one
clock over it. The catalogue and the LLM profiles sit beside them. It builds the `AgentEngineFactory` from it, and
from that the host's own engine, with every toolset this instance can load. That's the engine the CLI and Rider use. The engine loads the tools the agent built for itself that you've
already approved. Last, it starts whatever tool discovery the program handed it. Today that's Rider's, which comes
from the ACP server.

The MCP server doesn't need a model, because the client on the other side brings its own. So it calls
`BuildToolHost()` instead, which does the same work without the model.

*Decided in:* CL57, CL33.

### 2. A turn

A turn starts when a host hands the engine your message, through `StreamPromptAsync` (streamed) or
`ProcessPromptAsync` (all at once). The engine adds your message to the conversation's history. Then it sends the
model three things: the history, the tools it may call, and the reasoning settings.

The tools are the conversation's own. At its first turn the conversation takes a copy of the engine's tools, and
every request of that chat sends the copy from then on. That matters because the model checks its earlier thinking
against everything it was sent before, the tools included, and a list that changed under it can make a request fail.
So a tool the agent makes, or one you approve or reject, changes the engine's tools, and the next chat gets them. The
copy keeps each tool as it was first sent: an approved tool's new description waits for the next chat. A tool you
rejected stays in an open chat's list, so nothing it was sent changes, but a call to it is answered as rejected and
never runs. The system
prompt is the same: it is written once, when the conversation starts, and skills written or reloaded mid-chat reach
the next chat's prompt, never the open one's.
Engines are shared by every chat with the same toolsets, so this also keeps one chat's new tool out of another's.
The loop's final request, after ten rounds, puts the tools back with tool mode none; it reads them from the turn's
scope, `TurnTools`, so it sends the conversation's copy too, never the engine's list as it stands then.

The model usually answers by asking for a tool. `FunctionInvokingChatClient`, from Microsoft.Extensions.AI, runs
that tool, gives the model the result, and asks again. It keeps going like that for up to 10 rounds. While it
works, everything streams back to the host as it happens: the model's thinking, its text, each tool call and each
result.

A tool that fails doesn't end the turn. The model reads the failure's message as the call's result and can try
something else. A round that failed counts like any other, however many fail in a row. So even when every round fails,
the loop still makes its final request, and the person gets an answer in words instead of the tool's error.

When the turn is done, the whole turn is added to the history in one piece.

A streamed turn can also end early: the provider fails, the person stops it, or the client goes away. What its tools
did still happened, so the chat keeps it. `StreamedReply` collects each reply as it streams. Closed before the reply
is finished, it adds everything up to the last tool call or result, the finished rounds with their signed thinking,
and leaves out what comes after: the half-written answer and half a thought. It leaves out a request for approval
too, so nothing waits for an answer the person may never have been asked for. A call with no result gets one that says
it may or may not have run and to check before making it again, in one message right after the calls. So the next
message's model reads what was done and doesn't do it twice. The reply all at once, `ProcessPromptAsync`, has no
updates to collect, so one that fails keeps none of it.

Some tools end a turn on purpose. A tool marked `[EndsTurn]`, such as one that offers the person a choice or a
form, ends the turn once it has worked. A refused call ends nothing, since the model will ask again. Such a tool
carries the person's words itself: its parameter named `EndsTurnAttribute.Answer` (`answer`) holds the whole answer
they read, and a client draws it from the call's input. That is what lets the answer reach them exactly as written on
every model, since some of Anthropic's models turn text written before a tool call into a thinking block that comes
back empty or as a summary. So the engine never asks whether text came before the call: the tool checks its own
answer and refuses an empty one, and the engine refuses a call that leaves it out, as it does any missing argument.
A forced call, below, carries its answer too. And an identity
may say every answer ends with one tool, as the guide always ends with its offer of choices. When an answer ends
without it, or called it and was refused, since a refused call ended nothing, the engine asks the model for it again, starting from the turn's own options, and while it waits only
that tool runs: any other call gets an error that names the tool still owed. How the model is asked depends on the
model, so its provider decides. A model that may be made to call one tool is made to, with no thinking asked for. One
that answers such a request with an error, as Anthropic's newest models do, is asked with the very same tools and
left to choose, since changing the tools would break the check the model makes of its thinking against them. An
answer that still doesn't call it is asked again, up to `Limits:Turns:EndingAsks` times in all (2 by default), the
later notices saying it is asking again. After that the turn fails with an `OwedToolMissingException`, which the API
streams as `ending_missing_error`, rather than leave the person with no next step. The engine doesn't ask when the
person said one of the identity's stops, when another tool already ended the turn, or when the answer asked another
agent, who may be waiting for the person.

Every tool also says what it does to the world, in MCP's four words: whether it only reads, whether it can destroy
something, whether calling it twice leaves the same state as once, and whether it reaches past this machine. A pack's
tool says it with `[ToolEffect]` on its method, from `LouisAgent.Abstractions`, and the engine's own tools do the same.
When the engine makes a tool's function, it reads that once into a `ToolEffect` and puts it in the function's
`AdditionalProperties`, under a key named for the type. So anything later, the MCP server's annotations or a policy
that asks before a risky call, asks the function with `ToolEffect.Of(tool)` and never looks at an attribute. The
effect survives a wrapper too, as on the skill door. A tool method with no `[ToolEffect]` is refused right there, when
its function is made, with an error that names the tool and its class, whichever assembly it comes from. Every
registration goes through that one place, so a host stops when it builds its first engine, for each toolset it
loads then, and a role's optional toolset stops the first session that opens it. Only a function made some other
way can still carry no effect, and it reads as `ToolEffect.Undeclared`: destructive and open-world, so what was never
said gets more care, not less. A toolset's `ParallelSafe` answers a different question, whether calls may run at
once, and implies nothing about a tool's effect.

The engine's own eight tools are declared from what each does. `GetToday` and `ReadSkill` only read, on this machine:
read-only, idempotent and closed-world. `ReadAgentWork` only reads too, but it may ask another agent's server for that
agent's work, so it is open-world. `FindTool` and `ReloadSkills` change what the chat can call, the tools it found or
the skills read again from disk, but destroy nothing, so they are neither read-only nor destructive, and a repeat
leaves the same state. `UseSkill` runs a skill's script when it is given arguments, and `CreateSkill` runs the new
skill's example, so both start a process and count as destructive and open-world, as the shell's tools do. `AskAgent`
hands work to another agent, on this server or another, so it is open-world and not idempotent. But asking changes
nothing itself, so it isn't destructive. Whatever the asked agent then does runs in a session of its own, where its
own tools meet its own host's policy. What it is asked is words to its model there, never a command or an approval,
since only the operator's line in the operator's own chat is one, and a visitor's ask stays a visitor's, who may
approve nothing.
`EveryEngineToolDeclaresItsEffectTests` holds every one of them declared.

A host's approval policy reads those effects. Each turn, `ToolGate` asks the policy about every tool, for the turn's
identity, and the policy answers run, ask, ask every time or refuse. A tool to ask about stops the turn before it runs,
and waits for a person's answer. One rule sits above every policy: a visitor may approve nothing. The host marks a visitor's turn
on its `TurnIdentity` (`IsVisitor`), from how the session was opened and never from a name or the screen, and in
such a turn a tool the policy would ask about is refused instead. The call never runs, the model reads the refusal as
its result, and no question is left waiting for someone who may not answer it. No host's policy can loosen this, so a
new site doesn't have to remember it.

A model sends its words in bursts: sometimes a word, sometimes a sentence at once. A host can ask the engine to
even them out, with `Agent:StreamPace` on. Then `StreamPromptAsync` hands the turn out through `turn.Paced(clock)`, a
stream operator that changes when the text comes, not what comes.

Inside it, a reader takes the turn into a queue as fast as it arrives, so the turn is never held back. About thirty
times a second, a writer hands out what the pace allows. It cuts back to the last whole word, so no word, character or
markdown mark is split across two pieces.

The pace is `WordPace`, in the shared `LouisAgent.SessionStream`, and the web's caption paces its words by the same
rule. It's 90 letters a second while little is waiting. With more waiting, it goes fast enough to show it within a
second, so it never falls behind a fast model and never jumps.

Anything that isn't text keeps its place: a tool call, the thinking, the usage or the end. It waits while the text
before it finishes at the finishing pace, about a second and a quarter for a couple of hundred letters. Then it goes
out as it was. An error in the turn reaches the host after the text before it, and a cancelled turn stops the reader.

The pacing sits after the turn on purpose. The model call, the tool loop, the usage records, the traces and the
history all run at the model's own speed. So turning it on slows no agent's work, and changes no cost or timing the
engine records; only what a host reads is spread out. It's off by default, so the evals, which run their turns through
the API, keep their speed. Words need pacing only once on their way to a reader. A host that turns this on serves a
page that leaves its own pacing off, and the other way round.

### 3. The guards around every tool call

A tool call can go wrong in a few ways, and each one has a guard.

A tool can hand back far too much. If a result is over 50,000 characters, a separate model call, with no tools,
summarises it first, so the model's context doesn't fill up with one page. What it hands the summary model is the
result inside an outside-text frame named by the tool, with the agent's task beside it only to judge what matters.
The summary isn't free text: the call asks for a record, through the response format every provider takes, of one
line on what the tool returned and the facts its output says or shows, in the third person. The record is checked in
code before the agent reads it. A summary with no facts or an empty line is refused. So is one that speaks instead of
reporting: a line that opens as a speaker does, with a greeting, a yes, a "let me" or a "you", or one that says "I"
anywhere, as a summary that set out to answer the person would. A fit one is laid out as its line and a fact to a
line, and goes back inside a frame too. If the summary fails, or isn't fit, the result is cut to 50,000 characters
and then framed, so the frame closes whatever was cut away, and the log says why. A frame
already in the result, a page's, sits inside the tool's frame with its lines made harmless, so there is only ever one
frame the model can read as open or closed. The frame's boundary is made from the text, so a replay sends the summary
model the same bytes and finds its recorded answer.

The model can also get cut off by its output limit halfway through writing a call. A half-written call is never
run. When the turn is streaming, the model is asked to carry on instead, up to 3 times.

When a call leaves out an argument the tool needs, the tool isn't run. The model is told which arguments are
missing, each with its description in the tool's own words, so it learns what to send.

And if a tool throws an exception, the engine doesn't crash. The exception's message goes back to the model as the
tool's answer, so the model can see what went wrong and try something else.

### 4. Measuring what every request uses

Every request to the model is measured. `UsageRecordingChatClient` sits inside the tool loop. So each tool round
and each summary is its own request, with its own line in the usage ledger (the file where every request is
written down).

A line holds the token counts, the model, how long it took, why the model stopped, and the `UsageScope` the host
opened for the turn. The scope says which host, session and turn it was, why the request was made, and any task,
run or service tags. The token counts come from the provider's `IUsageMapper`, since every provider reports them a
bit differently.

A line holds counts and ids only. The prompt's text is never written. And if a request is cancelled before it
finishes, it's still written down, with its tokens as unknown rather than 0, because 0 would be a lie. A request that
times out ends the same way, as `cancelled`. An answer that breaks off after its first words is written down too, as
`failed`. But when the provider refuses before a single word, because it is busy or the request is wrong, nothing was
made, so no line is written.

A line like that also says the most the request can have used, in a field of its own, `most`. It is a bound and never a
count: the tokens and the cost beside it stay unknown, and no total adds it up as either. `MostTokens` works it out.
The reply counts at the longest it was allowed. The prompt counts exactly when the provider had already counted it,
which Claude does as its stream opens; `IUsageMapper.MapPrompt` reads that. Otherwise the prompt counts as the bytes
that were sent, since a token is one byte or more, and that can be several times too high.

Some of a prompt is more tokens than its bytes say, so three numbers are added to them. They are Claude's, the highest
of any of its models. A [picture](https://platform.claude.com/docs/en/build-with-claude/vision) is read by its size when
drawn, so a small file can hold a large one. Each picture adds 4,784 tokens, the most Claude makes of one. A request
with tools adds 804, the most Claude puts in of
[its own words about using them](https://platform.claude.com/docs/en/agents-and-tools/tool-use/overview). And for some
pieces the bytes say nothing useful: a PDF, whose every page is read as text and as a picture, or a file sent only by
its address or its id. A prompt that holds one, also inside a tool's result, counts as 1,000,000 tokens, the largest
prompt [any Claude model takes](https://platform.claude.com/docs/en/build-with-claude/context-windows), however many
such pieces it has. If the bytes come to more than that, they count.

A tool may hand back something that can't be written as JSON, such as a text holding half a character pair. Then only that value counts by
its own text, and all the rest still counts as it was sent, so working out the bound never throws and the stop or the
failure reaches the caller as it was. The model on such a line is the one that was asked when no reply came to name
it. A turn that was stopped before its next request went out leaves a line with no bound, because that request used
nothing.

*Decided in:* F1, FX9.

### 5. Putting a price on it

`PricingUsageSink` wraps the ledger, so each record gets its price at the moment it's written. The price table is
loaded once, by `AgentHost`. It comes from `Agent:PricesUrl` if that answers within the host's wait, 10 seconds by default
(the API serves its own at `GET /v1/prices`), or else from `Agent:PricesFile`; with neither, costs are recorded as
unknown.

`PriceTable.Find` finds a model's price by the longest matching start of its name. `CostCalculator` then works out
the cost. It picks the price tier from the whole prompt: the input, the cache reads and the cache writes together.
Some models have a `long_prompt` tier. Haiku 5.5 is one: above 100,000 tokens, the whole request costs more, not
just the part past the line. Cache writes are priced by how long they're kept, and the result is rounded to 6
decimals. Thinking is already counted inside `output`, so it isn't added on top.

A record's `cost` names the table's `as_of` date. That way a later price change never rewrites an old record. And
when there's no price for a model, the cost is `null`, never 0.

A request that ended early has no known cost, and its line keeps `null`. What it can have cost at the most is another
question, and `HighestPrice` answers that one, from the line's `most`. Tokens the provider counted are priced at their
own kind. A prompt it didn't count is priced as the dearest kind there is, and a cache write with no lifetime at
the dearer of the two. The long prompt's prices apply when the bound is over its line. The answer is never written on
the record. A model with no price has no highest price either.

Over the pricing sits a running total, `SpendTally`, so a budget can ask how much has been spent without reading the
file. `UsageLedger.Open` hands it back as the host's ledger: each record goes to the pricing and the file first, and
the total then adds what was stored, price and all. It keeps one sum per session, run and task, per visitor's day,
per service's day and month, and for the day and the month, each named by a `SpendKey`. When the host starts it reads
this month's file once, so a restart forgets nothing; a line of it that isn't a record, as a crash in the middle of
a write leaves, is logged with its number and left out rather than stopping the host. When the day turns the day's
sums start again, and when the month turns every sum does, as a fresh read of the new month would.

The total answers two questions, and they are kept apart. `Spent` is what is known to be spent, and it is the one a
person is shown. `TowardLimit` is what counts toward a limit: the known costs, and each answer that ended early at its
`HighestPrice`. That price is worked out from the line's `most` when the line is counted, live and at start-up alike,
so a stopped or failed answer counts the same after a restart, and the ledger never holds the amount. A request on a
model with no price adds nothing to either, and its model is logged once.

A subagent's request is counted once in both, in two ways. In `Spent` it counts only toward the subagent's own
session: its parent writes a roll-up row for it, and that row is what reaches the parent's session, the run, the
visitor, the day and the month, whether the subagent ran here or on another instance. A record answers that itself,
`UsageRecord.IsRolledUpByItsParent`, so every reader of the ledger that adds up beyond one session asks it the same
way. But a subagent that is stopped never gets a roll-up. So `TowardLimit` counts its requests as they are made, for
its own session and for every chat above it, which `AskingChats` finds from each line's parent. When a roll-up does
come, only what wasn't counted yet is added: nothing for a subagent that ran here, all of it for one on another
instance. A subagent whose asking chat isn't on this instance counts its known costs for itself alone, since that
chat's own roll-up carries them, and its stopped answers toward every total its line names. The one place this can
count less than was spent is a chat that asks a subagent here which is stopped, and later one on another instance: the
second roll-up is lowered by what the first had already counted. It never counts less than `Spent`. The host hands the
total on as `AgentHostContext.Spending`.

Of each chat, `AskingChats` keeps only a `CountedChat`: who asked for it and the names its totals go by, never its
ledger lines. When the month turns, what each chat was counted for starts again with the sums, but who asked whom is
kept, because a chat can be open across midnight and its subagent stopped just after. A chat with no line in the month
that ended is let go then, so there are never more than two months of chats in memory.

Before each request goes out, the turn's budgets are asked whether it may. `BudgetCheckingChatClient` sits inside
the tool loop, just before the usage recorder, and on the summaries' and the tools' clients too, so every round and
every summary is asked. It finds the question on the turn's `UsageScope`: a host that has budgets puts an
`IBudgetCheck` there when it opens the turn, and a scope opened inside it, a summary's or a subagent's, keeps it. The
check's answer is a `BudgetVerdict`. When it names a budget at its limit, nothing is sent and the turn ends with a
`BudgetReachedException` carrying that budget, what is known to be spent, when it opens again and whether the budget
asks to go on rather than only stopping (`BudgetReached.Asks`). The amount can be under the limit, so its words say
the two apart and say how a stopped answer counts. A refused request never
reached the model, so the ledger has no line for it. When it carries warnings, the request goes and the warnings
wait on the scope, passed up to the turn's, until the host takes them to send. A turn with no check, as in the CLI or
Rider, is never stopped. The engine never knows whose budgets they are: that is the host's.

*Decided in:* F2, F7.2, [ADR 0007](../adr/0007-measure-every-request.md).

### 6. Showing you what it cost

The turn's `UsageScope` collects its priced records as they come in. A summary request counts toward its own
turn. When the agent asks another agent, that whole conversation counts toward the parent's turn as one
`sub_session` record per reply.

Every host shows the same totals, from `UsageReport.Total`, each in its own place. The API sends them on
`message_delta`, and on the `error` event when a turn fails. The web apps show them per answer and per chat. The
CLI shows them after each answer. Rider shows them when `Agent:UsageInChat` is on. And `/usage` gives you a session's
total.

A turn's line keeps the four kinds of token apart (in, cache write, cached, out), because each one has its own
price. It also tells you how many requests it couldn't put a price on.

*Decided in:* F3, FX6.

### 7. Showing it in your currency

The ledger always stays in the currency the bill comes in, which is US dollars. A host only converts when it
shows you a total. It uses `Agent:DisplayCurrency` if you set it, or else the currency of `Agent:HostCulture`.

`Agent:HostCulture` is named in a program's settings files, and `usage-probe --host-culture` says the line to add.
That's because a container can't see which region you're in, and running the whole container in your culture would
change the number format of every tool.

The exchange rates come from `Agent:RatesUrl`, which is Frankfurter by default. An `IRatesMapper` turns that reply
into our own `rates.json` shape. If it can't be reached, the file `Agent:RatesFile` names is used. If a rate is
missing, you see the figure as charged, never a guess.

Amounts always use `.` for the decimal point (`R35.00`). And a currency symbol that would be confused with `$` is
written as its code instead.

*Decided in:* F14.

### 8. Prompt caching

The model's provider can keep the start of a prompt it has seen recently, so the next request that starts the same
way is cheaper and faster. That's prompt caching. `PromptCachingChatClient` sits innermost, right around every
provider's client. It asks the provider's `IPromptCachingStrategy` how to mark the request: `AnthropicPromptCaching`
for Claude, `NoPromptCaching` everywhere else.

There are two markers. The first goes on a copy of the system prompt's last block. It caches the tools and the
system prompt, for as long as the profile's `CacheTtl` says: 5 minutes by default, or an hour. The second is Anthropic's
automatic marker for the conversation, which is always 5 minutes. The history we store is never marked itself.

A cache only works if the start of the prompt is the same, byte for byte, every time. Three things keep it that
way. The tools are sorted by name (and two tools with the same name stop the start-up). The system prompt holds
nothing that changes per request. And thinking is fixed for each engine.

You can turn it all off with the profile's `Cache` set to `off`. And `usage-probe --cache-gaps` reads the gaps between requests in a
ledger, to help you pick the lifetime.

*Decided in:* F4.

### 9. Toolsets per session, and asking another agent

Nothing loads at start-up. Instead, a session names its toolsets when it opens, and keeps them for its whole life.
`AgentEngineFactory` keeps one engine per sorted list of toolsets, up to 16 of them, all sharing the chat client,
the ledger and the settings. The system prompt only carries the guides of that session's toolsets
(`ToolsetCatalog`). A session that names no toolsets gets `skills`.

The factory is the coordinator. It checks a request (the role's file, the pair, which it resolves to a profile before any engine is built and refuses with the host's pairs when the host has none like it, a lookup agent's tool), keeps
the engines, and hands the build of one it doesn't have to `ProfileEngineBuilder`. That builder starts from the
instance's defaults. On a session's own LLM profile, five parts come from that model (its tool support, its usage
mapping and its thinking, with no stale-thinking or tool-search strategy of the instance's provider) and three stay
the instance's (the ledger, the display currency and the approval policy), the host's objects carried by reference.
It makes the engine through the engine's own builder and logs the profile with an estimate of its fixed prefix. A
build that fails stays in the cache, so the next request for that profile fails the same way without building
again; the factory checks a request before the build for that reason, so a bad request never sticks.

Core itself offers two toolsets. `skills` holds the self-extension tools: the door that uses a skill, the tool
that makes one as a draft, and the reload that reads the skills from disk again. `agents` holds the tools for asking
another agent. Every other toolset is a pack's.

A toolset can be off, and it says why: a setting it lacks, or a reason of its own that is asked each time a chat opens.
A chat that needs such a toolset is refused with that reason, and one that named it with a `?` opens without it. A
toolset can also be on and still have something to tell, as when the server behind it has gone silent.
`GET /v1/toolsets` shows both.

A toolset's tools are usually methods of its pack's classes. They can also be functions that are ready-made, which is
how another MCP server's tools come in ([LouisAgent.Core.Mcp](LouisAgent.Core.Mcp.md)). The toolset then names them
itself, and each function carries a `ToolOrigin`, which says it came from elsewhere. Our own MCP server never gives
such a tool out again. A ready tool has to be one this process runs. One that runs elsewhere, such as at the
model's provider, is refused when the engine is built, since no policy could ask about it and no audit could record it.

An agent can ask another agent, by its address, with `AskAgent` from the `agents` toolset. There are fences
around that. The address has to be one the asking identity lists in its `Calls`. An address on another server, such
as `partner:shop`, must be on a peer named in `Agent:AgentPeers`, and is checked against that server's list of
identities first. That list is kept ten minutes, and every request carries the server's key from `Agent:PeerKeys`,
or `Agent:DefaultPeerApiKey` for a server with none of its own.

It allows at most 3 asks a turn, 5 minutes each, by default (`Limits:Delegation`). An agent already in the turn's
chain of asks is refused, so two agents can't ask each other round in a circle, and so is an ask deeper than
`Limits:Delegation:MaxDepth`. And the asked agent stops using tools once its prompt passes
`Limits:Delegation:SubSessionPromptBudget`, 80,000 tokens by default.

The chat keeps one conversation per address. So when you ask the same agent again, it carries on where it left
off. The asked agent's own file says which toolsets it loads.

A follow-up can be refused, and what happens then depends on whether the conversation is still there. While the agent
is still answering an earlier message, the conversation stays open and the model is told to wait. When the agent's
server has the conversation but can't open it right now (a `503`), as when a toolset lost its setting, the server keeps
it, so the chat keeps it too and the model reads the server's reason. When the server no longer has it, a new one
starts in the same call, and the answer says so. After any other failure nobody knows what state the agent's turn is
in, so the chat closes the conversation and deletes it there, and the next ask starts clean.

Its answer comes back framed as text from outside, the agent's address naming the frame, under a line built in code
from its own tool calls: who answered, and what each call gave back. It never says what the ask cost. An empty answer
is asked for once more. `ReadAgentWork` reads what an asked agent did, step by step, without its thinking, the latest
12,000 characters, framed the same way, and a lookup agent's answer is framed too. When someone else talks to an
agent the chat asked, such as a visitor in the business's own window, the chat's next turn is told so once, before the
person's words, as a fact with no word of the agent's: at the start of each turn `AskedWorkNotice` asks each asked
agent's server, all of them at once, how many times it was asked and compares that with what the chat has seen. After
each of the chat's own asks, `AskAgent` reads the server's count once and takes it as seen, so a message the engine
itself wrote to the agent during the ask, such as a reply cut off and carried on, is never told as the person's; a
server that can't say leaves the ask counted as one. Each `ReadAgentWork` also sets the count to the server's. A live run that records keeps a turn's notes by the turn's
number, in the session a person talks to only, and its free replay hands the same notes back with no server read, since the asks themselves are played back
there and no agent is kept. What an ask's child showed of itself is played back with the ask. While a live call
records, the tool's recorder keeps the start event of each session the call opened, the one that names the model and
effort the asked agent runs on, beside the call's answer, and a replay reports it to the host's feed again under the
same call, so the parent's stream shows the pair the child ran on live. Where a person sees an answer, the
frame and the line under it come off: an identity that relays answers whole shows the agent's own words. Each reply's
usage joins the parent's turn as one `sub_session` record.

An identity can also fix the order some of its agents run in, with a sequence. It lists a few of the addresses in its
`Calls`, in order, under a name. A sequence has no address of its own. When the model asks the first address, code
runs every step in turn and hands back one answer, and that counts as one of the turn's 3 asks. A later step asked on
its own is refused, with the address to ask instead. Each step is held to the same fences as one ask. By default a
step gets the first message with the answer of the step before, and a step that fails stops the sequence with its
reason. A sequence can choose otherwise: the whole conversation so far or only the answer before, and asking a failed
step once more or leaving it out. Each answer a step hands on is framed as that step's, and a step's whole input is
held to `Limits:Delegation:SequenceStepInputCharacters`, 50,000 characters by default: a first message over it is
refused before any step, the oldest answers are left out whole, and the newest is cut inside its frame. The whole
path is in
[How the agents talk](../AGENT_COMMUNICATION.md#a-fixed-order-sequences).

*Decided in:* F5, [ADR 0006](../adr/0006-toolsets-per-session.md), F127.3.1,
[ADR 0117](../adr/0117-one-address-for-every-agent-call.md), FX14, F26, F33,
[ADR 0025](../adr/0025-a-role-declares-its-toolsets.md).

### 10. Lookup agents

A lookup agent is a small helper on a cheap model. A subagent hands it one task and one of its own tools, so the
page the lookup agent reads never enters the subagent's context. Only its short answer comes back.

A lookup agent is asked with `AskAgent` too, by its address, which the identity lists in its `Calls`. It lives in
its agent's `lookups/{name}/voice.md` and loads the agent's `lookup.md` first (ADR 0021). It runs on this instance
only, one level down, on the model `Agent:LookupLlms` names, at most 16 a user turn, and is never kept. No prompt tells an
agent to ask one yet. Measuring the cook with them and without them is still open, as *F30's minions tested*.

A lookup agent's engine is small on purpose: the principles, its agent's base, its voice, and that one tool. If the
subagent hands it a tool it doesn't hold itself, the request is refused before any HTTP call is made.

An LLM profile is whole on its own, its key too. So a local model never picks up Claude's `Thinking` by
accident. A lookup agent's profile goes to the peer as its pair, the profile's alias and effort, since a pair is how a
session names its model, and the peer refuses one it doesn't offer (`GET /v1/llm-profiles` lists the ones it does).
Its profile `instance` sends no pair, so the peer runs it on its own. A lookup agent's own file names no model or
effort, and an ask of one that names a pair is refused, since the host sets its models.

*Decided in:* F30, FX16, F127.5.

### 11. The web

Core only holds the seam for the web, `IWebAccess`, and with no web set up, every part of it says so, so a tool can
tell the model why. The web tools themselves are the web pack's, and the parts behind the seam are
`LouisAgent.Core.Web`'s.

The agent searches with `WebSearch`, behind `IWebSearchProvider`: SearXNG running in Docker, or a search API (Google,
Tavily, DuckDuckGo). Some pages are drawn by JavaScript, so a plain fetch would come back empty. Those are read
through one headless Chrome behind `IPageRenderer`, driven by PuppeteerSharp over CDP (Chrome's remote-control
protocol).

The browser is locked down. Every request it makes is held to core's address rule (`SsrfGuard`), it can't open
WebSockets, and it runs on a network apart from the database. It also says honestly what it is
(`Agent:BrowserUserAgent`).

`Agent:WebReplay` records the pages a session reads and can play them back. That way an eval reads exactly the same web
twice.

Building it taught a few things worth knowing. The browser has to check every request a page makes, not just the
first address, because it follows redirects and loads images and scripts by itself. Request interception doesn't
see WebSockets, so `WebSocket` is made to refuse before the page's own scripts run, in every frame. A failed name
lookup counts as a refusal. The request handler catches everything, because an exception escaping its
`async void` would end the process and every chat with it. The turn's cancellation reaches the browser, which then
closes the page. And there's one guarded browser (`IWebBrowser`, also in `LouisAgent.Core.Web`) that serves the
renderer and every shop, with a visit that can carry its own cookies and one script of ours.

SearXNG is AGPL-3.0. We run it unchanged, beside us, over HTTP. The endpoint we sell uses a licensed search API
instead, because the search engines SearXNG asks don't license their results for that. On the day it was
measured, only Bing answered from Louis's address.

*Decided in:* F32 to F34, CL33, [ADR 0038](../adr/0038-the-browser-says-what-it-is.md),
[ADR 0023](../adr/0023-copyleft-service-beside-us.md).

### 12. Prompts and skills

The system prompt is assembled from skill files, in a fixed order. First come the principles every agent reads, then
the session's role and the identity's skills. Then come the guides of the session's toolsets. Every one of these
files is embedded in the assembly by level, with a header each that a strict reader checks, and nothing of the
prompt is read from disk. The skills the agent makes for itself are no part of it: the door, `UseSkill`, lists the
approved ones in its description and reads one when the model asks for it.

An identity's skills sit beside its voice. Some are always in the prompt. Others are listed by name only, and the
model reads one with `ReadSkill` when a question needs it. A session only has that tool when its identity has such a
skill, and only reads its own identity's.

A voice or a skill can also be written again for one model. A small model follows a long prompt badly, while the
prompt a larger model passes its evals on should stay as it is, so a file such as `voice.qwen3.5-4b.md` or
`skills/writing/SKILL.qwen3.5.md` stands beside the base file and only that model reads it. When an engine is built,
its model's name, the session's own profile's or the instance's, gives two keys: the whole name made safe for a file
name (`qwen3.5:4b` becomes `qwen3.5-4b`) and its family, the part before the `:` (`qwen3.5`). Each file of the role
and of the identity's skills is looked up with the exact key, then the family's, then as the base, and a family is
matched whole, so `qwen3` never reaches `qwen3.5`'s files. A model's file replaces its base's text, and a skill's may
say `load: left-out`, so that model neither has the skill in its prompt nor can read it. Only an identity's voices and
skills have such files: the principles and every toolset's guide, core's or a pack's, are read alike by every model.
A model no file is named for reads exactly the base files, so its prompt doesn't change by a byte. When the host
starts, `PromptVariantCheck` refuses a model's file with no base beside it, one outside an identity's folder, one
that names another level or other toolsets than its base (it stands in for that file, and a session opens with the
base's toolsets), and `left-out` anywhere but a model's own
file of a skill, so a skill can never vanish for every model. A role's name can't hold a model's file, so one is
never offered as a mode. `PromptVariant` holds the keys and the lookup; a key is the name as a file name holds it,
so two names a file name can't tell apart (`qwen3.5:4b`, `qwen3.5-4b`) share their files. `ProfileEngineBuilder`
logs the model each engine was built for and its keys, or that none was named.

*Decided in:* CL27, [ADR 0063](../adr/0063-a-prompt-says-what-it-is.md), F129,
[ADR 0114](../adr/0114-an-identitys-skills-load-always-or-on-demand.md).

### 13. Keeping the agent inside its fences

The file tools keep every path inside the workspace. A path can't climb out with `..`, and a symbolic link is
never followed. Secret files can't be read, written, searched or diffed at all: that's `.env*` (except templates
such as `.env.example`), keys, certificates, `credentials.json` and the like. Those two rules, `WorkspaceBoundary`
and `SensitiveFiles`, live in `LouisAgent.Abstractions`, so the packs, the script and dotnet tools among them, and the
API's file and git endpoints keep the same ones. A tool that answers in text asks the boundary's `TryResolve` for the
path or the words that refuse it.

When a tool starts a process, it hands over a list of arguments or environment variables, through the one
`ProcessRunner`. The model's text is never spliced into a command line, so the model can't sneak in a second command.
Stopping a turn stops the script, build or test run it is in, a skill's script too, with the programs that started. A
git command or a package edit finishes, since git killed half way can leave the repository locked. When something may
still be running after a stop, the host's log says so, with the program's name and its process id.
And the web pack's `FetchUrl` refuses private, loopback and cloud-metadata addresses, through `SsrfGuard`, so the agent
can't be talked into reading something inside our own network.

A host that serves the agent over the network fails closed. Without a key it refuses to start, unless
its `Auth` setting is `off` on purpose (`HostAuth`). The API and the MCP server over HTTP both use it.

*Decided in:* FX18, [ADR 0004](../adr/0004-arguments-as-data.md).

### 14. The engine from the inside

The full step by step of a turn is in [How a turn works](../architecture/06-runtime-view.md). Here's what happens
when a host hands the engine a message:

![One turn: the engine runs the tool loop, each model request asked of the budgets and measured, each tool call guarded, and the turn joins the history at the end](diagrams/LouisAgent.Core-diagrams.svg)

And these are the types a host meets on its way in:

![The types a host meets: AgentHost builds the context from a catalogue of identities and packs, an engine per toolset list, and the model from a provider](diagrams/LouisAgent.Core-interface.svg)

There is one way to make an engine. A host, or another agent built on core, calls
`AgentEngine.CreateBuilder(skills, model, options, limits)`, makes one `With…` call for each part that differs from
its default (its toolsets, its usage ledger, its clock, its name and the rest), then `Build()`. The limits are the
host's `EngineLimits`, bound from its settings, and the builder takes them whole: no part makes its own. Each call
writes its part into one record, `AgentEngineParts`, and that record is all the engine's constructor takes beside
the three things every agent needs. The constructor is internal, so a program or a package outside the framework can make an
engine only through the builder, and a new part is a property of that record and one call on the builder.

Inside, the engine builds four parts once, in its constructor, and the constructor only puts them in order. First
it lets the tool search wrap the model, below the replay, so what the provider marks never reaches the history.
Then it sets up its skills, the guards, and the turn's pipeline with the runner that drives it. Last it registers
its tools, and the tool search decides which of them wait to be found. In the picture below, the left side is what
a host asks of the engine, each passed on to the part that does the work. The right side is what it's handed from
outside. A plain line joins two parts where one is built with the other.

![AgentEngine from the inside: what is asked of it on the left, its four parts and which is built with which, and what it is handed on the right](diagrams/LouisAgent.Core-agent-engine.svg)

### 15. A photo or a PDF a tool reads

Some tools need to look at a file the user sent, such as a photo of an account or a PDF, and they do it by asking a
model to read it into a record. For that a tool needs two things that live for different lengths of time: a model,
which lives as long as the host, and the file, which lives as long as one chat. So they reach the tool by two
different roads.

The model comes at start-up. The host wraps the instance's own model, and one for each profile
`Llm:Profiles` lists, into `ToolModels`: `Instance`, and `Named("haiku")` for a profile by its name. Each is
wrapped once, the way the summaries' model is. Its outermost layer, `PrinciplesFirstChatClient`, puts the
principles first on every request, before any system message of the pack's own, whether the pack asks for the answer
whole or streamed, so a model reading a photo or a file a person sent is held to the same principles as the agent.
It is traced, it answers from the eval's recordings when a trial replays, and each request writes one ledger row
whose purpose is `tool`, inside the turn it ran in, so the turn's
cost includes the reading and the ledger still tells it apart from the turn's own requests. A name that isn't a
profile throws at start-up, naming the profiles there are, so a typo never waits for a user's first upload. The
program's catalogue function gets these models and builds each pack with the one it picks, in code. The pack only
ever sees Microsoft's `IChatClient`, so the same tool works outside this framework with any model handed to it
([ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md)).

The file comes during a turn. A host that keeps a chat's files (the API does, in its sessions) sets them for each
turn in `SessionFiles`, a value that follows the turn's async flow, the way `SessionAttachments` holds the text
ones. One pack context serves every chat, so it can't hold one chat's files itself. Instead `context.Files` hands
every tool `TurnSessionFiles`, which looks up whichever chat's turn is running when the tool asks. The tool gives the
file's name and gets back its kind (`FileMediaType`: a JPEG, PNG, GIF or WebP picture, or a PDF) and its bytes. A
host that keeps no files answers with `NoSessionFiles`, which finds none, so nothing changes for it.

A tool may also hand the chat a file to keep, with `TryKeep`, as a server's read tool does with a picture it read
([LouisAgent.Core.Mcp](LouisAgent.Core.Mcp.md#11-what-a-read-gives-back)). A host that keeps no files refuses it
with `FileNotKept.NoFilesHere`. The API's store keeps it under the same checks as an upload, or refuses it as too
large or as the chat's files full, with both numbers.

The conversation's model never sees the bytes. It reads one line naming the file, and passes that name to the tool.

![A pack's tool reads a photo the chat was sent: at start-up the catalogue gets the models and gives the pack one; later the photo is kept as bytes with the session, the agent sees only its name, the tool finds the file and makes one call on its model, and the ledger gets one tool row](diagrams/LouisAgent.Core-a-tool-reads-a-file.svg)

A reading is a one-off request with its own prompt, so the engine treats it as it treats a summary. It goes out with
no prompt-cache marker, since a cache write costs more and is rarely read back. It isn't counted in a
sub-session's prompt budget, which measures the conversation's own prompt as it grows. And the cache-gaps report
leaves it out. An eval's replay finds a reading again by exactly what it asked: the recording's key hashes each
message's whole contents, the file's bytes among them, and the request's options, the record's schema among them,
so the same file answers from the recording and a file one byte different is a miss, never a paid call.

*Decided in:* F171.1, [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md),
[ADR 0005](../adr/0005-guard-the-context.md), [ADR 0007](../adr/0007-measure-every-request.md).

### 16. Finding a tool when it's needed

A coding chat with every toolset has close to a hundred tools, and sending all of them on every request costs tokens
and makes the right one harder for the model to pick. So on a provider that can load a tool on demand, a chat sends
its few everyday tools as usual and keeps the rest out of the model's sight until it asks for them. Every tool is
still sent with every request, so the chat's tool list never changes (FX4). Only how each one is marked does.

Which tools stay in sight is the toolsets' own say. Each toolset's built-in skill names its most-used tools in its
header, under `metadata.loaded`, and `ToolsetDefinition.Loaded` reads them back. The engine's own tools (`FindTool`,
`GetToday`, `ReadSkill` and the skill tools) always stay. Once an engine's tools are registered, `ToolDeferral`
decides the rest. Everything else waits, but only when the provider can search and `Agent:ToolSearch` says so: `on`
always, `off` never, and `auto`, the default, only past ten tools that could wait. So a small chat, like the guide's,
whose toolsets keep nearly all their tools loaded, sends what it always did.

When search is on, the engine adds `FindTool`. It scores the tools the running chat sends by the words of what the
model wants done: first by how many of the words a tool has, then by where, a word in its name counting more than one
in its description or its parameters. It names the best five, and none at all when no word fits, rather than the
closest poor match. Its answer is a record of names and nothing else, so it reads the same on every provider and
plays back the same on a replay.

How the waiting tools are marked, and how a found name becomes a loaded tool, is the provider's business, through
`ILlmProvider.CreateToolSearch` (ADR 0003). The default, `NoToolSearch`, can't search, so on OpenAI and Ollama every
tool goes to the model as before. The engine wraps its client in the provider's strategy below the replay, so the
chat's history and its recordings hold only the engine's own shapes. Claude's strategy is in
[LouisAgent.Core.Anthropic](LouisAgent.Core.Anthropic.md#6-finding-a-tool-on-demand).

*Decided in:* F97.3, [ADR 0003](../adr/0003-provider-strategies.md), [ADR 0008](../adr/0008-history-is-append-only.md).

### 17. A busy moment, and an account at its limit

A model provider is sometimes too busy to answer, and sometimes the account behind it has run out. The two need
opposite handling: a busy moment passes, so asking again after a short wait usually works; an account limit doesn't,
so asking again only wastes time and hides what is wrong.

What a failure means is the provider's to say, through `ILlmProvider.CreateFailures`. Its `IModelFailures` names each
failure `Transient`, `AccountLimit` or `Other`, and for an account limit keeps the provider's reason and, when it says,
when access comes back. The default, `NoModelFailures`, calls everything "other", so a provider that says nothing
behaves exactly as before.

Every model the factory makes is wrapped in `RetryingChatClient`. When a request fails in a way the provider calls
transient, and nothing has been said yet, it waits (half a second, doubling, at most eight) and asks again, up to
the profile's `MaxRetries` more times, two by default, logging each try. Once any content has gone out it never asks again, so
an answer is never said twice. A stream's opening carries no content, so updates without any are held back until the
first one with content: a stream that opens and then fails still counts as "before any words", and a retry never shows
the opening twice. A stop before any words still hands the held opening on: it may say how long the prompt was, which
the ledger's line then keeps. An account limit is never asked again: it becomes an `AccountLimitException`, the
provider's own failure kept inside it, so every caller can tell it from any other. The API streams it as
`account_limit_error`, and an eval run stops on it.

*Decided in:* F8, [ADR 0003](../adr/0003-provider-strategies.md).

### 18. A host names its parts with one builder

A program says what its host is made of in one call on .NET's own host builder, the same for a console host and a
web host: `builder.AddLouisAgent(agent => agent.Anthropic().Web().Telemetry().AddCatalog(catalog))`. The lambda runs
on a `LouisAgentBuilder`, a recipe that is gone once the host is built. Each part comes from its own project as an
extension method, since core can't name them: `Anthropic()`, `Ollama()` and `OpenAi()` name a model provider, `Web()`
the web access, `Telemetry()` the tracer, and the ACP server's `RiderTools()` Rider's tools. A part of the host has a
bare name, and what goes into the catalogue takes `Add`, and a rule test holds every method and extension on the
builder to that.

The builder carries the host's own services as `Services`, the way ASP.NET's authentication builder carries its own,
so a library's part registers what it needs there as the lambda names it. `Console()` registers its lifetime that
way, and a web library's part does the same, so core owns the container and the host's lifecycle and never learns
which libraries exist.

The catalogue comes from one source: `AddCatalog(…)` hands over a whole one built elsewhere, or `AddPack` and
`AddIdentity` build one part by part, and a builder given both stops at start-up. A pack is added by its instance or
by its type, and an agent only ever asks by type. `AddPack<T>()` has no `new()` constraint: a type resolves to the
instance the host added, else to its constructor that takes only settings, else to its parameterless one, else
start-up stops with the pack's name and how to add it. A pack's settings are an options type that says its own section
of the host's configuration through `IPackOptions<TSelf>` (in `LouisAgent.Abstractions`), such as `Packs:Docs`. The
type names itself, `DocsOptions : IPackOptions<DocsOptions>`, and the interface's constraint asks for a class with a
public parameterless constructor, so a type the builder can't bind doesn't compile; one that names another type stops
start-up with `SettingsNameAnotherType`, naming it and the rule. The builder binds each one from its section, checks the data annotations' ranges on it with `Validator.TryValidateObject`, so a
value out of range stops the program at `AddLouisAgent` naming its key, and keeps it on the host's services, so it is
bound once. `AddLouisAgent` hands the builder `builder.Configuration` for this, and a pack reads the configuration as
it stands when `AddLouisAgent` runs: a source added after that call is not seen. The same type asked for twice
is one pack, two instances of one type stop the host, and two types that claim one name are the catalogue's own
refusal. Identities follow the same rules, kept in one place by `CatalogEntries<T>`, and each refusal is a
`BuilderErrorMessage`.

`AddLouisAgent` first loads the `.env` files and reloads the host's configuration in place, so a pack the program
builds in the lambda with its settings reads them, and the configuration's providers keep their order. Then it runs
the lambda, builds the catalogue at once, so a broken one stops the program before anything runs, and registers it and
the `HostServices` as singletons. The `AgentHostContext` is a singleton built with `AgentHost.Build` the first time
something asks for it, which is what lets the MCP server's tool host ask only for the catalogue and the services.

Last, it owns the host's logging. .NET's console logger writes to stdout, the ACP and MCP servers' protocol, so
`AddLouisAgent` removes every provider added before it and puts core's own in their place, which writes to stderr. A
provider a program adds after the call stays, so that is where a program adds its own.

What of that log a person sees on the console is `Agent:ConsoleLog`. `all`, the default, shows every line. `warnings`
shows only warnings and errors, for a program whose screen is a chat: a start can log nearly twenty ordinary lines
above it, and each tool call logs two more. There is no third choice, so no setting can hide a warning or an error, and the words
of a tool list nobody approved are warnings, so they stay with the hash to copy. It is a level for the console alone.
The run's log file and a collector get every line whichever is set. `AddLouisAgent` reads it before the lambda runs, so
it holds for what is logged while the host is composed and started, and `AgentHost.Build` sets it again from the bound
settings. A word it doesn't know shows every line until the settings are checked, and then the start stops and names
the key.

A console host owns the host it was given. `RunCliAsync` and `RunAcpAsync` run through `AgentHostRun.RunAgentAsync`,
which starts the host, runs the chat or the protocol on its context, then stops the host and disposes it, even when
the run fails, so a hosted service a part registers gets its start and its stop. When the host is asked to stop, the
run is handed a cancelled token first: the chat stops before its next prompt and cancels a reply in progress, a
single prompt ends said as stopped rather than as a failure, and the ACP server stops waiting for stdin, whose read
no token can end, waits for the requests it started, and answers a prompt it was in the middle of with a cancelled
reply, written on a short token of its own so Rider is told. The host waits for the run to finish, and only then
stops and is disposed. A run that can't be interrupted, as the CLI's console read can't, gets
`AgentHostRun.ShutdownGrace`, five seconds, and is then left behind, said in the log, while the process goes on to
end. If it fails later, the log says that too.

A console host names `agent.Console()`, which gives it a lifetime of its own: Ctrl+C stays the chat's, and the host
stops gracefully on SIGTERM, and on Windows on SIGQUIT, which is Ctrl+Break there. On Unix SIGQUIT keeps its own
default, to end with a core dump where the system's core limit allows one, which departs from .NET's own lifetime,
since that one takes SIGQUIT on every platform but WASI. A web host never names `agent.Console()`, so it keeps
.NET's lifetime, which Docker's graceful stop relies on.

The MCP server runs on the program's one host too. Its program asks `McpHost.CreateBuilder` for the builder its
transport needs, .NET's console host for stdio or a web host for HTTP, and `Mcp()` registers the MCP SDK's server, the
tool host and the catalogue's tools and feeds on that builder's services, so nothing builds a second host and its
lines go through core's logger like every host's. `AgentHost.Build`, `AgentCatalog` and `HostServices` stay public
for a host that wants its parts by hand.

*Decided in:* F140.1, [ADR 0137](../adr/0137-a-host-composes-through-one-builder.md),
[ADR 0120](../adr/0120-nothing-is-hand-wired-from-the-framework.md),
[ADR 0009](../adr/0009-message-text-as-enum-templates.md).

### 19. A call that waits for a person

Some calls a person should agree to first. A push sends the agent's commits to another machine, and a shell command
can delete files. So before each turn the engine asks the host's policy about every tool, and the policy answers run,
ask, ask every time or refuse. Everything after that answer is the engine's, the same whichever host the person uses.

The policy is the host's, one small class behind `IApprovalPolicy`, named on the builder with `Approvals(…)`. It is
asked with the tool's declared effect, its name, and the turn's identity. A host that names none gets
`AskBeforeDestructive`, which runs anything that only reads or changes without destroying, and asks about anything
destructive, a function that carries no effect among them. The coding demo names its own, which asks only before a push,
since asking before every file the coding agent writes would stop it at every step.

`ToolGate` puts the answer on the turn's tools. A tool to run is left as it is. A tool to ask about is wrapped in
Microsoft.Extensions.AI's `ApprovalRequiredAIFunction`, so the tool loop stops before it and the turn ends with a
`ToolApprovalRequestContent` for the call, and the call unrun. A refused tool stays in the chat's list, and answers
every call with a refusal the model reads, `RefusedTool`, so the model learns it may not use it here rather than
finding it gone. A decision the gate doesn't know, such as a number a host's own policy cast by mistake, is refused
too: authorization fails closed, never into a run.

For some calls one yes shouldn't stand for the next one. A policy says so with `ToolApproval.AskEachTime`. The gate
then puts a second wrapper, `EachTimeTool`, around the one that makes the tool wait, so the tool loop stops as it does
for any ask. When the question comes, `TurnRunner` looks up the question's own tool among the tools the gate gave the
turn, and marks the question if the tool has that wrapper. It does so before the question goes on the audit record and
before anyone sees it, in a reply that streams and in one read whole. When the model makes several calls at once and one
of them waits, Microsoft's loop turns all of them into questions, and each is marked by its own tool, so a neighbour the
policy only asks about gets no mark.

When in doubt, a yes counts once. A question goes without the mark only when its tool is on the list the turn opened
with and isn't asked about every time. Any other question gets it, such as one for a name the model made up. A tool that
`FindTool` finds was on that list all along, so its questions follow the policy as any other tool's do.

A screen reads the mark with `AskedEachTime.On(request)`, and no public method puts it. It is plain data on the
question, though, in its public `AdditionalProperties`, so it is as safe as the chat's history: whoever can change that
can change the mark. It sits there with the question, so a chat that is saved and brought back still has it. The model
never gets it, since the tool loop's own copy of a question holds only its id and its call.

One rule sits above every policy: a visitor may approve nothing. The host marks a visitor's turn on its
`TurnIdentity`, with `IsVisitor`, once, from how the session was opened. In such a turn the gate turns any ask, every
time or not, into a refusal, whatever the policy said, so no question is ever put to someone who may not answer it.

The answer comes in two operations, never one. `AgentEngine.AnswerApproval` keeps the person's answer to one request,
by its id, and runs nothing. The answers wait on the chat, in `ApprovalAnswers`, apart from its history, until every
request the turn ended with has one. Only then does `StreamAnswersAsync` go on: it sends the answers as one message,
the tool loop runs each approved call once with its own arguments, tells the model which were rejected, and the turn
carries on as any turn does. An answer to a request the chat never made, or one already answered, is refused. So is
"yes for this chat" on a marked question, from any host: the receipt says `NotOffered`, nothing runs, that question
still waits, the other answers of its set stay as they were, and one warning in the log names the request. And a
set is settled whole: a new message while a request still waits rejects every request of the set, the answers already
kept among them, and the model reads that none was answered before the person's new words. The rejections go into
the chat's history first, and only then does the turn's first update, an `ApprovalsWrittenOverContent`, name the
requests written over. So the update tells of what has already happened: a host that streams it and loses its client
at once still holds the set as written over, and keeps it with the turn.

A host that keeps its chats keeps the answers before any call they approve runs. `StreamAnswersAsync` takes a
`keepFirst` step: the engine takes the answers, hands them to the host to keep, and only then adds them to the chat
and starts the tool loop. `StreamPromptAsync` takes the same step, since a person can answer every request and then
write instead of going on: the whole set goes on first, kept first, and then their words. When the host can't keep
them, nothing runs, nothing is remembered, and the set waits to be answered again.

A streamed turn that a cancel or a failure cuts off after an approved call ran keeps that call and its result, as
any turn cut off does. A host whose process stopped had no chance to, and neither does a reply read whole. Either can
leave a chat whose history holds the call's approval but not its result, and the tool loop would run such a call
again. So every turn, as it opens (`Conversation.OpenTurn`), first closes each such call, with a result that tells the
model it may or may not have run (`ApprovalAnswers.CloseInterrupted`), and no approved call ever runs twice, in a live
chat or in one brought back after a restart.

The library marks a request in the history it reads, so the engine never hands the tool loop its own messages.
`ToolLoopHistory` gives it a copy of each message that holds a request or an answer, made with `FunctionCallCopy`, and
the chat's history stays as it was sent, which keeps it append-only. `PendingApprovals` reads that history to say
which requests were asked, which have their answers, and which still wait, and refuses a history that can't say which
call a request is for.

A person can also approve a call for the rest of the chat. Then the same tool with exactly the same arguments,
compared by `CallKey` with every object's keys in order, isn't asked about again: `RememberedCalls`, a decorator on
the turn's stream, holds such a request back, answers it as approved, and goes on in the same stream. Those turns
count against the message's tool-round limit, in rounds, so a model that repeats the call can't run on alone; once
the limit is spent, the next one is asked like any other. A marked question is never answered this way, also when the
same call was approved for the chat earlier, while the policy only asked: `ApprovedForThisChat` looks at the mark first.

That decision lives in the chat's history, not beside it. An answer for this chat counts only once its set goes on:
then it is marked so on the answer the history keeps, under `ApprovalAnswers.ForThisChatMark`, and the call is
remembered from then on. A set the person's new words cancel leaves nothing standing. And a chat brought back from its
saved history, after a restart, remembers the calls its finished answers marked, through `ResumeConversation`, for
the same tool with exactly the same arguments. Answers kept before their set went on aren't in the history yet, so a
chat brought back asks that set again.

A skill the agent makes waits for a decision too. `SkillDecisions` takes it, approved for every chat, kept for this
chat only, or rejected, and both the chat's buttons, through `AgentEngine.DecideSkill`, and the typed `/approve` and
`/reject` reach the same decision. An approval or a keep carries the hash of the version the person was shown, and
the library checks it against the draft on disk as it acts, so a draft changed meanwhile is answered `Changed` and
waits for a new decision; a chat keeps that hash for a draft it kept, and stops finding the draft once it changes. A
rejection needs no hash, since dropping a draft keeps nothing unread. Every engine of a host shares the one library of
its skills folder, which the factory makes once and hands to each engine it builds, so one lock guards the check and
the act, and an approval through one engine is listed by every other at once. Every host answers through these same
operations: the API's routes and the web chat's buttons, the CLI's question in the console, and Rider's permission
request.

The same lock is taken to read the folder, a draft's hash, the drafts waiting and the approved skills, so a reader
never meets a folder half moved, and a move never meets a file a reader holds open.

That lock lives in one process, so one process owns the skills: the API. Every engine reaches the skills through one
seam, `ISkillLibrary`, whose every call that reads or changes a version is awaited. In the API it is the owner,
`SkillLibrary`, on the skills folder. In every other host, one that names the owner in `Agent:SkillAuthority`, it is
`RemoteSkillLibrary`, a stand-in that asks the owner over its `/v1/skills` routes with the key in
`Agent:SkillAuthorityApiKey`, and opens no skills folder at all. The stand-in drafts, decides and reads through the
owner, so every hash is the owner's. To run a skill it asks the owner for a snapshot of the version its chat kept, or
of the approved one, copies it into a folder of its own and runs that copy, deleted after. It keeps the approved
list the model is shown, and asks every 30 seconds whether that list changed, sending the tag of the one it has so an
unchanged list costs no body. When the owner can't be reached, nothing is guessed: a use, a decision or a read
throws `SkillRefusedException` with `SkillsUnreachable`'s words and the reason, which the door hands the model and
the typed commands hand the person, and a draft comes back refused in the same words.

The owner runs a skill from a snapshot too, an approved one as well as a kept draft: `SkillSnapshot` copies the
version's files under the lock into a folder of their own under `drafts/.staging/`, and the run uses that copy, so a
draft published or approved mid-run never changes what runs. The skills folder starts from a seed. `SkillSeed`, on
`Agent:SkillsSeedDirectory`, copies the seed into a folder whose `.seed` holds no whole number yet when the library
is first read. It copies only what the folder lacks, never over a skill already there, clears any skill a cut-off
planting left half copied, and writes the seed's version, the number in its own `.seed`, last. The version is
copied aside and then moved over the old file, so a copy cut off never leaves a `.seed` half written, and one that
holds no whole number counts as no version at all. So a first start cut off part way is finished by the next one,
and a folder with its version is never planted again. One state it can't tell apart: a folder an older
`PlantIfEmpty` cut off after it had copied `.seed` but before all the skills, which looks the same as a folder whose
person removed some skills on purpose. Nothing restores skills on its own after seeding, so such a folder gets what it
lacks only through an upgrade that names the seed's version, or by starting from an empty folder. A seed folder whose own `.seed` holds no whole number stops
the host at start, naming the setting. After that the seed goes in only through `SkillLibrary.Upgrade`, under the
lock, naming the seed's version: it adds each skill the folder lacks, keeps every one it has, writes the new version
and reads the folder again. Whatever a seeding copies in part way starts with `.seeding-`, which no skill's name
can, so it is never read as a skill, and a leftover untouched for an hour is cleared when a library next opens the
folder, with the proving folders a crash left.

Every process a tool or a skill starts runs as the user `Agent:Scripts:RunAs` names, through `ChildAccount`, which
every process start takes, never by default. A `RunAs` that names no user on the machine stops the start, naming
the key, and an empty one runs the child as the host's own user, which is all Windows allows. A child that runs as
another user gets that user's home as its `HOME`, the one the machine's `/etc/passwd` names, as `su -` would give
it, so git, dotnet and Python keep their files where that user may write, never in the host's home. And `ChildEnvironment`
takes every variable a child must not see out of its environment before it starts: every host setting (a name with
`__` or a colon, the two ways .NET reads a setting's name from a variable), the cloud's own secrets, and any name with
a part that says it holds a key, a secret or a token.

*Decided in:* F41.2, FX329, [ADR 0138](../adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md),
[ADR 0141](../adr/0141-one-process-owns-the-skills.md), [ADR 0008](../adr/0008-history-is-append-only.md).

### 20. The record of every call

An agent that changes things needs a record of what it did, one that says plainly when a change may or may not have
happened. The audit record is that, kept apart from the usage ledger and the logs. The ledger says what a request
cost and the logs what a process was doing; the audit says which tool ran and what became of it.

Every tool reaches the record the same way. When the registry adds a tool, it wraps it in the replay recorder, if
the engine keeps recordings, and then in `AuditedTool`, once, so whatever calls the engine's tools, the model's tool
loop or the MCP server, goes through the audit. A call is one of two kinds, by the effect its tool declares. A read
gets one record when it ends. Each record carries the effect with where it came from: `declared` when the tool's
method said it, and `assumed` for a function that carried none, whose worst case was taken instead.
An effect, any call that isn't read-only, gets a *started* record written and flushed to the disk before the tool
runs, and its *ended* record after. Before either, the wrapper asks the sink whether it can take a record at all, so a
sink that can't write stops a read before it runs as surely as an effect.

![The audit record, one call that changes something: the sink is asked first, the start is on the disk before the tool runs, and the end follows; an end that can't be written, or an exception after the tool began, is unknown](diagrams/LouisAgent.Core-audit-an-effect.svg)

What became of a call follows one rule, `CallOutcome`. A read that returns ran, one that throws failed, one that is
cancelled was cancelled. An effect that returns ran, unless the code that cut it off reported its outcome unknown. A
script killed at its time limit still answers, so the model can read what it printed, and nobody knows how far it got.
So the process runner calls `EffectOutcome.ReportUnknown()`, as an ask of another agent does at its own limit, and the
audit's wrapper, which listens around each call, records unknown while the model reads the same text. Finding out which
Python or PowerShell is there comes before the work and changes nothing, so a slow look-up doesn't count. An effect that
throws, times out or is cancelled is *unknown*, since it may have acted before it stopped, unless the tool threw
`EffectNotAppliedException`, which a tool throws only before it has done anything, and then it failed. When an effect's end can't be written, the model reads that the
outcome is unknown and that the call must not be repeated before its state is checked; when a read's end can't be
written, its result is withheld from the model, since the record doesn't hold it. A record keeps the tool's name, its
effect, the model's call id, the session, turn and host, the stage and the outcome, and never a result.

What a call was given is kept without copying what is private. Each argument the tool declares becomes a typed
entry on the line, its keyed hash and its length in bytes, read exactly as the binder reads it, so a key sent twice
or in other capitals can't show a decoy. A tool may mark a parameter, or a field of a draft record, with
`[ReadableInAudit]` when it names the operation's target in the agent's own world, a workspace-relative path or a
branch, and then its value is kept too: a flag as `true` or `false`, text up to `Limits:Host:AuditReadableCharacters`
characters, 256 at most and cut on a whole character, unless the text holds `://`, since a URL may carry
credentials. The engine checks that cap itself when it is built, so limits a program makes in code, which never pass
the settings' check, are held to the same 1 to 256. The marks are read once, when the tool's function is made, through the serializer options the binder
uses, so a draft's field is named as the model sends it, `draft.title`. A mark holds only on a string, a flag or an
enum, whose name is kept as text; one on a number, a date or anything else stops the host, since its value would only
ever be hashed and the mark would do nothing. A value .NET can't read is hashed from its
raw bytes as `unreadable`. Keys the tool doesn't declare are counted and hashed, never named. A readable value is
what the model sent, captured before the tool checked it, so it may be refused, it may hold a person's details, and
it proves neither that the tool accepted it nor that anything ran.

A call's line also says who acted, for whom, under what, and why. When a turn starts, the engine opens a
`TurnAuthority` for it: the agent whose turn it is, and the host's approval policy by its class name, or none. The
call's `attribution` then holds four things. The agent. The principal, whom the call was for, read from
`TurnPrincipal`, which the host sets around a turn as it sets the visitor mark: a visitor, a shared key, an account,
or the person at this machine, and *unattributed* when the host named no one, since the engine never guesses; a
visitor's turn always records a visitor. The authority, what let the call run: the policy, no policy, a person's
answer with its request's id, an approval remembered for the chat with the id of the first request it stands on, or
*ungated* when no tool loop stood in front of the call, as when the MCP server calls a tool. A rule's yes is never
written as a person's, and an approval names only the first call it lets run in its turn, so a model that repeats the
same call later in that turn runs under the policy. And the cause, why the turn ran, from `UsageTags.Cause`, which the
host sets on the turn's scope; the same tag goes on the turn's ledger rows, every message the engine sends another
agent carries it on, and it is never the session's id.

Decisions about a call are lines of their own, `decision`, each written where it happens and before anything it
allows. A call the policy refuses is a `refused` line, or `refusedToVisitor` for an ask in a visitor's turn, written
by `RefusedTool` through the audit inside the tool before the model hears the refusal; a refusal the record can't take
tells the model the audit is unavailable. Once one call of a round needs a person, Microsoft's tool loop turns every
call of that round into a request for approval, and `TurnDecisions` writes an `asked` line for each before a host is
shown it or the chat keeps it, a request the record can't take stopping the turn. A request can name a tool the turn
doesn't have, when the model misspells one; its line comes from the registry's own sink, its arguments all counted and
hashed, and the made-up name kept in `tool` only when it has a tool name's shape, otherwise only its hash, in
`toolHash`. A request whose call isn't a function call has no line the record can write, so it stops the turn. When a
person's answers take effect, `GivenAnswers` holds each with whom the host named and when, by the audit's clock, and
the next turn writes an `approved`, `approvedForThisChat`, `rejected` or `writtenOver` line for each, with
`answeredAt`, before the model is asked or any approved call runs. An answer whose line can't be written stops its
own turn, and its call never runs; a later turn writes it after closing that call, and while it still can't, logs a
warning and goes on, since the answer can allow nothing more. Such a late line carries the session, turn and cause of
the turn that wrote it, as every line does, and the cause of the turn that asked stays on the `asked` line with the
same `request` id. A call let through by an approval for the chat, which
`ApprovedForThisChat` keeps by tool and arguments with the first request that approved it, is a `remembered` line
naming that `firstRequest`, and its call's line names the same. A decision line keeps a refusal's or an ask's
arguments the way a call's line does, and the strict reader refuses one whose `answeredAt`, `firstRequest`, `tool` or
`toolHash` is out of place.

The hashes are HMAC-SHA-256 under one key, `AuditHashKey`. An operator's turn hashes under `Agent:AuditHashKey`, 32 to
64 random bytes in base64, when the host sets it, and under a key made for the process otherwise. A visitor's turn,
which the API marks before the engine runs, hashes every value, marked or not, and always under the process's key,
so no lasting key ever reaches a stranger's values. That makes the record pseudonymous, not anonymous: equal values
under one key hash alike, so two visitors' equal values can be linked while the process runs, and so can a visitor's
and an operator's when no key is set. The key is split into two with HKDF, one for values and one for the line's
`hashKeyId`, so the id is never the hash of a value, and the key is never written or logged.

A free replay answers a call from its recording, and the tool never runs. The recorder says so before the call,
through `RecordedTool.PlayingBack()`, and the recorder's own call asks the same member, so the two can't disagree.
Such a call writes no start, and its one record is its end, *played back*, naming the recording's trial. A call the
recording never saw had nothing played back and didn't run either, so its one end says failed. The audit is timed by
the system's clock, never the engine's own, since a replay's clock is the recording's.

An engine with no sink runs no tool. `NoAuditSink`, the engine's default, is never ready, so every call is refused
and the model reads that the audit is unavailable, never that the tool failed. A host built through `AgentHost` gets
its sink from `AuditRecord.Open`: the program's own, named on the builder with `Audit(…)` or in `HostServices`, or
else the default file, in the folder `Agent:AuditDirectory` names or, when that is blank, in the `audit/` folder of
`Agent:LogDirectory`. With no folder and no sink, the host doesn't start, and its message names both settings. In a
container the folder named is a volume mounted on its own, so the agent's tools can't reach it through any folder
they write. The host opens the record before the first call, which states its writer's claim and ends a gone
writer's starts, and logs what the disk guarantees, fact by fact.

Which store keeps the record is the setting `Agent:AuditStore`: `file`, the default, or `mongo`. Core names no
database, so a store other than the file is opened by an `AuditStoreOpener`, a Strategy kept by the kind it answers
to, which a library composes on the builder: `.MongoAudit()`, from
[LouisAgent.Core.Audit.Mongo](LouisAgent.Core.Audit.Mongo.md), adds the one for `mongo`. A host whose setting names
a store nothing composed doesn't start, naming the setting and the part to add, and neither does one that names a
store beside a program's own sink, which would leave that store unused. A store opened this way is said in the start
log in its own words, `Audit record: {where}; the database acknowledged each write`, with no file system facts.

The sink, `ChainedAuditSink`, keeps the chain and the rule that a failed write breaks it, over a store. Each line is
an envelope, `{"v":1,"seq":n,"prev":"…","record":{…},"hash":"…"}`. Its hash is SHA-256 over a fixed label and the
line's own bytes from its first brace to the end of the record, so the sequence, the previous hash and the record
are all covered, and nothing is ever serialised again to check it. One strict reader reads a line back, in its fixed
order, refusing a duplicate key or anything after it. Inside the envelope each record names its `kind` and its kind's
`schema` first: `call` for a tool call's start or end at schema 2, `decision` for a decision about a call and
`writer` for a writer's claim, both at schema 1. `AuditEventReader`
is the one way a record is read back, and it refuses a kind, a schema, a field or a missing field it doesn't know,
saying why. A record is turned into bytes before the store's turn, so one that can't be written refuses its one call
and the sink goes on. A write that fails marks the sink broken, and every tool of the process is refused until it
starts again, so nothing is ever written past a line the disk may not hold. The format's contract,
`format-4.contract.json` beside core's tests, pins every kind's shape, and no update switch rewrites it: a change to
what a line may hold raises `AuditFormat` in the same commit. Formats 2's and 3's contracts and fixtures stay beside
it, frozen.

The sink also remembers the last line its process wrote, counted once the store has taken it. If the store's end is
ever below that line, the record went back under the process, as it does when its folder is moved aside and a fresh
one laid in its place, so the sink breaks the same way, naming the line it had reached and where the end is now. An
exact copy laid back, or a cut made while no process runs, isn't caught.

The default store, `AuditFileStore`, is given an audit folder and keeps its files in the folder of its format inside
it, `format-4/`, named by `AuditFormat`. Lines of another shape get a folder of their own, so two shapes never share
one chain, and lines of an earlier format, at the audit folder's top, in `format-2/` or in `format-3/`, are left as
they are and never read. In `format-4/` the store writes monthly files, `audit-YYYY-MM.jsonl`, and the chain runs on across months. Before it
makes or opens anything, it walks the format's folder and each folder above it, and refuses one that is a link or a
reparse point, naming it, since the record would be written wherever the link leads. A segment that is a file link,
one leading nowhere among them, is refused the same way whenever the segments are read, at opening, before every
write and by the verifier, since a file stream follows a link. Two writers never take the same next line. Inside one process every
sink on a folder shares one gate, and between processes the gate's holder takes `append.lock`, an OS lock behind
`IFileLock`, then reads the file's last line again if it grew. How long a writer waits for that lock is
`Limits:Host:AuditLockTimeout`, 30 seconds by default. A new folder or file isn't trusted until its name is durable:
on Linux the folder that holds it is synced, and until then the sink isn't ready.

A crash can leave two things behind, and the next start deals with both. An effect's start with no end is ended as
unknown, but only if its writer is gone. The writer is the process: every sink of a process on one folder shares one
`WriterLock`, `writer-{id}.lock`, held until the process ends, and every record names it. Recovery leaves its own
writer's starts alone and asks another writer's lock: one it can take belongs to a dead process, one held belongs to
a live one, and one it can't inspect, or a lock file a record names that isn't there, as in a folder copied or edited
by hand, makes recovery fail rather than guess. A recovery that fails stops the host at start, naming the file, and
writes nothing, so the unknown effect stays before a person. A whole line whose record this build can't read, an
unknown kind or schema among them, stops recovery the same way, naming the file, the line and why, since the call it
hides could still be running, and the folder is left byte for byte as it was. Which starts are still open is
`OpenCalls`, in `Audit/Recovery/`: it reads records in their order, opens a call at its start and closes it at any
end of the same operation, whichever writer wrote the end, so the database store pairs them the same way.

Once the gone writers' starts are ended, the same turn clears away their lock files, so the folder doesn't fill with
one for every process that ever ran. A lock file goes only when three things hold: a line names its writer, none of
that writer's starts is still open, and its lock is taken now and held while the file is deleted. A lock file no line
names is left alone, because a process that is starting makes its file before it locks it, so for a moment it looks
free. A writer still alive keeps its file, and a later start that finds it gone ends its starts and then removes it.
A lock file that can't be taken or deleted is simply left for the next start; the cleanup never stops a host.

Recovery writes `recovery-checkpoint.json` in the append lock. A restart checks the saved line's sequence and hash
before reading from the oldest unresolved start, or from just after the last settled line. A missing or incompatible
checkpoint scans the retained record. The writer ids whose lock files remain travel with the checkpoint, so a dead
writer can still be cleaned up when its last record predates the cursor.

`Limits:Host:AuditRetentionMonths` counts UTC months including the current one. Zero, the default, keeps every
month. Deletion runs only on filesystems where the store establishes durable data and directory entries. On opening
the record, retention keeps the newest month and every month the recovery cursor still needs.
It flushes and syncs a versioned `retention-anchor.json` before removing older months. Restart can finish a partially
deleted prefix. Keep the anchor with backups of the retained files. The verifier reports their first retained sequence,
and a writer whose original claim was retired appears without that claim. The anchor records the preceding hash and
sequence, and the folder's durability guarantees apply to the anchor too.
Retention checks the chain at the cutoff and defers deletion when it cannot establish that boundary. It does not
verify every record in the old prefix. Corruption elsewhere in that prefix may be retired along with it. Run the
full verifier and keep any needed export before enabling retention.

Opening the record is where a writer says who it is. `OpenAsync`, in the store's one locked turn, reads the folder
strictly first, then, once per folder in its process, writes this writer's claim: when it opened, its OS family
(`linux`, `windows`, `mac` or `other`), its store, `file` here and `mongo` for a database, the file system it read the folder as, or none, and the three guarantee facts,
with no path, host or user name. Then it ends the gone writers' starts. A claim is what the writer asserted at open,
never proof that it held an exclusive or valid lock. A read whose process died before its one record was
written leaves no trace. And a write cut off part way may leave a torn last line. That line is never appended to,
rewritten or cut. The next start opens the month's next segment, `audit-YYYY-MM.2.jsonl`, and its first record's
envelope carries a `torn` field, covered by the hash, naming every tear since the last whole line: its file, offset,
length and hash. The chain carries on from the last whole line.

Waiting is bounded, the work is not. A writer that can't get `append.lock` within `AuditLockTimeout`, because another
process holds it and is paused, refuses: at start the host doesn't start, and during a call the model reads that the
audit is unavailable. That refusal never marks the sink broken, since nothing was written.

`AuditVerifier.Verify` is given an audit folder, reads its `format-4/` back and names the first place its chain
breaks: an edited line, a removed one, a reordering, or torn bytes no later segment names. A copy of the audit folder
verifies as the original does. An audit folder with no `format-4/`, or one whose `format-4/` holds no segment, is
refused, naming it, rather than called intact, and so is a `format-4/` that is a link. Each record of the chain is
read through `AuditEventReader`, so a whole, chained line whose record doesn't read breaks the chain there, as
`RecordUnreadable`, with the reader's reason. A verdict lists each writer's lines under the claim it had stated by
then; its lines before the claim, and a sink's never opened, have none. A copied folder still names the file system
its writer read it as. Every verdict also says what it can't prove. A chain finds an edit, but not a cut end or a
whole file written again, which needs a checkpoint outside the writer. A line's durability is only what its writer
asserted at open. And lines of an earlier format, at the audit folder's top, in `format-2/` or in `format-3/`,
aren't examined, even when every `format-4` line verifies. The verifier reads a folder only, so a record a database
store keeps has none a person runs.

What the disk guarantees differs by where the audit folder is, and the sink says which, as three facts. On Linux, on
a supported file system (ext2, ext3, ext4, xfs or btrfs), all three hold: the data was acknowledged, it reached
persistent media, and a new file's name is durable. The store reads its folder's file system when it is made, with
.NET's `DriveInfo`, which under Linux names the mount the folder is on. It reads the file system's type, never the
device beneath it, so the full guarantee holds only as far as the whole storage stack under the file system, a
network block device, a virtual disk, a controller or the physical disk, honours the flushes the kernel sends. It
is conditional on that stack, never proof that the data reached non-volatile media, and a deployment that can't
trust its stack doesn't rely on it. Docker Desktop's named volumes, for one, are ext4 inside its virtual machine's
disk, so they count as full while resting on the Windows machine's own disk. Anywhere else only the first fact is
established. On Windows that's because Windows documents no sync of a folder, so a new file's first seconds there
aren't proved to survive a power cut. On Linux it's a network share, such as the sites' Azure Files over SMB, whose
client answers a folder's sync without doing it, or Docker Desktop's bind mount of a Windows folder (`9p`), an
overlay or memory; a file system that can't be read counts the same. The host logs the facts at start. Such a host
is never reported as giving the full guarantee. On macOS the default file store doesn't open at all, since .NET
gives no OS file lock there, so a host on macOS names a sink of its own.

Where the folder is decides who can change the record, too. In the containers it is a root-owned volume the agent
can't reach. A host run on Windows for development writes it under a logs folder inside the repository, which an agent
with write access to the workspace can change, so it is not tamper-resistant, and its records must not be presented
as independently trustworthy evidence. The chain finds an edited line, but not one written again with every line
after it.

A record of a call is not an approval of it. The MCP server publishes the registry's tools without the tool loop's
guards or the approval gate of part 19, so its calls are recorded, not approved. One tool the MCP server adds itself,
its skill documentation, is outside the registry and not recorded.

*Decided in:* F42.3.1, [ADR 0144](../adr/0144-auditable-tool-execution.md).

## Structure

This part is for looking things up: every folder and file of core, and what's in it.

| Path | What's in it |
|---|---|
| `Agent/AgentEngine.cs` | The engine as a facade: its internal constructor puts in order the tool search, the skills, the guards, the turn and the tools' registration; a turn, a command and the self-extension tools go to the classes below |
| `Agent/AgentEngineBuilder.cs` | The one way to make an engine (the Gang of Four's Builder): `AgentEngine.CreateBuilder(skills, model, options, limits)`, then a `WithX` call for each part that differs from its default, then `Build()`; the host's `AgentEngineFactory` builds every engine this way |
| `Agent/AgentEngineParts.cs` | Everything an engine is made of besides its skills, its model and its settings, one record that takes the engine's limits and holds each other part's default (Fowler's Introduce Parameter Object): the builder fills it, the constructor reads it |
| `Agent/EngineTools/EngineSkills.cs` | The engine's own skills set up in one place: the script runners, the skills folder's library the host's engines share, read when first used, the door, drafting, reload and the commands a person types |
| `Agent/Turns/` | `TurnRunner` (one turn: the conversation started and added to, its tools and system prompt as they were at its start, the reply whole or streamed, a cut-off reply continued; it opens the turn's span (F52), made current again after every `yield` of the streamed form), `ChatPipeline` (the middleware in its order, and the summaries' client; every model request traced (OpenTelemetry, no content)), `PrinciplesFirstChatClient` (the principles first on every request of the summaries' and the tools' models), `ToolCallText` (a call's arguments on one line for the CLI and Rider), `TurnEnding` (when a tool ends the turn, and whether the person said stop), `TurnTools` (the running turn's conversation's tools, an ambient scope the guards read for the loop's final request, and the tool an answer owes while it is asked for) |
| `Agent/Turns/Ending/` | `OwedEnding` (whether an answer still owes its identity's ending tool, a refused call of it owing it still, and the request that asks for it, up to `Limits:Turns:EndingAsks`), `OwedToolMissingException` (the turn's failure when the tool never comes), `StreamedReply` (one streamed reply on its way into the chat: whole when it finishes, its tool calls when the turn ends early) |
| `Agent/Turns/Pacing/` | `PacedStream` (the stream operator `turn.Paced(clock)`: a turn's text handed out at `WordPace`'s pace in whole words, everything else in the turn's order, when `Agent:StreamPace` is on), `WaitingText` (the text not yet handed out, cut on a whole word) |
| `Agent/EngineTools/Skills/SkillReadTools.cs` | `ReadSkill`: one of the identity's on-demand skills by its name (F129), only that identity's |
| `Agent/EngineTools/OwnTools.cs` | The tools an engine registers itself: the clock in every session, the toolsets' objects, and the self-extension tools as the `skills` toolset, the door to the skills the agent keeps among them (F97.1) |
| `Agent/EngineTools/Skills/SkillDoorTools.cs`, `SkillMakingTools.cs`, `SkillReloadTools.cs`, `AgentSkillTools.cs`, `ListedSkillsFunction.cs` | `UseSkill`, the one door to every skill, `CreateSkill`, which takes the skill as one `SkillDraft` (its name, its `SKILL.md`, its parameters, its script and its example, each field with the description the model reads), drafts it proved by its example and notes it as the chat's own, and `ReloadSkills`, which reads the skills folder again so a skill dropped in by hand is reachable at once and listed in the next chat, in a chat whose agent has the `skills` toolset (F97.1), registered together as `AgentSkillTools`: each acts for the chat whose turn is running, which the turn's `TurnTools` scope names; `ListedSkillsFunction`, a Decorator on its function, puts the approved skills after its description, frozen with the chat's tools |
| `Agent/Commands/UserCommand.cs` | The commands a person types, an enum: each member carries the name it is typed by and its line in `/help`, so a command is listed because it exists |
| `Agent/Commands/MistypedCommand.cs` | A first word of `/` and then only letters, a to z, that is no command. One slip from a command (a letter too many, one missing, one wrong, or two swapped) is answered with that command's name, whatever follows it, and the command is never run; any other such word, or `/` alone, points at `/help` when it stands alone. A path, a sentence such as `/etc is full, why?` and a word with any other character in it are messages for the model |
| `Agent/Commands/ToolList.cs` | What `/tools` answers: the tools the chat was sent, or the engine's before its first message, the ones that wait to be found among them. They pass the same `ToolGate` a turn's tools pass, asked for the same identity, so each stands under what the program's rule says of it: it needs your yes, it doesn't, or the program refuses it. A tool's name and words may come from another's server, so each stands between backticks, which a host that draws Markdown shows as they are written: a code for each character that doesn't show and for a backtick, and a backslash doubled. The words are its first sentence, or as many whole words as fit in a row of 79 cells, so no tool can write a row, a heading or a link of its own. Last come the notes of the chat's toolsets (`WithToolsetNotes` on the builder; `ProfileEngineBuilder` hands over each toolset's `Reason`): `Off now:` when the reason says the toolset is off, `Note:` for any other, such as a server that hasn't answered since a time. A blank line stands between two headings and before each note, since Markdown would otherwise draw what follows a row as part of it. An optional toolset (`eye?`) that was already away when the chat opened isn't in the chat, so the list can't name it; the log does |
| `Agent/Commands/UserCommands.cs` | `/help`, `/tools`, `/skills`, `/skills <name>`, `/approve <name> <hash>`, `/reject <name>`, `/usage`: read from a message's first word, only one that starts with `/`, and answered without the model. `/help` lists every command, then the lines the host hands in; it and `/tools` need no skills, so they answer when the skills' owner can't be reached. The others answer from the skills the agent made (`/skills` lists the drafts with their short hashes and examples and the approved skills, `/skills <name>` shows a draft's `SKILL.md`, parameters and script under its short hash, `/approve` takes the whole hash or its first 8 characters or more and gives its usage for less, and `/approve` and `/reject` leave a note for the model of the chat they were typed in), the skill files and the session's usage |
| `Agent/Commands/SkillDecisions.cs` | The decision about a skill the agent made, approved for every chat, kept for this chat only, or rejected: one decision the chat's buttons (`AgentEngine.DecideSkill`) and the typed `/approve` and `/reject` both reach |
| `Agent/Approvals/` | What the host's policy says of each tool (ADR 0138): `IApprovalPolicy` and its answer `ToolApproval` (run, ask, ask every time, refuse), the default `AskBeforeDestructive`, `ToolGate` (each turn's tools wrapped as the policy says, an ask refused in a visitor's turn), `RefusedTool` (a call answered with a refusal, never run) |
| `Agent/Approvals/Questions/` | A question that is asked every time: `AskedEachTime` (the mark on it, which any screen can read and no public method puts, as safe as the chat's history that holds it), `EachTimeTool` (the wrapper that tells the turn which tool's questions to mark) and `HistoryMark` (how a mark is put on a question or an answer and read back, also from a saved chat) |
| `Agent/Approvals/Answers/` | What happens to an answer: `ApprovalAnswers` (a chat's answers kept apart from its history until the set is whole, or rejected whole by a new message), `PendingApprovals` (which requests the history asked and which still wait), `ToolLoopHistory` and `FunctionCallCopy` (the tool loop's own copies, so the history stays as sent), `CallKey` (what makes two calls the same) and `RememberedCalls` (a call approved for this chat answered by the engine, within the tool-round limit) |
| `Agent/Tools/ToolRegistry.cs` | The tools in name order (one name each), public methods as tools, discovered tools |
| `Agent/Tools/ToolFunctionOptions.cs` | How a tool method is described to the model, for the catalogue's tools and the engine's own: its name, its description and every description in its parameters' schema with LF line endings, whatever the checkout, and its effect in the function's `AdditionalProperties` |
| `Agent/Tools/ToolEffect.cs`, and `LouisAgent.Abstractions`' `Tools/ToolEffectAttribute.cs` | What a tool does to the world, MCP's four hints: the attribute a tool's method carries, and the record the engine reads from it once and every reader asks of a function (`Of(tool)`, and `IsCarriedBy(tool)` for whether it carries one at all), `Undeclared` (destructive and open-world) for a function that carries none; `ToolFunctionOptions.For` refuses a method with no `[ToolEffect]` |
| `Agent/ChatKey.cs` | Names one chat, one for each `Conversation`; `ChatKey.Current` is the running turn's chat and none outside a turn, so a part shared by every chat of an engine, such as a server's read tool, keeps what belongs to one chat apart (Ambient Context) |
| `Agent/Conversation.cs` | One chat: its `ChatKey`, its messages, opening with the system prompt, which a host reads and adds to but never changes (Encapsulate Collection, ADR 0008), the tools it was started with, for a chat resumed from a store whether those tools moved since its turns were saved, and the names of the skills it drafted, by which only it finds them, and the notes for its model's next turn of what the person did outside the chat, such as `/approve`, put before their next words in a `<system-reminder>` and told once (F97.1) |
| `Agent/Tools/FrozenTool.cs` | A tool as a conversation first sent it (a Decorator on `DelegatingAIFunction`): its name, description and schema kept, and a call to one the engine no longer offers, after a `/reject`, answered rather than run |
| `Agent/Tools/ToolsFingerprint.cs` | A tool list's mark: each tool's name, description and schema in order, hashed, so a resumed chat knows whether its tools changed |
| `Agent/Tools/Parameters/DeclaredParameters.cs` | The argument names a tool's schema declares, in its order, which the log line and the audit record read: a name beyond them is the model's own and is never written |
| `Agent/Tools/ToolDeferral.cs` | F97.3: which of an engine's tools wait to be found, decided once they are registered: every tool but the ones its toolsets keep loaded and the engine's own, when the provider can search and `Agent:ToolSearch` says so (on, off, auto past ten) |
| `Agent/Turns/Guards/` | Around each call. `ToolCallGuards`: logging, a call missing an argument never run, cut-off calls never run, a tool that ends the turn ending it, only the owed tool run while an answer is asked for it, tools kept on the final request, and a sub-session's prompt budget (past `Limits:Delegation:SubSessionPromptBudget` the next request answers without tools). `OversizedResults`: a result over 50,000 characters condensed by a tool-less model call into a `ToolOutputSummary` record, checked in code (`SummaryFault` says why one isn't used), or cut short when that fails. `MissingArguments`: what a call left out, in the tool's own words (FX108) |
| `Agent/Toolsets/ToolsetCatalog.cs`, `ToolsetDefinition.cs`, `ToolsetContext.cs` | Every toolset a session can load (F5): name, description, the settings it needs, its tool class and guide; resolves a session's list (`ToolsetException` for an unknown or unavailable one); `SitePlacesSlot`, where a host puts its site's places once it maps the site, so a pack's tool can find them (F127.7) |
| `Agent/Catalog/AgentCatalog.cs` | The catalogue the composition root builds from the contracts an identity or a pack implements (`IAgentIdentity`, `IAgentPack`, `IDataFeed`; CL15, ADR 0027; they live in `LouisAgent.Abstractions`' `Packs/`): core's toolsets then each pack's, every tool name, the packs' read-only feeds (ADR 0070), their data uploads (`Imports/`: `IDataImport` and its records, ADR 0071), the start-up checks (a name nothing provides, a name twice, a `Requires` cycle), refused with `AgentCatalogException` before the host listens |
| `LouisAgent.Abstractions`' `Packs/Files/` | F171.1: what a pack may ask about a chat's files. `ISessionFiles` (`Find` a file by its name, `Forget` one, `TryKeep` one a tool hands over, which a host refuses by default), `FileNotKept` and `FileNotKeptReason` (why a chat won't keep it: no files here, too large or the chat full, with the two numbers), `SessionFile` (its name, kind and bytes), `FileMediaType` (the five kinds a model reads, by their wire names: `image/jpeg`, `image/png`, `image/gif`, `image/webp`, `application/pdf`) and `NoSessionFiles` (a host that keeps none); `IPackContext.Files` defaults to it, as `Places` defaults to `NoSitePlaces` |
| `LouisAgent.SessionStream`'s `Wire/Requests/AttachmentRequest.cs` | A file that goes with a message: its name and its text, or, for a photo or a PDF a tool reads, its `Bytes` (base64 in the JSON) and `MediaType`, left out of the JSON when unset (F171.1) |
| `Guardrails/` | `Network/SsrfGuard` (public addresses only, every hop and at connect time); `Auth/HostAuth` and `HostAuthDecision` (a host on the network fails closed without a key, FX18), `Auth/ThisMachine` (whether an address or a web page's origin is this machine, which the API and the MCP server ask), with `Config/AuthMode` for a host's `Auth` setting. `WorkspaceBoundary` (relative, inside the root, no symbolic links) and `SensitiveFiles` are `LouisAgent.Abstractions`' `Guardrails/Workspace/` |
| `Hosting/AgentHost.cs`, `AgentHostContext.cs` | Bootstrap for every host (S, CL15: the flow only): options, client, prices, rates, ledger, the eval's recordings, the tool models, the catalogue (handed in, or built by the program's function from the tool models, F171.1), engine; `UsageLedger` (where the records go), `ToolsOnlyChatClient` (the MCP server's stand-in) |
| `Hosting/Builder/` | F140.1: `LouisAgentStartup` (`AddLouisAgent` on .NET's `IHostApplicationBuilder`), `LouisAgentBuilder` (the catalogue and the host's parts), `CatalogEntries<T>` (a pack or an identity by its instance or its type), `CatalogPart` (which kind, as a refusal names it), `AgentHostRun` (a console host's start, run, stop and dispose), and `Messages/` (`BuilderErrorMessage` and its holes) |
| `Hosting/Prompts/SkillLoader.cs` | The system prompt assembled from skill files: the principles, the role, the guides of the session's toolsets, each one as its body from `PromptCatalog` (no header, CL27); `ToolsetsOf`, the toolsets a role's header always loads (F33, ADR 0025), which the API's sessions add |
| `Hosting/SessionLlms/SessionLlmLoader.cs`, `SessionLlm.cs` | The models a session may name, by pair: every profile `Llm:Profiles` lists, each with the client, usage mapping, tool support and thinking its provider needs, the lookup agents' choices checked (a profile that isn't there is refused, and a profile needs the host's own `Llm:Profile` named), and every pair a prompt's header names checked to be one the host runs |
| `Hosting/SessionLlms/ToolModels.cs` | F171.1: the models a pack's tool may be given, the instance's (`Instance`) and each profile's (`Named`, which throws `SessionLlmException` naming the profiles for one that isn't there), each wrapped once by `ChatPipeline.BuildToolClient`; the host hands them to the program's catalogue function |
| `Hosting/AgentEngineFactory.cs` | One engine per toolsets + role + level, shared by the sessions that ask for the same: the coordinator that checks a request, keeps the cache in `Engines/`, hands a build to `ProfileEngineBuilder`, and answers what the host can offer; its constructor is internal and takes one `AgentEngineFactoryParts` |
| `Hosting/Engines/AgentEngineFactoryParts.cs`, `ProfileEngineBuilder.cs` | What the factory is made of, which `AgentHost` assembles (the model, the settings and the engines' defaults through the constructor, those defaults one whole `AgentEngineParts` with the limits, recordings and clock among them, the catalogue, the LLM profiles), and what makes one profile's engine from those defaults through the engine's builder |
| `Hosting/Engines/EngineCache.cs`, `ProfileKey.cs` | The factory's cache (a class: built once on first use, outside the lock; past the host's `Host:Engines`, 16 unless it says otherwise, the least recently used is dropped) and the key it holds engines by (a record: toolsets, role, level, LLM profile, tool; its `Text` is what `Profiles` shows) |
| `Hosting/Discovery/IToolDiscovery.cs`, `NoToolDiscovery.cs` | The seam for tools found outside the engine (CL57): a host hands its discovery in through `HostServices.Discovery` and `AgentHost` starts it once the engine is built; none looks nowhere. Rider's is the ACP server's ([LouisAgent.Acp](LouisAgent.Acp.md)) |
| `Logging/ForwardingSink.cs`, `LevelTagEnricher.cs` | The root logger's one sink, which passes each line to the current configuration, so a logger made before the host configured logging still writes there; and the tag the console prints in brackets |
| `Logging/AgentLogging.cs` | Serilog behind `ILogger`, configured once per process: the console on stderr (`[INFO]`, or a tag such as `[TOOL]`), and with `Agent:LogDirectory` a run file per process and the JSON-lines records; with `OTEL_EXPORTER_OTLP_ENDPOINT` every line also to that OpenTelemetry collector, named by `ServiceName` unless `OTEL_SERVICE_NAME` says otherwise (F52); its `Configure(logDirectory, content)` also sets what the lines show of values (F18), and its `ShowOnConsole(mode)` which lines the console shows, kept through every later `Configure` |
| `Logging/ConsoleLogMode.cs` | Which log lines are on the console, `Agent:ConsoleLog`: `all` (the default) or `warnings`, warnings and errors only |
| `Telemetry/IHostTelemetry.cs`, `NoTelemetry.cs` | The seam for what a host does with telemetry (CL33): add the log sinks, start the tracer once the .env files loaded, flush; `NoTelemetry` does nothing but install the crash handler. The tracer and the collector's sink are [LouisAgent.Core.Telemetry](LouisAgent.Core.Telemetry.md)'s, handed in through `Hosting/HostServices` |
| `Telemetry/TurnSpans.cs`, `SpanTag.cs` | A turn's span (F52), `invoke_agent {agent}` (the GenAI conventions' name), opened by `TurnRunner` around both forms of a turn; tagged with the agent (`AgentEngine.Name`: the profile's role, or the default mode, set by the factory) and, from the usage scope, the session, host, turn, run and task (`SpanTag`, wire names the conventions' or `louis_agent.*`; a missing id left off). Under it Microsoft.Extensions.AI opens no `orchestrate_tools`: the model requests and tool calls are its children. `Fail` sets the error status with no description and records the exception (type, message, stack) as an event. A sub-session's turn nests under the parent's tool call across the HTTP hop with nothing of ours: `HttpClient` writes the W3C `traceparent` and ASP.NET Core reads it (held by `PeerTraceTests` in core and the API) |
| `Hosting/HostServices.cs` | What a host's program hands `AgentHost.Build` besides its catalogue (CL33): how to build the web access (`WebAccess.Create`) and the telemetry (`OtlpTelemetry.Instance`); what is left out is the Null Object |
| `Telemetry/LastChance.cs`, `Telemetry/Messages/TelemetryLogMessage.cs` | The process's last word (F52), installed by the host's telemetry (`IHostTelemetry.Start`, collector or not, CL33): an exception nothing caught (`AppDomain.UnhandledException`) is one Critical line with the exception object (type, message, stack), then the logs and the spans flush; a faulted task nobody awaited (`TaskScheduler.UnobservedTaskException`) is marked observed and logged as an Error, no flush Log an exception once, where it is handled |
| `LouisAgent.Abstractions`' `Logging/Content/LogContent.cs`, `LogContentMode.cs` | What a log line shows of a value it was given. `Agent:LogContent` `hashed` (the default): `#` + 12 hex digits of an HMAC-SHA256 under a random per-process key (made at start-up, never written, kept across `Configure`) + the length, e.g. `#3f9c0a1b2d4e (10)`, so equal values match inside a process and a list of towns can't reverse them; `full`: the values. `Of(value, cut)`, `OfArguments(arguments, declared)` (the names the tool declares in order, each value hashed, then the names it doesn't as one count and hash, never written, the whole line cut at 2,000 characters with `...`), and `JsonOf(arguments)`, the arguments' JSON for the records and an oversized result's summary, which writes a value .NET can't write again (an escaped lone surrogate, nesting as deep as the serializer goes) as the JSON the model sent, so no input stops a call before it runs. The mode is read by name as the host starts, and an unknown one stops it. Used by the tool lines, the two records and the shops pack |
| `Logging/ToolCallRecords.cs`, `RecordFormatter.cs`, and `LouisAgent.Abstractions`' `Logging/MessageLogging.cs` | `logger.Log(level, Member, new { Hole = value })` for a message enum member (`MessageLogging`); the two records (`oversized-tool-results.jsonl`, `truncated-tool-calls.jsonl`), written as `timestamp` and camelCase fields |
| `Config/LlmSettings.cs`, `LlmOptions.cs`, `CacheLifetime.cs` | The `Llm` section: the profile the host runs and the profiles listed, each a provider (`anthropic` by default), model, alias, endpoint, key, tool support, thinking (a `ThinkingEffort`), cache and its lifetime, retries and a request's wait |
| `Config/Models/` | `ModelPair` (a model word and an effort, such as `haiku at low`) and `ModelPairs` (a host's pairs, one per profile: its default, which profile a pair names, which pair a profile has); the settings' checks refuse a profile with no plain alias and two profiles on one pair |
| `Config/AgentOptions.cs` | The `Agent` section: workspace, skills directory, the skills' seed, the skills' owner and its key, web search and its keys, the self-hosted web, logs, usage, prices and rates, culture and time zone, peers and their keys, roles, lookup models, replay, and the script interpreters under `Scripts`; each text reads blank as none, each choice is an enum |
| `Config/Settings/`, `Config/Limits/`, `Config/Choices/` | `CoreSettings` (the three bound sections, one parameter), `CoreSettingsBinding` (binds them, for the builder and a host built by hand), `SettingsSection` (bind a section, check it at start, record its `BoundSection` for the golden appsettings files), the post-configure defaults and checks of each section; `EngineLimits` in its four parts, each value in its range; the choices core's settings read, `WebReplayMode`, `RatesFormat` and `ThinkingEffort` |
| `Config/` (and `LouisAgent.Choices`) | `SettingChoice`, the one parser for a value that names a member of an enum (in `LouisAgent.Choices`, a project that references nothing, so a pack, an eval set, a host or the browser can all use it; core references it): the member's name or its wire name (`[WireName]`, built on .NET's `JsonStringEnumMemberName`) with the case ignored, an alias, never a number; `Wire(member)` writes the text back, `Names<T>()` lists the wire names (ADR 0024, ADR 0043) |
| `Config/ToolSearch/` | `ToolSearchMode` (auto, on, off), read by name from `Agent:ToolSearch`, refusing a word it doesn't know |
| `Messages/` | Core's shared message enums: `ErrorMessage` (`ApiKeyRequired`, the one text two hosts share) and `UserText`, the texts two areas use. `ToolMessage` and `MessageText` (`Format`, `Template`, `Holes`) are `LouisAgent.Abstractions`' `Messages/`. An area's own enums sit in its `Messages/` folder beside its code: `Agent/Messages/` (`AgentErrorMessage`, `AgentToolMessage`), `LouisAgent.Core.Web`'s `Messages/` (`WebLogMessage`, with `WebToolMessage` in `LouisAgent.Core.Web.Abstractions`' `Messages/`), and so on, each named `{Area}ToolMessage`, `{Area}LogMessage` or `{Area}ErrorMessage` (the split by area, F18) |
| `Llm/LlmClientFactory.cs`, `ILlmClientFactory.cs`, `Llm/Providers/ILlmProvider.cs`, `Llm/Providers/LlmLimits.cs` | Options → `IChatClient` through the provider a profile's `Provider` names among the ones the host gave (CL57, ADR 0003): `ILlmProvider` is a provider's name, client, usage mapper and prompt caching; the factory is the registry, wraps the client for caching and reads both cache settings for every provider; `LlmLimits.MaxOutputTokens` (16,000) is the one number the turn and a provider share. The providers are [core.anthropic](LouisAgent.Core.Anthropic.md), [core.ollama](LouisAgent.Core.Ollama.md) and [core.openai](LouisAgent.Core.OpenAi.md); core ships no SDK |
| `Llm/Caching/IPromptCachingStrategy.cs`, `NoPromptCaching.cs`, `PromptCachingChatClient.cs` | F4: how a provider marks a request for its prompt cache, the no-op default, and the client that applies it (skips summary requests and a tool's, F171.1) |
| `Llm/Thinking/IStaleThinking.cs`, `StripStaleThinking.cs` | What a chat resumed on moved tools does with its saved thinking: a provider's strategy (`ILlmProvider.CreateStaleThinking`), the default stripping it and keeping the words, calls and results |
| `Llm/Failures/` | F8: what a model's failure means and what is done about it. `ModelFailure` and `ModelFailureKind` (transient, an account limit with its reason and when it lifts, or other), `IModelFailures` and its Null Object `NoModelFailures` (a provider strategy, ADR 0003), `AccountLimitException`, and `RetryingChatClient`, which asks again after a transient failure before any content, up to the profile's `MaxRetries`, and turns an account limit into its exception |
| `Llm/ToolChoice/IOwedToolChoice.cs`, `ForcedToolChoice.cs`, `AutoToolChoice.cs` | How a model is asked for a tool its answer owes: a provider's strategy (`ILlmProvider.CreateOwedToolChoice`, ADR 0003), the default making the model call it, the other leaving it the turn's own tools to choose from, for a model that refuses to be made to call one; a session's own model brings its own |
| `Llm/ToolSearch/IToolSearch.cs`, `NoToolSearch.cs` | F97.3: how a provider lets a chat's tools wait to be found, a strategy beside the cache's (ADR 0003): it wraps the engine's client below the replay; the Null Object default can't search, so every tool is sent |
| `Llm/UsageMapping/IUsageMapper.cs`, `StandardUsageMapper.cs` | Provider usage → input / cache write / cache read / output / reasoning, by the Microsoft.Extensions.AI contract |
| `Llm/UsageMapping/UsageRecordingChatClient.cs`, `PromptHash.cs` | Middleware that records one `UsageRecord` per model request, streaming or not, with the prompt's hash (`PromptHash.Of`: SHA-256 of the leading system messages, the instructions and the tools as sent, F18); a cancelled request (a stopped stream, or a timed-out non-streaming call, FX9) is recorded as `cancelled`, an answer that broke off after its first words as `failed`, and a refusal before them isn't recorded |
| `Llm/UsageMapping/MostTokens.cs` | The most tokens a request that ended early can have used, for its line's `most`: the prompt as the provider counted it, else its bytes with what they don't show (a picture, a file, the provider's words about tools), and the longest reply it was allowed |
| `Llm/UsageMapping/UsagePurposeChatClient.cs` | F171.1: a Decorator that opens a `UsageScope` of one purpose around each request, streamed or not, so the ledger tells a tool's call apart while it keeps the turn's host, session and turn |
| `Llm/Replay/` | The model's answers recorded and replayed. `ModelReplayChatClient` (MEAI's `CachingChatClient` with streaming coalesced, over the replay store: web `Record` calls the model and saves the answer and never reads; web `Replay` with `Model` answers only from the recording and throws on a miss; anything else passes through; the mode is read from the flow on each request; a hit is tagged `replay_hit` on the response and has no `Usage`), `ModelAsk` (a request as a recording keys it: model, system hash, each tool's name and hash, settings hash, each message's role and hash, never a message's `CreatedAt` or `MessageId`; the recording format) and `ReplayMiss` (a miss names the first part that changed, against the recording that matches longest). Innermost in the pipeline |
| `Agent/Replay/` | FX235: each tool's answers recorded and replayed. `RecordedTool` (a Decorator on Microsoft.Extensions.AI's `DelegatingAIFunction`, which hands the tool's name, schema and method through) wraps every function `ToolRegistry.Add` takes when the engine keeps recordings: a recording trial runs the tool and saves its answer, or its failure's message, under `ReplayKind.Tool` and a `ToolKey` of the tool's name, the model's id for the call (read from the tool loop's `FunctionInvokingChatClient.CurrentContext`) and its arguments as compact JSON, so a key made on Linux answers on Windows; a replay that replays the model too hands back the recorded model answers whole, ids included, so each call answers from its own recording, two calls with the same arguments each with theirs (FX258), and never runs the tool, a call it never saw a `ToolReplayMissException`; anything else, a replay with a live model included, runs the tool. While it records, it observes the call's sub-session events beside the host (`SubSessionFeed.ObserveAlongside`) and keeps each `message_start` tagged with the call's id in the index line's optional `sub_session_starts`, left out for a call that opened none; a played-back answer (`ReplayAnswer<T>.Answered.SubSessionStarts`) reports them to the feed again before it answers. `ToolRegistry.Remove` takes a tool out by the tool it was given, through `RecordedTool.Wraps`; `PlayingBack()` names the trial a call now would be played back from, which the audit asks too |
| `Agent/Audit/` | `AuditedTool`, the Decorator the registry puts around each tool, outside its recorder, writing a call's records through the sink (part 20), and `CallOutcome`, the rule for what became of a call; in `Arguments/` `AuditArgumentRules` (the marks read once when a tool's function is made), `AuditArguments` (each argument kept or hashed, the undeclared keys counted), `AuditValueBytes` (a value as it is hashed) and `AuditSecretNames` (a secret's field name, which no mark may make readable), and in `Drafts/` `ReadableDraft`, a draft record's marked fields read as the binder reads them |
| `Audit/Records/` | One record: `AuditEvent`, a closed set of kinds each naming its schema and its writer, `AuditEvent.ToolCall` (the call, its `AuditEffect` with the `EffectSource` it came from, its arguments, its `AuditStage` and `AuditOutcome`, the recording a played-back call came from) and `AuditEvent.WriterClaim` (a writer's claim at open), and `AuditJson`, the one strict set of options every record is written and read with; in `Arguments/` `AuditArgument`, `AuditValueKind` and `UndeclaredArguments` |
| `Audit/Hashing/` | `AuditHashKey`, the key values hash under (`Agent:AuditHashKey`, else the process's own) and its id, and `AuditHashKeySource` |
| `Audit/Integrity/` | `AuditEnvelope` and `AuditLine` (a line's exact bytes), `ChainHash`, `ChainTip` (where a chain ends) and `TornBytes`; in `Reading/` the strict `EnvelopeReader`, `TornReader` and `EnvelopeProblem`, and `AuditEventReader`, the one strict reader of a line's record |
| `Audit/Sinks/` | `IAuditSink`, what an engine is handed; `ChainedAuditSink`, the chain and the broken rule over an `IAuditStore`; `NoAuditSink`, never ready; `AuditUnavailableException` |
| `Audit/Recovery/` | `OpenCalls`, the calls begun and not yet ended among records read in order, paired by operation whoever wrote the end, which both stores' recovery reads through |
| `Audit/Files/` | The default store: `AuditFileStore`, `AuditFormat` (`format-4`, the folder its lines are kept in), `AuditFolder` (the folder's full path, and its refusal of a link on the way to it), `AuditGate` (one per folder in a process), `WriterLock` and `AuditRecovery`; in `Segments/` the files' names, their refusal of a segment that is a link, and their lines as on the disk |
| `Audit/Verification/` | `AuditVerifier.Verify(audit)`, its `AuditVerdict` with each writer's `WriterLines`, the `ChainBreak` and `ChainProblem` it names, `TornTail` and the `AuditLimit`s every verdict carries |
| `Audit/Platform/` | `IFileLock` and `OsFileLock`, `IFolderSync` and `OsFolderSync`, and `AuditGuarantee`, the three facts a flushed write gives in a folder, by its OS and its file system, read with `FileSystemOf`; `OsFamily`, the OS a writer's claim names |
| `Hosting/Audit/AuditStoreOpener.cs` | How a library outside core opens one kind of store, by the `AuditStoreKind` `Agent:AuditStore` names, composed with `LouisAgentBuilder.AuditStore(opener)` |
| `Hosting/Audit/AuditRecord.cs` | `Open`: the program's own sink, else the composed store `Agent:AuditStore` names, else the file in `FolderOf` the settings (`Agent:AuditDirectory`, else `Agent:LogDirectory`'s `audit/`), opened at start with its writer's claim and its guarantee logged; neither stops the host |
| `Hosting/Audit/WorkspaceComparison.cs` | Whether a folder lies inside the agent's workspace, every link on the way to both followed; the audit record's folder and the sign-in keys' are each held to it, and each says no in its own words |
| `LouisAgent.Core.Anthropic` ([its doc](LouisAgent.Core.Anthropic.md)) | `AnthropicUsageMapper` (cache writes, and the 1-hour part from the raw response or the stream's `message_start`) and `AnthropicPromptCaching` (marker 1 on a copy of the system prompt with the profile's `CacheTtl`, marker 2 the top-level `cache_control`, 5 minutes) |
| `Prompting/Providers/MarkdownSkillProvider.cs`, `CompositeSkillProvider.cs` | Every skill file we control is plain markdown read by `MarkdownSkillProvider`; `CompositeSkillProvider` joins them into the system prompt (CL13: the seam's implementations in `Providers/`) |
| `Prompting/Languages/ScriptLanguage.cs` | The script languages a skill's script may be in (bash, PowerShell, Python; F18), known from its file's extension (`ScriptExtension`); a leaf folder that uses nothing of core, so the top of `Skills/` and every other folder may use it |
| `Prompting/Roles/RoleCatalog.cs`, `RoleException.cs`, `RoleFiles.cs` | A session's role (F21; "personality" before CL13 and CL14): its file, a subagent's inside its agent by its address (ADR 0133), valid names, the ones available; `RoleFiles` finds a role's file (the default mode's when none is named) and refuses a name from another level |
| `Prompting/RoleLevel.cs` | The level a session runs at (agent, subagent, lookup; CL8, ADR 0133), at the top of `Prompting/`, since a prompt's header names it too and the skills' folders use only the top |
| `LouisAgent.Abstractions`' `Prompts/PromptFolder.cs`, `PromptFileName.cs` | The folders and files a prompt sits in, one set of names the engine, the identities and the packs share (ADR 0043, CL68.2): `agents`, `subagents`, `lookups`, `skills`, `functions`, `toolsets`, `shared`, and `voice.md`, `SKILL.md`, `lookup.md`; `RoleCatalog` and `SkillFiles` build every path from them |
| `Prompting/Headers/` | Every prompt's and skill's front matter (CL27, ADR 0063): `PromptHeader` (name, description, level, toolsets, an identity's skill's load, the script a skill the agent made runs, F97.1, the tools a toolset's skill keeps loaded, `metadata.loaded`, F97.3, and `Pair`, the model and effort an ask runs an agent on, from `metadata.model` and `metadata.effort`), `PromptFile` (path, header, body), `PromptHeaders.Split` (the one strict reader, YamlDotNet's node model: a header the YAML reader stops on, such as lists nested too deep, an anchor or an alias (`&` or `*` before a value), which `Yaml/AnchorlessParser` stops at as the text is read, a key that is a list or a mapping, an unknown key, a name not the file's, a bad level, a missing description, half a pair, an effort that isn't one, a pair on a lookup agent's file or an unclosed fence refuses the file with `PromptHeaderException`, naming it; a file without the fence is read whole), `PromptCatalog` (every embedded prompt read once, lazily, after the host registered its prompts; the loader takes bodies from it, `SkillLoader.ToolsetsOf` a role's toolsets, F33, and the API's admin list). The refusals are `Messages/PromptHeaderMessage` |
| `Agent/Toolsets/CoreToolset.cs` | Core's two toolsets, `skills` and `agents`, as an enum (ADR 0043), shared by core, the hosts and their tests; the lower-case name is the wire name, written with `.Wire()` (F18). The catalogue stays open: a pack adds names core does not list |
| `Prompting/SkillFileSource.cs`, `SkillFiles.cs`, `SkillFolder.cs` | The built-in prompts in `shared/` and `skills/` (a toolset's skill, `skills/{name}/SKILL.md`, F97.1), embedded with a manifest and read only from the assembly (`ManifestEmbeddedFileProvider`), the markdown alone, since read from the root the provider also lists its manifest; their paths, the files `AgentHost` loads by name, and the paths of a skill the agent made (its folder, a draft's under `drafts/`, its `parameters.schema.json` and its `examples/example.json`, F97.1); `SkillFolder`, where the skills folder is, and where a prompt file comes from (the assembly only, a copy on disk ignored and logged) |
| `Prompting/Headers/SkillLoad.cs`, `Identities/` | An identity's skills beside its voice (F129), in `agents/{identity}/skills/`: `IdentitySkill` (its name, when it's needed, the text), `IdentitySkills` (the always ones go in the prompt, the on-demand ones are listed), `SkillLoad` (always, on demand, or left out in a model's own file); in `Variants/` `PromptVariant`, a model's keys and the file beside a prompt it reads, and `PromptVariantCheck`, the rules such a file keeps, checked at start (its toolsets and its pair are its base's) |
| `Prompting/Headers/Agent/` | A skill the agent made or a person dropped in (F97.1), a folder of its own: `Skill` (its name, description, instructions, script and language, parameters, and whether it is a draft or approved), `SkillParameters` (the `parameters.schema.json` as written, each parameter's `SkillParameterType`, the required ones), and in `Reading/` `SkillReader`, which reads the folder or refuses it with a `SkillRefusedException` saying what to change, and lists every problem of its files at once as `DraftProblem`s, each naming its `SkillDraftField` and, for a script's language or a parameter's type, the values that would do, both asking the one `SkillFolderCheck`, so a folder with no problems always reads; in `Arguments/` `SkillArguments`, which names every problem with a call's arguments (a required one left out, one the skill doesn't take, a value of the wrong type) in `Messages/SkillToolMessage`'s words, before a script runs, each a `DraftProblem` carrying the parameters there are or the type it should be; in `Running/` `SkillRunner`, which runs a skill's script with the call's arguments as JSON on stdin, never in its command line or environment, within 60 seconds, through core's Python, PowerShell and Bash runners behind one `ScriptRun` delegate, and gives a `SkillAnswer` (the text, and whether it succeeded); in `Library/` `ISkillLibrary`, the one seam every engine reaches the skills through, its calls awaited: `Approved` and `Changed`, `DraftsAsync`, `HashOfAsync`, `ReadDraftAsync`, `DraftAsync`, `ApproveAsync`, `KeepAsync`, `RejectAsync`, `UseAsync` and `ReloadAsync`; in `Library/Owner/` `SkillLibrary`, the owner, on the skills folder: every skill folder in it but `drafts/`, in name order (`SkillFolders`), a folder with no `SKILL.md` passed over and a skill that won't read logged and left out, `UseAsync(name, ownDrafts, use)`, which hands a chat an approved skill or a draft it kept, never another chat's and never one changed since it was kept, each run from a `SkillSnapshot` cut under the lock and deleted after, so what runs is the version named even when a new draft of its name lands mid-run, the drafts waiting, a waiting draft's `SkillDraftHash` (a SHA-256 over its name, its `SKILL.md`, its parameters and its script, each after its length, the example left out), and the decisions and the publish, which hold one lock, so an approval or a keep goes ahead only for the version whose hash it carries and a new draft of the name is never decided on the old one's hash, and `Upgrade`, a seed's newer version taken in under that lock; in `Library/Remote/` `RemoteSkillLibrary`, the stand-in a host that names `Agent:SkillAuthority` builds, over `SkillOwnerClient`, the owner's routes, failing closed with `SkillsUnreachable`; in `Library/Seeding/` `SkillSeed`, the seed planted once into an empty folder and its version in `.seed`, and `SkillSeeding`, what an upgrade added and kept; in `Library/Wire/` `SkillFolderFiles`, a skill's files as the routes carry them, read from a folder and written to one; and `SkillListing`, the approved skills as the model is shown them, one line each, its name and its description, the rest read on demand; and `BuiltInSkills`, core's skills in `skills/` the model reads on demand, such as `write-a-skill`, the standard a skill is written in; in `Drafting/` `SkillDrafting`, which proves a `SkillDraft` the agent wrote in a folder of its own under `drafts/.staging/` (a proving folder a crash left behind is deleted by `StagingSweep` when the library opens, once it is an hour old, since engines can share a skills folder), in four stages that each run only once the ones before found nothing (its name the spec's shape and neither an approved skill's nor a built-in skill's, with its parameters and its example each a JSON object, either sent as text a problem of its own field, both typed `object` in the schema the model reads by the `JsonObjectValueAttribute` marker, its files read back, its example fitting its parameters, the example running cleanly), and answers a draft that fails with every problem of the first stage that has any, one to a line with its field, and only then publishes it to `drafts/{name}/`, a waiting draft of its name moved aside, the new one moved in and the old deleted, with its `SkillExample` (the call and its answer) beside it; a draft that fails leaves the waiting one as it was and says what to fix; in `Door/` `SkillDoor`, the one way to every skill a chat may use: with a name alone it reads the skill (its instructions, parameters and example, or a built-in on-demand skill's text), with arguments it checks them and runs it, a call that doesn't fit gets its problems and the parameters, and a name the chat can't use gets the ones it can; `Languages/ScriptExtension` gives a script's language by its extension |
| *Tools the model asks for* | Packs now: [the general packs](../../../packs/docs/projects/general-packs.md) ([ADR 0076](../adr/0076-core-ships-no-agent.md)) |
| `Web/` | The seam for what the engine needs from the web (CL33): `IWebAccess` (the search provider, the browser if any, the renderer, a fetcher per call), `NoWebAccess` (every part says web access isn't set up, so a tool answers why), `WebParts` (web access from parts given) and `WebSetup` (the search provider's and renderer's names, and whether each is set up, which the eval studio records with a run, CL57). The interfaces `IWebSearchProvider`, `IPageRenderer` and `IWebBrowser` are `LouisAgent.Abstractions`' `Web/`, with the records they carry, since the pack contract names them; the web's messages, choices, page readers and exceptions are [LouisAgent.Core.Web.Abstractions](LouisAgent.Core.Web.Abstractions.md)'s. The browser, search, rendering, robots and the recorders are [LouisAgent.Core.Web](LouisAgent.Core.Web.md)'s; the web tools are the web pack's |
| `Delegation/AgentConversations.cs`, `Delegation/Agents/AskedPair.cs`, `Delegation/Messages/ModelPairToolMessage.cs` | The conversation with an asked agent and the model it runs on. `AgentConversations` opens a new conversation or carries on the one this chat kept, writes the answer back under the line that names who gave it, and refuses an ask that names another pair than the kept conversation runs on, a conversation opened naming none running on its server's default; `AskedPair` reads the pair an ask runs on once (the one it names, else the kept conversation's, else the agent's file's, or the reason the model reads), and leaves an address that reaches no agent to its own refusal, refusing a pair off the default in a turn held to it; the refusals are `ModelPairToolMessage`: `AskNeedsPair`, `HalfAPair`, `PairOnlyForAgents`, `EffortUnknown`, `PairNotHere`, `PairHeldToTheDefault`, `LookupHeldToTheDefault` (a lookup agent whose model is off the default, in a held turn, refused by `LookupAsk`), `KeptOnAnotherPair` and `KeptOnTheDefault` |
| `Delegation/Sequences/` | `IdentitySequences` (the rules a sequence keeps, which sequence an ask starts, and why a later step is refused), `SequenceRunner` (asks each step in order), `StepAsk` (one step, held to one ask's checks), `StepMessage` (what a step is sent, by `StepInput`), `StepOutcome` and `SequenceAnswer` (the answer and its line, built in code); the texts are `Messages/SequenceToolMessage`, and the record and its two choices are `LouisAgent.Abstractions`' `Packs/Sequences/` (F176, ADR 0117) |
| `Delegation/Addresses/` | `AgentAddresses` (an address resolved against the identities' files), `AddressedAgent` (what kind of agent it reaches, and the role a session for it opens with), `AddressKind`, `AgentCalls` (an identity asks only the agents its `Calls` names, whatever the model writes) |
| `Delegation/` | `Agents/AskAgentTools.AskAgent` (F127.3.1, ADR 0117): another agent asked by its address, on the model and effort its file names or the ask overrides (`AskedPair`, above; `Addresses/AgentAddresses` resolves it against the identities' files, the asker's `Calls` allow it; an address on another server, `partner:shop`, is checked against that server's `GET /v1/identities` first, read with its own key and kept ten minutes by `Addresses/Peers/PeerIdentities`, every request carrying the server's key from `Agent:PeerKeys` through `SubSessions/Peers/PeerHttp`, F127.3.2), one kept conversation per address per chat (`AgentLine`: a follow-up carries on, a busy one says wait, one its server can't open right now stays kept, a gone one starts over in the same call), its answer under a line built in code from its own tool calls (`DidLine`: who answered and what each call gave back, its first line, never what it cost, F127.4.2; FX27: a replay keys on what the model reads), an empty answer asked for once more (FX11); `AgentWorkTools.ReadAgentWork`: what an asked agent did, step by step, without its thinking, the latest 12,000 characters, read from its server's `GET /v1/sessions/{id}/work` so turns a visitor had in its window count (`SubSessions/SessionWorkReader`, F127.4.2), what streamed through the asker when the server can't say; at most 3 asks a turn, 5 minutes each; each reply's usage rolled up as one `sub_session` record into the parent turn and the ledger; `ShownReport`: an answer shown whole for an asker that relays answers (ADR 0079). `LookupAsk` (F30, F127.5, CL68.3): what `AskAgent` does for a lookup agent's address (`acme.lookup`, on this instance only, listed in the identity's `Calls`, resolved by `AgentAddresses.ResolveLookup` to `agents/acme/lookups/lookup/voice.md`): one task and one of the asker's own tools, one level down, on the model `Agent:LookupLlms` names, at most 16 a user turn, never kept, on the same child path; a tool sent to anyone else is refused, and a mode's prompt lists only the agents among its `Calls`. `AskAgent` also refuses an agent already in the turn's chain of asks (`Sessions/TurnChain`, the agents named by `AgentAddresses.ChainKeyOf`) and an ask past `Limits:Delegation:MaxDepth` (`Sessions/TurnDepth`); `AgentTools`: the agent's own tool names, set per turn, for what a lookup agent may be handed; `CallSlots`: the calls a turn may make, with the clock injected. The path both share is `SubSessions/` (S, CL15): `PeerSession` (a sub-session's life on a peer: opened, kept or deleted; a stop during the create gives it five seconds, so a child already made is still deleted, and a peer that hangs past them leaves the child to its own idle timeout; the delete has five seconds of its own, so a peer that never answers it can't hold the turn either), `SubSessionMessenger` (one message sent and read, asked again once when empty), `SubSessionStream` (the SSE stream read), `SubSessionUsage` (what it reported, and the line), `UsageRollUp` (one ledger row in the parent's turn), `SubSessionKind` (an asked agent's or a lookup agent's labels), `PeerHttp` (the key on every request, the timeout, the peer named or the only one), `ForwardedAttachments` (the model names the attachments, their contents come from the session) |
| `Sessions/` | What a host sets for a session's turn: `UserPlace` (where the user is, F22), `SessionAttachments` (files forwarded by name), `WindowPages` (the pages of the agents' windows on the visitor's screen, so an ask to a business sends it the page it sits in, FX134), `TurnChain` and `TurnDepth` (the chain of asks, and how deep it is), `Files/` (F171.1: `SessionFiles`, the turn's photos and PDFs held per flow, and `TurnSessionFiles`, what every pack context hands a tool, reading the running turn's), `SubSessionRegistry` and `OpenSubSession` (the children a chat keeps, F26, each with its `AgentWork`: the events it streamed, for the did line and `ReadAgentWork`), `SubSessionFeed` and `SubSessionEvent` (a child's stream, passed to the host live); `Replay/` (F18): `SessionReplay` (what an eval session does with the web, its trial in `Of`, held per flow like `UserPlace`, and sent on to a sub-session) and `WebReplayMode` (`Off`, `Record`, `Replay`; `Agent:WebReplay` read by name), `ReplayTrial` (the trial this flow records into or replays from), `ReplayClock` (the clock recorded or replayed, standing still within a trial, F18) and `Store/` (F18): `ReplayStore`, `ReplayAsk`, `ReplayKind`, `ReplayAnswer<T>`, `ReplayIndexLine` and `TrialFileName`, the saved input of every seam |
| `Agent/EngineTools/Clock/` | `ClockTools.GetToday` in every session (F22), in the user's time zone |
| `Agent/EngineTools/ToolSearch/` | `ToolSearchSetup` (the engine's tool search in one place: the provider's search wrapped around the model, and once the tools are in, which wait and whether `FindTool` joins), `ToolSearchTools.FindTool`, the engine's own search over the tools the running chat sends, offered only when search is on; `ToolScore` (how many of the query's words a tool has, then where: its name weighs more), `ToolWords` (a text's words, a name split at its capitals, no regex), and `FoundTools`, the names it answers |
| `ProcessRunner` (`LouisAgent.Abstractions`' `Tools/`), with the script runners (`BashRunner` takes `Agent:Scripts:BashPath`) | The one way to start processes: argument lists, no shell, timeouts, bounded output; a child that exits before reading its input is not a failure (FX23) |
| `Usage/Records/UsageScope.cs`, `UsageTags.cs` | The turn's context in an `AsyncLocal`: host, session, turn, purpose, tags (task, run, service, and a visitor's day tag, F7.1); `Activate()` for hosts that stream from an async iterator; `Add` / `Records` / `Total()` collect the turn's stored (priced) records, passing them to the outer scope (F3) |
| `Usage/Records/UsageRecord.cs`, `UsageTokens.cs`, `UsageCost.cs`, `UsagePurpose.cs` | The record, its token counts and cost, and why it was made (`turn`, `continue`, `summary`, `compaction`, `triage`, `sub_session`, `grading` for a model grader's judge, F18, and `tool` for a pack's tool calling the model it was given, F171.1); a `sub_session` roll-up carries `Requests`, the model requests it stands for (F5); every model request carries `prompt_hash` (null on a roll-up, and on a row written before the ledger recorded it) |
| `Usage/Sinks/IUsageSink.cs`, `JsonlUsageSink.cs` | Where records go: the monthly JSONL file (shared append, UTC month) |
| `Usage/Sinks/SpendTally.cs`, `SpendKey.cs`, `SpendKeyKind.cs` | The running total over the priced ledger, what is known to be spent and what counts toward a limit: a sum of each per session, run, task, visitor's day, service's day and month, day and month, seeded from the month's file |
| `Usage/Sinks/Totals/` | What the running total is made of: `RunningTotals` (the sums, by their keys), `AskingChats` (which chat asked which, and how much of a subagent's cost each was counted for before its roll-up) and `CountedChat` (the names one chat's totals go by) |
| `Usage/Reports/UsageReport.cs`, `UsageTotal.cs` | Reads a ledger back (`ReadMonth`: a day's month from the host's log folder, by the sink's own file name, empty without a folder or file), prices records written before F2, totals by any key (`WorkOf`: a fix, a triage, a session); requests weighted by a roll-up's `Requests`, so a turn that delegated says how many were really made |
| `Usage/Reports/UsageText.cs`, `Usage/Sessions/UsageSession.cs` | The usage text every host shows (F3): the line after an answer and the `/usage` summary (k/M tokens, two significant digits below $1, "price unknown" never $0); a host session's finished turns |
| `Usage/Periods/UsagePeriod.cs` | A stretch of whole UTC days, one day or a month, that says whether a record falls in it, so "today" and "this month" mean the same wherever a ledger is added up (Fowler's Range, F7.1) |
| `Usage/Reports/CacheGaps.cs`, `CacheGapGroup.cs`, `LifetimeCost.cs` | The prefix's cache lifetime from a ledger: gaps per host and model, both lifetimes replayed and priced (F4); requests that carry no marker (summaries, compaction, a tool's) and roll-ups left out |
| `Pricing/Prices/PriceTable.cs`, `ModelPrice.cs`, `TokenPrices.cs`, `LongPromptPrices.cs`, `CostCalculator.cs` | `config/prices.json` (longest-prefix match, a `long_prompt` tier) and a record's cost; no price → `null`, never 0 |
| `Pricing/Highest/HighestPrice.cs` | The most a request that ended early can have cost, from its line's `most`; never written on the record |
| `Pricing/Prices/PricingUsageSink.cs`, `PriceTableLoader.cs` | Wraps the ledger in `UsageLedger.Open`: prices each record before it's written; the table from `Agent:PricesUrl` or `Agent:PricesFile` |
| `Pricing/Rates/ExchangeRates.cs`, `Mappers/IRatesMapper.cs` and its mappers | Exchange rates in our `rates.json` format, the only one read; a mapper per provider turns its reply into it (`FrankfurterRatesMapper`, `RatesJsonMapper`), chosen by `Agent:RatesFormat` |
| `Pricing/Rates/DisplayCurrency.cs` | The currency costs are shown in, with its symbol, rate and date: `Agent:DisplayCurrency` → `Agent:HostCulture`'s region → the process's culture → as charged (F14) |

Folders split the code by concern and the namespace is the folder path (`LouisAgent.Core.Llm.Providers`);
dependencies point one way (hosts → Hosting → Agent → Llm, Delegation, Web, Skills, Usage, Pricing, Guardrails →
Config, Messages, Logging). `ArchitectureTests` holds both rules ([src/engine/LouisAgent.Core/CLAUDE.md, Project layout](../../engine/LouisAgent.Core/CLAUDE.md#project-layout)).

These are the types a host meets most:

| Type | Role |
|---|---|
| `AgentHost` | Static bootstrap, the flow: `Build`, `BuildToolHost`; the pieces are `SkillLoader.Load`, `RoleFiles.Check`, `PriceTableLoader.Load`, `ExchangeRatesLoader.Load`, `UsageLedger.Open` |
| `UsageScope` | Open one per turn in a host (`Begin(host:, session:, turn:, tags:)`); every request inside it is attributed to it |
| `AgentEngine` | `StreamPromptAsync` (its text paced when `Agent:StreamPace` is on), `ProcessPromptAsync`, `StartConversation`, `ResumeConversation` (a saved chat's prompt, today's tools), `HandleUserCommandAsync` (`/help`, with the host's own lines at its end when it passes any, `/tools`, `/skills`, `/approve`, `/reject`, `/usage` from the session records the host passes, with the chat whose tools are listed and an approval or rejection is noted for), `RecordsUsage`, `Tools` and `ToolsChanged`. Its `toolsets:` are the tool objects it registers: a session's toolsets from `AgentEngineFactory`, or another agent's own tools, such as the orchestrator's |
| `ISkillProvider` | `Documentation`, the system prompt's text |
| `ILlmClientFactory` | Builds the `IChatClient`; tests inject a fake |
| `WorkspaceBoundary` / `SensitiveFiles` | In `LouisAgent.Abstractions`, used by the file, script and dotnet tools and the API's file and git endpoints, so the same rules apply |

**Every public method on a tool class becomes a tool**, named after the method, described by its `[Description]`
attributes, and kept in name order so every request starts with the same bytes; a name twice stops the start-up.
Helpers must be `internal` or `private`.

## Configuration

Every setting is read once at start-up, from the `Agent`, `Llm` and `Limits` sections of the host's configuration,
into `AgentOptions`, `LlmSettings` and `EngineLimits`, checked as the host starts. Tools never read the environment
themselves. A program's `appsettings.json` names every setting at its default, and [Setup](../SETUP.md) and
[Models](../MODELS.md) say what each does.

| Area | Settings |
|---|---|
| The model | `Llm:Profile`, and each profile's `Provider`, `Model`, `Alias`, `Endpoint`, `ApiKey`, `WorkspaceId`, `SupportsTools`, `Thinking`, `Cache`, `CacheTtl`, `MaxRetries` and `Timeout` under `Llm:Profiles:{name}`; `Agent:LookupLlms` |
| The agent | `Agent:WorkspaceRoot`, `SkillsDirectory`, `RolesEnabled`, `StreamPace`, `HostTimeZone`, `ToolSearch`, and the script interpreters under `Agent:Scripts` |
| Asking other agents | `Agent:AgentPeers`, `PeerKeys`, `DefaultPeerApiKey`; `Limits:Delegation:MaxDepth` and `SubSessionPromptBudget` |
| Logs, usage and the audit | `Agent:LogDirectory` (its `audit/` folder holds the audit record unless `Agent:AuditDirectory` names another, and a host with no folder and no sink of its own doesn't start), `AuditDirectory`, `LogContent`, `ConsoleLog`, `UsageLedger`, `UsageInChat`; `Limits:Host:AuditLockTimeout` |
| Prices and currency | `Agent:PricesFile`, `PricesUrl`, `RatesUrl`, `RatesFormat`, `RatesFile`, `HostCulture`, `DisplayCurrency` |
| The web | `Agent:WebSearchProvider`, `GoogleSearchApiKey`, `GoogleSearchEngineId`, `TavilyApiKey`, `SearxngUrl`, `BrowserUrl`, `BrowserUserAgent`, `PageRenderer`, `WebReplay` (the default for eval sessions: off, record or replay) and `ReplayDirectory` (where the saved pages are kept: private, never served; none keeps none) |
| The limits | `Limits:Turns`, `Limits:Delegation`, `Limits:Host` and `Limits:Web`, each value in its range |

A host on the network reads its own key, `Api:ApiKey` or `Mcp:ApiKey`, and a pack its own section under `Packs`;
Rider's MCP settings are the ACP host's, under `Acp:Rider`.

## Extending it

The steps are in [Change the engine](../guides/change-the-engine.md). A tool the model asks for goes in a pack, not
core: a public method with `[Description]`s on a toolset's class, named in the toolset's guide. Only a change to how
every agent behaves belongs in core; one of core's own toolsets is a `ToolsetDefinition` in
`Agent/Toolsets/ToolsetCatalog.cs`, which names its built-in skill, in `skills/{name}/SKILL.md`.

A provider difference is a strategy behind `ILlmProvider`, with the provider's own classes in its own library, such as
`LouisAgent.Core.Anthropic`, which a host hands in through `HostServices.Providers`
([Architecture: Provider strategies](../architecture/05-building-block-view.md#provider-strategies)). Another agent on core is
[Building another agent on core](../../engine/LouisAgent.Core/CLAUDE.md#building-another-agent-on-core).

## Tests

The tests are in `src/tests/engine/LouisAgent.Core.Tests`, and [tests](tests.md) says how they're laid out. They
need no network, no model and no Docker.

## Limits and plans

A message gets at most 10 tool rounds; choosing that per route is [F10](../features/F10-route-settings.md). The
history grows without limit for now; trimming it is [F9](../features/F09-context-management.md). Estimates are
[F6](../features/F06-estimates.md), and knowing each model's window and cache minimum is
[F15](../features/F15-model-limits.md).

The browser's address check can be beaten by DNS rebinding. The check looks a name up, and then Chrome looks it up
again, so the second answer can differ from the one we checked. A Web Worker's socket isn't blocked either. One
egress proxy that looks a name up only once would close both holes; that's F42.

A host with its `Auth` off names no one, so its callers' lines say *unattributed*, and the fields the packs mark
`[ReadableInAudit]` stay readable for them, hashed only under the key made for that run, since such a host won't start
with a lasting hash key. On Windows in development the agent's children run as the person, so an audit folder outside
the workspace keeps the record from the file tools only, never from a shell command; the verifier says a Windows
writer's lines are not independent evidence. A visitor's ask of an agent the door doesn't list, or of one on another
server, is a visitor's turn with no day tag, tied to its visitor only by its `parent`. After a restart, an answer the host had saved whose line wasn't written yet is never written, so the record
shows the request with no answer, though its call never runs; and a remembered line in a chat brought back names no
one, since the saved chat doesn't keep who first answered. The chain can't find a cut end or a file written
again from the start, and the MCP server's skill documentation tool isn't recorded (part 20). A writer's claim keeps
what it asserted at open, never what the disk did, so every verdict says a line's durability is unproved beyond
that, and the folder's file system today is never taken as evidence of it. Nothing yet keeps the record under the
ceiling recovery's reading puts on it; that is F194's retention, whose checkpoint will also tell recovery where to
start reading.

With `Agent:ConsoleLog` at `warnings` and no `Agent:LogDirectory`, the lines the console leaves out are kept nowhere,
unless they go to a collector. With a folder, the run file still lacks what is logged before the host's context is
built, since the file opens only then. What an MCP server's start says is among that: its warnings are on the console
alone, and its ordinary lines nowhere. A few ordinary lines are news a person may want, and they go unseen too: that a
server which was silent answers again, that a toolset named with a `?` was left out, and the mails and the leads a host
writes to the log in place of sending them.

A command that stands alone, typed right or wrong, goes to the model when it's sent with a file. In Rider and the API
the file's text is put under the word after a blank line, and the engine cuts the first word only at a space, so what
it reads there is no command. So `/usage` with a file attached is answered by the model, and costs what an answer costs.
The page a message to the API can carry is added the same way. The file merely open in Rider's editor isn't put in the
prompt, so it changes nothing.

A single prompt from the terminal, such as `-- "/help"`, goes straight to the model too, since only a chat looks for
commands.

A command typed with two slips, such as `/skil`, is answered with where the commands are listed and no suggestion. With
words after it, such as `/aprov line-count 4c0e81fb`, it goes to the model as a message.

Totals convert at the one rate a host loaded when it started. That's fine for a single session, but a report over
months (F7) will have to convert each record at the rate of its own date.

On the round after the limit, the engine sends `tool_choice: none` (FX1). When we measured it, that didn't break
the conversation's cache, even though Anthropic's docs say a change of `tool_choice` should. If the API starts
enforcing it, each such request rewrites the conversation's cache, which is about $0.006 more per round-limited
message on Haiku 5.5.

A few smaller limits are among the [known limitations](../work-log.md#known-limitations) of December 2026: Rider MCP discovery
only logs, and Ollama's tool support is guessed from the model's name.

## Related docs

[Architecture](../architecture/README.md) · [How a turn works](../architecture/06-runtime-view.md) · [Development guide](../CLAUDE.md) ·
[Setup](../SETUP.md) · [Models](../MODELS.md)

---
[Projects](README.md) · Next: [LouisAgent.Core.Web](LouisAgent.Core.Web.md)
