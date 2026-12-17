# 4 · Tool design: what the cut taught about packs

> **Skill:** #4 in the [goal](../GOAL.md)'s map, with #11 (MCP) for the convertibility rule · **Stage:** the platform
> plan's Phase 2, CL15 *Engine, identities and packs* (2026-10-19) · **Written by** Claude, for Louis to read
> (2026-10-19) · **Next:** results as tool calls between agents (F39, Phase 6); approval per effect in the chat and
> typed drafts (F41.2, F41.3)

What this answers: what changed in how a tool reaches the model when the shops left core for a pack, why a pack has a
contract and a test instead of a convention, and what "convertible to MCP" buys before anything is converted.

![Tool design: a capability as a pack with a contract, a test that keeps every pack convertible to MCP, one job per pack, and a page tool that drives a recording](diagrams/04-tool-design.svg)

The CL15 part tells the cut as it happened. The shops pack it moved was retired later, in F50.2 (the last part
below), and its settings went with it.

## Before and after

| | Before CL15 | After CL15 |
|---|---|---|
| Where a toolset lives | One list in core, `ToolsetCatalog.All`, the shops among the coding tools | Core's toolsets in `ToolsetCatalog`; a pack's in its own project, listed through one `AgentCatalog` |
| Where a tool's settings live | `AgentOptions`, one class for everything (`SHOP_CATALOGUES` beside `PAYMO_API_KEY`) | The pack's own options class, read at the composition root; core's options know no shop |
| Who may name a tool | Any class in core; a duplicate failed when an engine was built | One catalogue, `AgentCatalog` (its `ToolNames`); a duplicate, or an engine tool's name, stops the host at start-up |
| What a tool's text may say | The `area` parameter said "when Puls gave no place" | No description names an identity; the brief is "the brief" |
| What holds the rule | A sentence in an ADR | `PackConvertibilityTests` (in Puls's host-packs tests), over every `PackKind`, through the MCP SDK's own `McpServerTool.Create` |
| The model's view | Unchanged on purpose: the same 3 shop tools, the same guide, one routing sentence moved | Proved by the Puls golden: 3 `area` texts and 1 routing line changed, nothing else |

## What a pack is, and why it has a contract

A toolset was already a seam (F5): a session names its toolsets and gets only those tools and their guides. The cut
made the seam a contract, `IAgentPack`: a name, its `ToolsetDefinition`s, its prompts, and the packs it requires by
name. Nothing in it says "shops". The engine never references a pack; the composition root does, once, and hands the
engine a catalogue. That is an extension point in the classic sense: open to a new pack, closed to a change in core.
The shops moved without touching the engine's loop, its guards or its prompt assembly, and the test that proves it is
the coding agent's golden, which lost exactly the shop tools and nothing else.

The contract has a shape beyond C#. A pack's tools take plain data and return text, a failure as text with its reason;
whatever a tool reads from the session also arrives as a parameter; no description names an identity; the guides are
prose. Each of those is what an MCP server can and can't do: a server can't throw into our loop, can't read our
session, can't know who Puls is, and can't run a `## Skill:` fence. Keeping every pack in that shape means a pack can
be served to another agent, or replaced by someone else's server, with little new code, when a real need comes. Until
then it costs a test.

## What the test can and can't see

`PackConvertibilityTests` builds each tool's function the way the engine builds it, from the tool class and never an
instance, so it needs no browser, setting or network, then wraps it in the MCP SDK's `McpServerTool` and checks the
name, the input schema and the description survive. It also checks the shapes: a return type of `string`,
`Task<string>` or `ValueTask<string>`; parameters that are plain data (strings, numbers, booleans, enums, dates,
nullables and sequences of those, our own records of those) plus a `CancellationToken`, which an async tool must take;
a name that matches `^[A-Za-z0-9_-]{1,64}\z`; no identity's name as a whole word in any description; a guide in the
pack's own prompts with no `## Skill:` line. A fake pack that breaks each rule once must produce exactly eight
problems, so the test is tested too.

It can't see behaviour: a tool that throws instead of returning text, one that reads the user's place from the session
instead of a parameter, outside data returned without its frame, output without a bound. Those are the review
checklist in [core's guide](../../engine/LouisAgent.Core/CLAUDE.md#building-an-identity-or-a-pack). The split matters: a
rule a test can hold is held by a test, and what it can't hold is written where the reviewer looks, not left implied.

## What was learned

A tool's text is part of its interface. The one thing the cut changed in what the model reads was an argument's
description that named Puls. A pack's description is read by whatever agent loads it; naming one identity there would
have made the shops Puls's forever. The test now refuses it as a whole word, case ignored, so "demonstrate" isn't
"Demo".

Settings belong to the thing they configure. `SHOP_CATALOGUES` in `AgentOptions` meant every host knew about shops. In
`ShopsOptions`, read where the pack is built, the coding agent's host has no shop setting unless it loads the pack.
The same move came for `PAYMO_API_KEY` and the DevOps keys when those became packs: the Paymo pack reads its key
from its own `PaymoOptions`.

A pack can't route itself. The shops' routing row left the coding agent's mode for the pack's guide, which loads only
where the toolset does, so the coding agent never learns the shops exist. Nothing is lost by it.
Another server's tools (F36.1) go the same way: the server's settings may name a guide, a built-in skill of ours that
loads only where its toolset does.

Shared state is the pack's, one per host. The store cache that remembered each town's store sat on the toolset
context; it is now a field of `ShopsPack`, one instance however many engines a host builds, which is what F34 wanted
and what an MCP server would have to do for itself.

Reuse before building held. The SDK's own `McpServerTool.Create` checks what a server would publish, instead of a
hand-written mirror of its rules; it is a test-only package, kept in step with the MCP server's.

## F41.1: each tool says what it does to the world (2026-11-30)

Before this, nothing in the code said whether a tool only reads or can destroy something. A person could tell
`GetStatus` from `ResetHard` by its name, but a policy that should ask before the risky call could not, and the MCP
server published every tool with no annotation, so a client read each one as MCP's worst case. F41 is about asking a
person before a risky call, and that needs each tool to say what it does first. So F41.1 gave every tool a declaration.

The vocabulary is MCP's own four hints, Louis's pick: read-only, destructive, idempotent and open-world. Each is a
property of `[ToolEffect]` on the tool's method, with MCP's defaults, so a tool that says nothing is treated as
destructive and open-world, the riskier reading. The engine reads the attribute once, when it makes the tool's
function, and leaves a `ToolEffect` record on the function under a key named for the type. Every later reader, the
MCP server today and the approval policy in F41.2, asks the function. Nobody looks at the attribute again. That is
the descriptor pattern: discovery reads metadata once and attaches it, so the readers can't disagree about what a
tool is. A rule test then holds that every tool of every pack declares one, and a test in core holds core's own.

The work was the classification. There are 104 tools: 95 across the packs, 8 of core's, and the MCP server's own
one. Louis's warning set the bar: "I would not let the migration become an exercise in decorating 104 methods just
to satisfy a test." So each one was read in its code, and each pack's design doc says why each is declared as it is.
His rule for processes decided the hardest group: a tool that starts a process counts as destructive and open-world,
whatever command it means to run, since a process can do more than its description says. That made every shell tool
and every .NET build destructive. It also caught four info probes, `DotNetSdkInfo`, `BashInfo`, `PowerShellInfo` and
`PythonInfo`, which run one fixed command that the model can't change. That is the cost of a rule that fails safe: a
policy built on it will ask before an SDK version check. The other judgements were about idempotence. A whole-file
write is idempotent, since writing the same content twice leaves the same file; an append is not.

The review found the judgement I got wrong, and it is the lesson of the feature. I had declared most git tools
closed-world, since git works on the repository on this machine. But git runs the repository's hooks, code the
workspace holds and the model could have written: a commit runs `pre-commit`, a switch runs `post-checkout`, and
anything that writes the index runs `post-index-change`. A test in a scratch repository showed even a plain
`git status` firing that last one after a file changed, and `git --no-optional-locks status` firing none. So, on
Louis's pick, every git write is now destructive and open-world, and the git runner takes no optional lock, so the
reads fire no hook and stay plain reads; ADR 0028's process rule now names code the model or the workspace chooses,
not only a process. A tool that looks local is only local if nothing it starts can run someone else's code.

That still wasn't the whole of it, and a second review after the merge said so. Hooks are only one way git runs
code: its configuration and `.gitattributes` can also name a filesystem monitor, a clean filter, an external diff
driver and a textconv, and a plain status or diff ran them. So FX297 made the reads turn every one of them off, and a
test plants each route and calls each read. My test had checked the one route I knew of; the next one should plant
every route the tool's own docs name.

And the next review proved the point again. FX297 read attributes from git's empty tree, which replaces only the
working tree's `.gitattributes`: `.git/info/attributes` and the file `core.attributesFile` names still sent a file
through a planted filter. The lasting fix looked one level down. An attribute only names a driver, and the program
always comes from five configuration key families, so FX299 blanks every one of them before a read, whichever source
names the driver, and drops the empty tree, which also gives the repository its line-ending rules back. A safety
rule holds best at the point every route passes through, not at each route.

The check that mattered was from outside. The coding demo's MCP server, run over stdio with `initialize` and
`tools/list` piped in, published 87 tools. Every one carried its four annotations, as declared, except the server's
own `get_skill_documentation`, which no `[ToolEffect]` could reach. It got its four hints on its `[McpServerTool]`,
and a test now holds them.

What didn't go to plan was the counting. The plan said 21 tools for the files pack and 21 for .NET and the shell, and
the code had 16 and 17, so the plan's numbers came from a guess and should have come from a count. No package was
added and nothing the model reads changed, so no golden file moved and no eval ran.

Concept: *4 Tool design* in the [goal](../GOAL.md): a tool says what it does where it is written, in a vocabulary
other programs read too; a default fails safe, so what was never said gets more care; and a classification is only
worth what its reasoning is, so the reasoning is written down beside it.

## F97.3: a chat finds a tool when it needs it (2026-11-27)

The coding agent sent all its tools, close to a hundred of them and about 17,000 tokens of definitions, with every
request, and Anthropic writes that a model picks the right tool less well once it has more than thirty to fifty. So
the question was how a chat can keep most of its tools out of sight without breaking the one thing FX4 protects, a
chat's fixed tool list. Anthropic's answer fits exactly: every tool is still sent, but one marked `defer_loading`
stays out of the model's context, and out of the cached prefix, until a search loads it.

The research came first, at Louis's word, and settled three choices. Anthropic runs a search of its own, but the C#
SDK's adapter drops its blocks from the next request, so we use the custom search it documents: our own `FindTool`,
answering with `tool_reference` blocks, through a provider strategy, so OpenAI and Ollama send every tool as before.
Each toolset's built-in skill names the few tools it keeps in sight (`metadata.loaded`), since the author of a
toolset knows which of its tools are everyday ones, and the names were picked from the tool calls of every eval run
kept here. And `TOOL_SEARCH` is `auto` by default, as Claude Code's own setting is, on only past ten tools that could
wait, so the guide, whose toolsets keep nearly everything in sight, sends what it always did.

A paid proof came before any of it, since no page said what deferred tools do to thinking and the cache: on Haiku 5.5
with thinking on, the model called our search, then the tool it found, and the next message read the cache. Then the
coding agent got its first eval, eight jobs that each need one tool, measured before and after. With search on, each
request's prompt fell from about 42,100 tokens to about 26,100, 38% less, in 18 requests instead of 23, for $0.020
against $0.021; the tools chosen were the same. The surprise was that the agent never needed `FindTool` in the eval:
it called the waiting tools it wanted by their names, which the API accepted, though no page says it will. In a full
chat it did search once, for a blame it couldn't see, and called the tool it found.

What didn't work, twice, was the eval itself, and that is its own lesson. Its first "read a file" asked about a CSV,
and the agent rightly used `ReadTable`. Its "list the projects" asked about one folder, and `DotNetListProjects` takes
no folder, so the agent rightly used `FindFiles`. Both facts were the eval's mistakes, not the agent's. And one wrong
turn was mine: I read a recording's system prompt as text, though it is kept as a hash, concluded the dotnet guide
wasn't in the prompt, and offered a fix on that, until the replay itself said the prompt had changed. The tool search
added no package: a plain word score in our code, no regex.

What it cost, in all: about $0.13 of live runs, the proof, the coding eval's befores and afters, and the walk-through.
It also closes F38, tool search "when a measured need comes", since the need is now measured.

Concept: *4 Tool design* in the [goal](../GOAL.md): a tool is found by its name and its words, so the fewer a model
has to read, the easier the right one is to pick; and an eval's fact has to name the tool the job really needs.

## F169.2: a heading's rank is markup first, and its size second (2026-11-21)

**What it was.** The design review found that a docs page of the framework's site shouts: every heading was 74 on a
desktop, so a page's top, its sections and the parts inside a section all looked alike. The obvious fix is a
stylesheet that makes some headings smaller. But which ones? The Overview drew its five families each as a band
with an h2 of its own, so in the markup they were sections, the same rank as "Every project, in its family." above
them. A size rule had nothing to tell them apart by.

**What was built.** The rank went into the markup first. A band can now say it is a part of a section, and its title
then draws an h3 where it drew an h2. The title already asked its band one question, whether it heads the page,
which gives the page's one h1; this is a second question in the same place. Only then do the sizes follow, in the
docs layout's own sheet: 74, 40 and 28 on a desktop, and 40, 32 and 24 on a phone. A screen reader now hears one
section with five parts under it where it heard six sections, and a search engine reads the same outline.

That is the same rule this write-up keeps for a model. A model reads a tool's typed result, not how the result
looks on a screen, so what a result means is said in its shape. A screen reader and a search engine read a page's
headings the same way, by rank and not by size. So the meaning is said where they read it, and the look only
follows.

**The trade-offs.** A band already held other h3s, a tile's, a panel's, a card's, so the part's title carries a class
of the framework's, and the rules name that class rather than every h3 in a band. The plan said to add that class
inside the base heading rule's `:is(h1, h2)`. That would have raised the rule's weight, since `:is()` weighs as much
as its heaviest argument, and a site's own heading rule could then have lost. So the class stands beside the two
in the selector, and louis-agent.dev's 114 headings were measured before and after, at 1920 and at 390 wide: every
size, line height and letter spacing the same. The sizes live in the docs layout's sheet, not the base rule, so a
page of slides keeps its one size.

The rest of the child was the same idea applied to looks: a corner and a step's number became names a theme sets,
so flat draws a step as a squared label and glass keeps its circle, and no component names a theme. Each change was
measured on the nine running pages: heading sizes, every corner on a page (only Orbi's panel changed, 14 to 18), and
where each block ends.

**What didn't go well.** At 390 wide two pages still scroll sideways, Getting started and Build your own, because a
long word of code in a step doesn't wrap. That was known, and it is F169.5's to fix, but the plan's measure for this
step asked for no sideways scroll, so it is not met here. A first look at the step's number read wrong: the running
site had already picked up the new rule from a test build, but not the theme's new names. A measure taken from a
running site needs that site rebuilt and restarted, or it measures half of a change. Nothing was spent: no model
call.

## F160: the guide's page tool becomes the remote control of a recording (2026-11-17)

**What it was.** A showroom demo played a business's recorded conversation the moment its page opened. Louis wanted
the opposite: "do not make it autoplay, give the ability to our agent to guide him through the experience". The
guide in the site's bar should explain the screen, start and stop the recording, and at the end bring the visitor
into a live chat with the business's own agent.

**What was built.** No new tool. The guide already had `ShowPage`, which takes an address on the site and lights that
place, and the page already hears every tool call the guide makes. So the recorded conversation became a place on
the page, with an address for each turn: `/guesthouse-demo/the-conversation` is turn one, `/the-conversation/2` the
next. Showing a turn plays it and stops after it. The guide's view of the page names each turn by its question, so
the model can pick one the way it picks any section. The prompts tell it the walk: say what to watch for, then
show the turn, one turn an answer, and after the last ask whether they want to try it, then call `AskAgent`.

**Why not a new tool.** A `PlayTurn` tool would have been a second way to point at the same thing, one more tool
description in every request, and one more thing the model can get wrong. Giving the turns addresses made them
look like every other place on the site. That reuses what the model already does well, and it keeps the page in
charge of what a "show" means. The bar hands the place to the page through the same small Observer that carries an
ask to a business's window, so the bar and the demo still know nothing of each other.

**What it cost.** The site's address rule reads `/the-demo/1` as `/the-demo`, a paged section's first page being
the section itself. So the first plan, where the turns hung off the demo, made turn one and the whole demo the same
place, and the guide couldn't light the website without starting the talk. Louis's pick, of three, was to give the
conversation a place of its own inside the demo. A smaller cost is timing: a turn asked for while the guide is still
talking waits until the guide is done, so the visitor reads the line about what to watch before it plays. Waiting
before the window is cleared, not after, keeps the window from going blank in between.

**What isn't measured yet.** How well the model keeps to a turn-by-turn walk can only be seen on the live site,
since a local run never sends the guide a question. One live walk of `/guesthouse-demo` after the deploy will show
it.

## F128.2: a pack names no owner, and a session names its tools (2026-11-10)

**What it was.** Three made-up businesses' agents (a restaurant, a law practice, a doctor's practice) for the site's
demos, each passing a booking on to its owner. The leads pack already did that, but its texts said "Tells Louis that
this person wants a website with an agent" and "Sent to Louis". A tool that names one site's owner and one site's
offer can't serve a second site. Made neutral ("tells the owner what this person wants"), the same tool now sends
Louis a lead and a practice a booking request, and the guide's voice says who the owner is.

**What the recording run taught.** It took three runs, and none of the first two sent anything. First the host asked
for its key: `AGENT_AUTH=off` only lets a host start without one, and a key that is set is always asked for. Then
every agent called `SendLead` and got "not found": a session opens with the toolsets its request names, not the
packs its identity lists, so the voice described a tool the session didn't have. The agents told the customer so,
plainly, rather than pretend it went, which is what the voice asks. Neither failure sent a mail, the first stopping at
the key and the second before the tool, but the second was a run with mail on: a dry run first, with the side effect
switched off, would have shown it for free.

**What I can now explain.** Why a pack's texts are part of its contract and must not name a site; why an
identity's pack list and a session's toolsets are different things; why a dry run with the side effect switched off
comes before the run that sends.

## F50.2: one job per pack, and the numbers in code (2026-11-04)

The shops pack read Checkers' catalogue, which only a retailer's yes would let us ship, and none came. It became two
packs ([ADR 0069](https://github.com/bosbevk/puls/blob/main/docs/adr/0069-shop-prices-are-stats-sa-estimates.md)): `where-to-buy` (`FindBranches`, the nearest
branches on OpenStreetMap) and `shop-prices` (`EstimatePrices`, a list from Stats SA's average prices).

| | The shops pack | After F50.2 |
|---|---|---|
| The cook's price tools | 3 (`FindProducts`, `SearchSpecials`, `SearchPromotions`), off for the cook since F18 step 5.7 | 1, `EstimatePrices`, on |
| Where a price came from | A shop's site we may not read, so none: every price was the model's guess | Stats SA's monthly averages, per province, credited |
| Who adds the total | The model | Code: the total is always the sum of its rows (a test holds it) |
| The branch | The model reading the map's search page | `FindBranches`: three branches, each "in the town's municipality" or not |
| Kept where | Code and a browser | MongoDB, one document per source and month, seeded from the shipped files |

One job per pack. Prices without branches (a rent estimate) and branches without prices (a pharmacy) are both real
asks, so the two never share a toolset. The pattern is Single Responsibility at the level of a toolset: a specialist
loads what it needs and its prompt only reads about that.

Give the model numbers, not arithmetic. A model adding twelve rand amounts gets one wrong now and then, and
differently each run. `EstimatePrices` returns each row, the total and the price per person already done; the prompt
says "copy them exactly". This is the same move as F33's table (*a page's own data before its text*,
[ADR 0067](../adr/0067-a-pages-own-data-before-its-text.md)), one step further: the tool does the work, the model
writes the sentence.

Unknown stays unknown. A line the table can't match is `?` and is left out of the total, listed under it, so the total
never looks complete when it isn't.

A licence is part of the tool's text. Stats SA asks for credit, and OpenStreetMap's ODbL too, so both tools hand the
model the exact credit line to copy, and the cook's prompt puts it under the table.

A store with a fallback. The tool reads MongoDB at most once an hour (Cache-Aside) and falls back to the shipped
tables when the store is down, so a price is always there; the store is the record and the files only seed it.

Not measured live at the time. The cook eval moved to version 14 (new toolsets), and its first run waited for Louis's
go, since it costs money; the eval has moved on since, and is at version 20 today. The golden shows what the model now reads: the three Checkers tools gone, `FindBranches` and `EstimatePrices`
in.

Data a pack publishes is not a tool. Louis wanted the prices served by the API, open, "free to use". The API may not
know a pack (ADR 0027), so core got a third thing a pack can give besides toolsets and prompts: a read-only feed
(`IDataFeed`: a name, a description, its JSON). The API serves every feed at `/v1/feeds/{name}` without knowing whose
it is, and the pack writes its own JSON. This is the Plugin pattern (Fowler), the same seam the toolsets use, and it
mirrors MCP, which also splits a server into *tools* the model calls and *resources* anyone reads
([ADR 0070](../adr/0070-packs-publish-data-feeds.md)). The feed reads through the tool's cache, so the tool and the
feed always show the same month.

---
[Learning write-ups](README.md) · [Goal](../GOAL.md) · [Plan](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/plans/CL15-engine-identities-packs.md) ·
[ADR 0027](../adr/0027-engine-identities-and-packs.md) · [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md)
