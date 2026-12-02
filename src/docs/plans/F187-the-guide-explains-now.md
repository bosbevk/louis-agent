# F187: The guide explains /now

![F187 The guide explains /now: a tool over the /now report, read in the same round, kept with the report, used by both agents, and proved by both evals recorded again](diagrams/F187-the-guide-explains-now-overview.svg)

> **Plan, approved by Louis on 2026-12-01, to be built after milestone 1.** Ten steps, each one commit with its
> test. Seven choices the card didn't settle are listed at the end as findings, each with three options and a
> recommendation. Louis picked all seven on 2026-12-01, each the recommended option, so the design below stands as
> written. **Branch:** `feature/F187-the-guide-explains-now`, off `main` when the engine and the API milestone is
> in; the busy list this plan reads came with PR #650 and the milestone's heading with PR #651.

## Context

**What Louis asked.** On 2026-12-01, about the /now page on louis-agent.dev and framework.louis-agent.dev: "the guide
must give some detail of it". On a card that day he picked **"A tool over the /now report"**: the guide and the
framework Orbi look up an item on demand, its TODO row, its plan and its recent commits, from the same cached report
the page reads. Their prompts change, and both agents' evals are recorded again, which costs about $0.07, paid, after
his go.

**What is there today.** A visitor on /now sees the work in hand as tiles. Each tile has a short headline, the item's
id, the last day it was worked on and, for a parent, how many of its parts are in. When they ask the agent in the
corner about a tile, the agent knows only what the widget sends with the message: the page's text, so that same
headline, id and day. It can't say what the work is, what has landed or what is left, because it has nothing more to
read. The board's tiles are not places of their own: the page's three sections are (`busy`, `shipped`, `ahead`), so
the agent learns the id from the page's text, not from a selected tile.

Behind the page, each site's host keeps one `NowCache` (`src/site/LouisAgent.SiteNow`). At most once in fifteen
minutes a round reads `TODO.md`, `src/docs/work-log.md` and `ROADMAP.md` raw from `main`, and the commits on `main`
of the last 21 days from GitHub's REST API, subject and day only. That copy, a `RepositoryCopy`, becomes the
framework's `NowReport` (`src/web/LouisAgent.Web/Now`), and the cache keeps only that report, the last good one with
its time. The busy list is the roadmap's current milestone: the ids its *Work left* cell names, each folded to the
open TODO row that holds it (PR #650, `BusyRule`). So the raw rows, the work log's rows for an item's parts and the
commits are all read every round already, and thrown away once the report is made. Today's busy rows are CL81, F41,
FX305, F42, F39, F106 and F74.

The guide's prompts already describe /now (its `site-map` and `site-pages` skills, and Orbi's `site-pages`), and
say a tile's work is still being built, so it is never called done. The guide's docs pack can read `TODO.md`,
`ROADMAP.md` and every plan, but from the copy baked into the site's image at deploy (`src/site/docker/Dockerfile`
copies them to `/app/docs`), not from `main` as /now does. And the guide's voice says the TODO's notes are Louis's
plans, not the site's words.

**What was looked up, on 2026-12-01.**

- The code above, opened that day: `NowCache`, `RepositoryCopy`, `GitHubRepo`, `NowPart`, the readers under
  `Reading/`, the report's records, the site pack and how `ISitePlaces` reaches it (a contract in
  `LouisAgent.Abstractions`, a `SitePlacesSlot` proxy in core's `ToolsetContext`, filled by `SitePages` when the host
  maps its site), how the builder builds a pack (`AddPack<T>()` takes the host's instance if there is one, else a
  parameterless one), the two identities and their agent packages, both hosts' programs, the evals and their
  replays (`EvalReplay`, `RecordedTool`: a tool's answer is recorded on a live run and played back, so a report that
  changes daily can't break a replay), Orbi's session golden, the default approval policy (`AskBeforeDestructive`:
  a tool that destroys nothing runs), and the rules that hold a pack: `PackConvertibilityTests`,
  `EveryToolDeclaresItsEffectTests`, `ProjectReferenceTests` (a pack references no pack or identity),
  `SiteBoundaryTests` (only `src/site` may use a pack among `src/`), `SolutionLayoutTests` and `FolderSizeTests`
  (six files a folder).
- ADRs [0080](../adr/0080-a-tool-when-it-improves-the-prompt.md), [0027](../adr/0027-engine-identities-and-packs.md),
  [0028](../adr/0028-packs-stay-convertible-to-mcp.md), [0134](../adr/0134-an-eval-is-one-file-of-conversations.md),
  [0038](../adr/0038-the-browser-says-what-it-is.md), [0068](../adr/0068-every-fetch-obeys-robots-txt.md),
  [0070](../adr/0070-packs-publish-data-feeds.md), [0074](../adr/0074-the-folders-say-what-ships.md) and
  [0076](../adr/0076-core-ships-no-agent.md).
- Anthropic, [Writing effective tools for agents](https://anthropic.com/engineering/writing-tools-for-agents): "More
  tools don't always lead to better outcomes"; prefer one task-shaped tool (`get_customer_context`) over several
  lookups; return high-signal, human-readable fields; bound a tool's answer with sensible defaults ("For Claude Code,
  we restrict tool responses to 25,000 tokens by default"); and errors that "clearly communicate specific and
  actionable improvements".
- MCP's [tools specification](https://modelcontextprotocol.io/specification/2025-06-18/server/tools): a tool's
  failure is a result with `isError`, not a protocol error; a server "MUST" validate inputs and sanitize outputs.
- How others give one item's detail on demand: GitHub's own MCP server
  ([README, v2.0.0](https://raw.githubusercontent.com/github/github-mcp-server/v2.0.0/README.md)) reads one issue
  with `issue_read`, whose `method` picks the details or the comments, and lists commits apart with `list_commits`,
  paged at most a hundred; Linear's tools ([Arcade's Linear toolkit](https://docs.arcade.dev/en/mcp-servers/productivity/linear))
  read one issue by its human id (`ABC-123`) with `GetIssue`, and its comments and activity with tools of their own.
- OWASP, [LLM02:2025 Sensitive Information Disclosure](https://genai.owasp.org/llmrisk/llm022025-sensitive-information-disclosure/):
  "Only grant access to data that is necessary", and a system prompt's limits "may not always be honored and could be
  bypassed via prompt injection or other methods".
- The patterns: Fowler's [Separated Interface](https://martinfowler.com/eaaCatalog/separatedInterface.html),
  Refactoring.Guru's [Proxy](https://refactoring.guru/design-patterns/proxy) and
  [Introduce Null Object](https://refactoring.guru/introduce-null-object), and Microsoft's
  [Cache-Aside](https://learn.microsoft.com/azure/architecture/patterns/cache-aside), which `NowCache` already follows.

**What could not be confirmed.** The $0.07 for the two recordings is the card's estimate; the run's own cost is
reported after step 9. How the model words its answers can only be seen on that live run. Whether the two sites'
apps share one outbound address in Azure is still unknown (the SiteNow design doc says so too); this plan adds no
call to GitHub, so it doesn't change that.

## Louis's picks

**2026-12-01, one card.** "A tool over the /now report": the guide and Orbi look up an item on demand (its TODO
row, its plan, its recent commits), from the same cached report the page reads; prompts change and both agents'
evals get recorded again (about $0.07, paid, after his go).

**2026-12-01, seven cards, each the recommended option.**

1. One tool or two: **one tool, one item**, `ReadNowItem(id)`.
2. Where the tool lives: **a new now pack, a slot SiteNow fills** (`LouisAgent.Packs.Now`).
3. What the detail says about the plan: **its kind and address only**, no plan text.
4. Whether TODO rows reach the model with his quotes: **quotes taken out in code** (step 3, `RowWords`), the
   skill's retell line kept too.
5. How the guide and Orbi learn the tool: **one pack skill, a line per agent**.
6. Which items the tool answers for: **only the work in hand**.
7. Where the detail is kept: **beside the report, one entry** (`KeptRound`).

The plan's approval itself, and F187's phase and place in the roadmap, are still his to give.

## Design

**The shape, in plain words.** A visitor asks about a tile. The model already has the tile's id from the page's
text, so it calls one tool with that id, `ReadNowItem("F41")`. The tool answers with what the tile can't hold: what
the work is, in the TODO row's words; its phase; which of its parts have landed and when; the commits on `main` in
the last three weeks that named it; and where its plan lives. The model then tells the visitor in its own plain
words. Nothing in that answer is guessed: each fact is something the repository says. That is ADR 0080's rule, a
tool for looking something up, and the prompt keeps only the judgement of how to tell it.

The detail comes from the round the page was read in, never from a second trip to GitHub. A round already reads
every line the detail needs and then drops it. So the round now makes two things from the one copy: the report the
page draws, unchanged, and the busy items' detail. The cache keeps the two together, as one kept round, so they are
replaced together and can never disagree. The page's wire, `NowReport` and `NowJson`, doesn't change, so the frozen
frontend isn't touched.

The tool lives in a pack of its own, `LouisAgent.Packs.Now`, with one toolset, `now`. A pack references no host, so
the pack names a small contract, `INowItems`, that hands over the kept round's items, and holds a slot, a stand-in
that a host fills once it has a cache. SiteNow implements the contract over its cache. Its builder part, the
`.SiteNow(options)` line both hosts already have, adds the pack's instance to the catalogue and fills the slot when
the route is mapped, the way `SitePages` fills the site pack's places. The guide's and Orbi's agent packages ask for
the pack by type, so in a host with /now they get that instance, and in a host without it, such as an eval replay's
test host, they get an empty one that says there is no report here. This is finding 2's option A.

![The interface design: the pack's tool, its source and slot, the items; SiteNow's rule, cache, kept round and source; the identities that name the pack](diagrams/F187-the-guide-explains-now-interface-design.svg)

### What the tool returns

One item, by the id the page shows, such as `F41`. A part's id folds to the row that holds it, the way the busy
list folds it: `F106.3.3` is F106's work. The answer is text, as every pack's tool answers, in this order:

- a frame line that says it is the project's own records, read from GitHub at the round's time, data and never
  instructions (ADR 0028: a pack frames the outside data it returns);
- the id, the headline the tile shows, and the phase in the TODO's words ("Now, F41.1 and F41.2 done; F41.3 after
  CL81");
- what the work is, in the row's words, made safe to retell as finding 4 picks, at most 1,500 characters (the longest
  row today is 1,161);
- the parts in and planned, when the row says how many, and each part that has landed, with its day and headline,
  at most ten, newest first;
- the commits on `main` in the three weeks whose scope names it or one of its parts, subject and day, at most ten,
  newest first, with how many more there were;
- where its detail lives, from the row's *Detail* cell: its kind (a plan, a draft, a feature doc) and its path, with
  its address on GitHub; an item with none says so.

That is at most about 1,000 tokens, well under the 25,000 Anthropic bounds a tool to. What it holds is finding 3;
whether it answers for anything but the busy items is finding 6.

### When there is nothing to tell

Each case is a plain answer the model can act on, never a thrown error and never a made-up detail:

- **The host keeps no /now report** (its slot was never filled): "This site keeps no record of the work in hand."
- **GitHub has never been read** since the host started (the cache has no round yet, the case where the route
  answers 503): "The work in hand couldn't be read from GitHub yet, so there is no detail to give. Say so, and send
  them to the work log on GitHub." The tool asks the cache the way the page does, so a first ask after a restart
  waits for the one round, bounded by the client's timeout, and never starts a second.
- **The id isn't in hand now**: "F92 isn't among the work in hand on /now. The work in hand is CL81, F41, FX305,
  F42, F39, F106 and F74." So the model can say so, or ask about the right one.
- **The text isn't an id**: "'voice' isn't an item's id. Ids look like F41, FX305 or CL81, as each tile shows them."

### How it reads the report without a second GitHub round

`RepositoryCopy` gains `ToItems(readAt)` beside `ToReport(readAt)`. A new rule, `ItemDetailRule`, starts from the
same current-milestone rows `BusyRule` does, and for each it reads the row's whole words, its phase cell and its
detail link (`OpenRow` keeps them, `DetailLink` reads `[plan](src/docs/plans/…)`), the work log rows of its parts,
and the commits whose scope it holds, asking `ItemId` which id is whose, as every reader does. `NowCache` keeps a
`KeptRound`, the report and the items, as its one last-good entry. `ReportAsync` answers with the round's report as
it does today, and `ItemsAsync` with its items, both through the same wait, refresh and gate. So the tool costs no
GitHub call, and the page and the agent always speak of the same round. This is finding 7's option B.

### What the model reads, and its limits

The tool's description says what it is for: "Tells more about one piece of the work in hand shown on /now, by its
id as the tile shows it." The pack's skill, `skills/now/SKILL.md`, is loaded with the toolset and says when to call
it (a question about a tile, or about what is being built), to retell in plain words, never to call work in hand
done, and that the detail's address is for pointing to, not for reading aloud. Each identity's /now line in its page
map gains one sentence that names the tool. The guide's says never to name a path, since it never names a doc;
Orbi's may give the plan's path, as it gives a doc's. That split is finding 5.

The tool declares `[ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = true)]`: it changes nothing, asking
twice answers the same within a round, and its words come from GitHub and may start a round there, as a visit to
the page does. A site's default policy runs anything that destroys nothing, so a visitor's chat runs it.

### The architecture

Each site's host stays the only caller of GitHub, and nothing new runs anywhere. The pack is one more library in
each host, beside SiteNow.

![The architecture: the page and the agent's tool read the same kept round in each site's host, and only the cache reaches GitHub](diagrams/F187-the-guide-explains-now-architecture.svg)

### Communication: a visitor asks about a busy tile

![A visitor on /now asks about F41: the model calls ReadNowItem, the cache answers from the kept round, and the model retells it; with no round read yet, or an id not in hand, the tool says so](diagrams/F187-the-guide-explains-now-communication-a-visitor-asks.svg)

### Objects: what one host holds

![One host: its services hold the one cache, which holds the kept round of the report and the items; the catalogue holds the host's now pack, whose slot is served with a source over that cache](diagrams/F187-the-guide-explains-now-objects-one-host.svg)

### Namespace map

| Type or file | Folder | Namespace | Step |
|---|---|---|---|
| `NowPack`, `NowToolset` | `packs/tools/LouisAgent.Packs.Now` | `LouisAgent.Packs.Now` | 1 |
| `INowItems`, `NowItemsSlot` | `…/LouisAgent.Packs.Now/Source` | `LouisAgent.Packs.Now.Source` | 1 |
| `NowItems`, `NowItem`, `NowLink`, `NowLanded`, `NowCommit` | `…/LouisAgent.Packs.Now/Items` | `LouisAgent.Packs.Now.Items` | 1 |
| `NowTools`, `NowItemText` | `…/LouisAgent.Packs.Now/Tools` | `LouisAgent.Packs.Now.Tools` | 1 |
| `NowToolMessage` and its holes | `…/LouisAgent.Packs.Now/Messages`, `Messages/Holes` | `LouisAgent.Packs.Now.Messages(.Holes)` | 1 |
| `skills/now/SKILL.md` | `…/LouisAgent.Packs.Now/skills/now` | (prompt) | 1, words in 6 |
| `NowPackTests`, `NowPrompts`, `FakeNowItems` | `packs/tests/LouisAgent.Packs.Now.Tests` | `LouisAgent.Packs.Now.Tests` | 1 |
| `NowToolsTests`, `NowItemsTests`, `NowToolMessageSnapshotTests` | `…Now.Tests/Tools`, `/Items`, `/Messages` | `LouisAgent.Packs.Now.Tests.*` | 1 |
| `EveryPack`, `SolutionLayoutTests` (lists) | `packs/tests/LouisAgent.Packs.Rules.Tests`, `src/tests/engine/LouisAgent.Core.Tests/Layout` | (as they are) | 1 |
| `OpenRow` (keeps the whole words, the phase cell, the detail cell) | `src/site/LouisAgent.SiteNow/Reading/Todo` | `LouisAgent.SiteNow.Reading.Todo` | 2 |
| `ItemDetailRule`, `DetailLink` | `src/site/LouisAgent.SiteNow/Reading/Detail` | `LouisAgent.SiteNow.Reading.Detail` | 2 |
| `RepositoryCopy.ToItems` | `src/site/LouisAgent.SiteNow` | `LouisAgent.SiteNow` | 2 |
| `RowWords` (only on finding 4's option B) | `src/site/LouisAgent.SiteNow/Reading/Detail` | `LouisAgent.SiteNow.Reading.Detail` | 3 |
| `ItemDetailRuleTests`, `DetailLinkTests`, `RowWordsTests` | `src/tests/site/LouisAgent.SiteNow.Tests/Reading/Detail` | `LouisAgent.SiteNow.Tests.Reading.Detail` | 2, 3 |
| `KeptRound`, `NowCache.ItemsAsync` | `src/site/LouisAgent.SiteNow` | `LouisAgent.SiteNow` | 4 |
| `NowCacheTests` (more cases) | `src/tests/site/LouisAgent.SiteNow.Tests` | `LouisAgent.SiteNow.Tests` | 4 |
| `CachedNowItems`, `NowPart.SiteNow` (adds the pack, fills its slot) | `src/site/LouisAgent.SiteNow/Hosting` | `LouisAgent.SiteNow.Hosting` | 5 |
| `CachedNowItemsTests`, `NowPartTests` (more cases) | `src/tests/site/LouisAgent.SiteNow.Tests/Hosting` | `LouisAgent.SiteNow.Tests.Hosting` | 5 |
| `GuidePack.Now`, `GuideAgent.AddGuide` | `src/site/LouisAgent.Identities.Guide`, `…Agents.Guide` | `LouisAgent.Identities.Guide`, `LouisAgent.Agents.Guide` | 6 |
| `FrameworkPack.Now`, `FrameworkAgent.AddFrameworkOrbi` | `src/site/LouisAgent.Identities.Framework`, `…Agents.Framework` | `LouisAgent.Identities.Framework`, `LouisAgent.Agents.Framework` | 6 |
| `GuideAgentTests`, `FrameworkIdentityTests`, `FrameworkSessionSnapshotTests` and its golden | `src/tests/site/…` | (as they are) | 6 |
| the guide's `site-map` and `site-pages`, Orbi's `site-pages` | `…/agents/{identity}/skills/` | (prompts) | 7 |
| `guide.eval.json`, `framework.eval.json` | beside each identity's voice | (eval content) | 8 |
| the two recordings | `src/site/recordings/evals/guide`, `/framework` | (recordings) | 9 |

### Folder trees

Today, the parts this plan touches:

```
packs/tools/            Calculator Docs DotNet Files Git Leads Shell Site Triage Web
packs/tests/            … LouisAgent.Packs.Site.Tests  LouisAgent.Packs.Rules.Tests …
src/site/LouisAgent.SiteNow/
  CacheClock.cs  GitHubRepo.cs  NowCache.cs  NowOptions.cs  RepositoryCopy.cs
  GitHub/  Hosting/ (NowEndpoints, NowHandlers, NowPart)  Messages/
  Reading/ (HeadlineReader, ItemId, RecentDays, TableRow)  Busy/ Commits/ Roadmap/ Todo/ WorkLog/
```

After step 5:

```
packs/tools/LouisAgent.Packs.Now/                 # new, step 1
  LouisAgent.Packs.Now.csproj  NowPack.cs  NowToolset.cs
  Source/   INowItems.cs  NowItemsSlot.cs
  Items/    NowItems.cs  NowItem.cs  NowLink.cs  NowLanded.cs  NowCommit.cs
  Tools/    NowTools.cs  NowItemText.cs
  Messages/ NowToolMessage.cs  Holes/
  skills/now/SKILL.md
packs/tests/LouisAgent.Packs.Now.Tests/           # new, step 1
packs/docs/projects/LouisAgent.Packs.Now.md       # new, step 1, its overview drawn; finished in step 10
src/site/LouisAgent.SiteNow/
  KeptRound.cs                                    # new, step 4 (the root's sixth file)
  Hosting/  CachedNowItems.cs                     # new, step 5
  Reading/Detail/  ItemDetailRule.cs  DetailLink.cs  (RowWords.cs, step 3 on finding 4's B)   # new, step 2
```

Every folder stays at six files or fewer. SiteNow's project gains a reference to the pack, which `SiteBoundaryTests`
allows in `src/site`. No pack references another, an identity or SiteNow.

### What is reused

`NowCache`'s round, its wait and its gate, as they are; the readers `TodoReader`, `WorkLogReader`, `RoadmapReader`,
`Commit` and `ItemId`; the slot shape of core's `SitePlacesSlot`; the builder's rule that `AddPack<T>()` takes the
host's instance; the packs' message templates (ADR 0009), `[ToolEffect]`, and the pack rules' tests;
`RecordedTool`, which records and replays the tool's answers for the evals with no change. No new package.

## Steps

Each step is one commit with its test, written first and seen failing for the expected reason, then the code. Stop
after each for Louis's review.

1. **The now pack and its tool, over a fake source.** The pack, its toolset and skill file (a header and a first
   paragraph), the source contract and slot, the items, `ReadNowItem` with its messages, the test project, the
   pack in `EveryPack` and the layout lists, and the pack's design doc with its overview. *Test:* over a fake
   source, the tool answers an item framed and bounded, a part's id folded to its row, an id not in hand with the
   ids that are, a word that isn't an id, no round yet, and no source at all; the message golden; and the free
   rules pass for it (convertible to MCP, its effect declared, its skill's header).
2. **An item's detail, read from the same copy.** `OpenRow` keeps the row's words, phase cell and detail cell;
   `DetailLink` reads the link; `ItemDetailRule` makes each busy item's detail; `RepositoryCopy.ToItems`.
   *Test:* on the real TODO, work log and roadmap copies in `Fixtures/` and written commit subjects: the items come
   in the roadmap's order, each with its row's words, its landed parts, its commits newest first and cut at ten,
   its plan's path and kind; a row whose detail is `—` has none; `F16`'s commits never count for `F169`.
3. **The row's words, made safe to retell** (finding 4; dropped if he picks A). `RowWords` takes Louis's quoted
   notes and their attributions out of a row's words, by plain string methods. *Test:* on the real TODO's rows, no
   quotation, no "Louis, 2026-…" and no money figure survives, and every clause without one stays.
4. **The cache keeps the items with the report.** `KeptRound`, kept as the last good entry; `ItemsAsync` on the
   same path as `ReportAsync`. *Test:* the items come from the same round as the report, with no extra call to the
   fake GitHub; a failed round keeps both; none before the first round; the disposal tests still hold.
5. **The host adds the pack and fills its slot.** `CachedNowItems` over the cache; `.SiteNow(options)` adds the
   pack's instance and serves its slot when the route is mapped. *Test:* in a host built with `.SiteNow`, the
   catalogue's now pack answers from the host's cache; built without it, the pack says no record is kept.
6. **The guide and Orbi name the pack.** `GuidePack.Now`, `FrameworkPack.Now`, and `AddPack<NowPack>()` in both
   agent packages. *Test:* each identity names `now`; each agent package's catalogue holds the pack; Orbi's session
   golden is regenerated and its diff reviewed (one tool more, the pack's skill in the list). From here the two
   eval replays are red, since the model is now offered a tool the recordings never saw; they turn green at step 9,
   and no pull request opens before then.
7. **The prompts.** The pack's skill in full; one sentence in the guide's `site-map` and `site-pages` /now lines and
   in Orbi's `site-pages`, as finding 5 picks. *Test:* each identity's skills tests and the prompt header test pass;
   Orbi's golden is regenerated again and its diff reviewed.
8. **The eval conversations.** In `guide.eval.json`: on `/now`, "Tell me more about the first thing on the busy
   list" (facts `used ReadNowItem`, `never-says .md`, `never-says docs/`; criteria: it tells more than the tile, from
   the tool's answer; it never calls work in hand done; it quotes no note of Louis's and no date of a pick), and
   "Is F92 being worked on right now?" (fact `used ReadNowItem`; criterion: it says plainly it isn't in hand now,
   with no date it wasn't given). In `framework.eval.json`: on `/now`, "What's still left on the first item you're
   building?" (fact `used ReadNowItem`; criterion: it says what is left, from the tool's answer). *Test:* both eval
   files read whole against their schema (`GuideEvalFileTests` and Orbi's).
9. **Both evals recorded again, live, on Louis's go.** One live run of each eval with the judge, on the sites'
   tracked model, recorded into `src/site/recordings/evals/guide` and `/framework`, the old recordings replaced.
   *Test:* both replays green with every fact met, and every judge's mark read and any that failed brought to
   Louis. The cost is reported after.
10. **Docs and done.** SiteNow's design doc (the items in the round, the kept round, the pack it adds) and its
    pictures; the now pack's design doc finished, with why its effect is what it is; the guide's and Orbi's design
    docs; the write-up in `learning/04-tool-design.md`; the work log's row, the TODO's row gone, this plan's lasting
    parts moved and the plan deleted. *Test:* the docs' tests, and the full suite once, after `main` is merged in.

## Verification

- **The tests, as each step goes.** The pack's tests, its rules (`PackConvertibilityTests`,
  `EveryToolDeclaresItsEffectTests`, `EveryPromptHasAHeaderTests`), `ProjectReferenceTests`, `SiteBoundaryTests`,
  `SolutionLayoutTests` and `FolderSizeTests` from step 1; SiteNow's tests from step 2; the site's and Orbi's tests,
  and Orbi's golden, from step 6; the eval files' tests at step 8; both replays at step 9; the full suite once at
  step 10, after `main` is merged in, and the pull request's checks green.
- **Free checks by hand.** Run louis-agent.dev's host locally (without `NOW_GITHUB_TOKEN` is fine), open `/now`, and
  confirm with `GET /v1/toolsets` that `now` is listed and available; do the same on the framework's host.
- **A test chat by hand** on the local host, which costs a cent or two: on `/now` ask the guide "what is F41 about?",
  "is F92 being built?" and, with GitHub unreachable, the same question. Louis's word of 2026-11-09 covers a test
  call of the guide; its cost is reported after.
- **The paid run, on Louis's go:** step 9, both evals recorded live with the judge, about $0.07 by the card's
  estimate. Nothing is recorded before his go.

**Done when:** on both sites, asked about a busy tile, the agent calls `ReadNowItem` and tells what the work is, what
has landed and what is left, from the round the page was read in, with no extra call to GitHub (held by a test);
with no round read it says GitHub couldn't be read and invents nothing; an id not in hand gets the list of what is;
both evals have their /now conversations, recorded live on his go, with every fact met in the replays; the full
suite is green; and SiteNow's, the pack's and both identities' docs say what the code does.

## Concepts

- **Tool design** (GOAL.md skill 4), steps 1, 2 and 5: one task-shaped tool rather than several lookups, its answer
  high-signal and bounded, every failure a sentence the model can act on, and the facts from code while the prompt
  keeps only the telling (ADR 0080).
- **Context engineering** (skill 7), steps 2 and 7: the model is given one item's detail when it asks, instead of
  every busy row in every prompt; and the detail is framed as data.
- **Reliability** (skill 14), step 4: one round feeds the page and the tool, so a cache in front of a rate-limited
  source stays one call in fifteen minutes however many visitors ask.
- **Safety** (skill 15), step 3: what the model must not say is taken out before it reads it, since a prompt's
  limit can be talked round (OWASP LLM02:2025).
- **Evaluation** (skill 12), steps 8 and 9: a fact told in code that the tool was used, criteria a judge marks, and a
  recording that plays the tool's answers back, so a report that changes every day can't break the replay.

## Approved during the build

**2026-12-01, CL83.3, approved by Louis ("nxt go").** `TODO.md` is gone, and the work log is the one record. Read
every "TODO row" above as the item's open row in the work log's open table, which has three cells, id, what and
phase, and no fourth for detail. A /now round reads `src/docs/work-log.md` and `ROADMAP.md`, not three files, and
the open rows are read by `OpenReader` in `Reading/Open/`, which replaced `TodoReader`. The tests in steps 1 and 3
read the work log's copy in `Fixtures/` where they read the TODO's. Closing this plan removes its open row and adds
its done row in the work log.

## The records

They went in with this plan, on 2026-12-01: a row in the TODO's open table, in phase *Next, after milestone 1*
(his pick that day), with its count from 111 to 112; a row in the plans' index; and a row in the work log's open
table, with its count. While the roadmap's first milestone doesn't name F187, the /now page won't list it as busy.
When the build starts, its row moves to *Now* and the roadmap's current milestone names it.

## Findings for Louis to pick

Each is a choice the card didn't settle. The design above is written on each recommendation, and says where a pick
would change it.

### 1. One tool or two

The page already lists the busy items, so the model has an id when a visitor asks about a tile. The question is
what it does when it has none, as on Orbi's other pages.

- **A. One tool, one item: `ReadNowItem(id)`.** The pattern is Anthropic's task-shaped tool ("a single
  context-gathering tool can replace several lookups"), as Linear's `GetIssue` reads one issue by its human id.
  *Changes:* one tool and one description. *Costs:* the least prompt in every request. *For:* the tile gives the
  id; an id not in hand is answered with the ids that are, so the model recovers in one call. *Against:* off /now,
  "what are you building?" needs one wasted call, or the model sends them to /now.
- **B. Two tools: `ListNowItems()` and `ReadNowItem(id)`.** The pattern is GitHub's MCP server, a list tool beside
  a read tool (`list_commits`, `issue_read`). *Changes:* a second tool and description. *Costs:* two descriptions in
  every request of both agents. *For:* any page can answer what is being built. *Against:* on /now the list repeats
  the page's text; more tools aren't better (Anthropic).
- **C. One tool, the id optional: `ReadNow(id?)`.** The pattern is GitHub's `issue_read`, one tool whose `method`
  picks the read. *Changes:* one tool with two shapes of answer. *Costs:* one description. *For:* both uses in one
  tool. *Against:* an answer whose shape hangs on an argument is harder to describe, and an eval can't yet tell
  which way it was called (the fact `used {tool} with {field}={value}` waits for F182).

**Recommended: A.** It answers the need Louis named, a tile, with the least prompt, and its "not in hand" answer
gives the list anyway ([ADR 0055](../adr/0055-keep-it-simple.md)).

### 2. Where the tool lives, and how the cached report reaches it

A pack can't reference SiteNow (it references the API and core), and nothing in the framework knows /now's cache.

- **A. A new pack, `LouisAgent.Packs.Now`, that names its own small source and holds a slot SiteNow fills.**
  Patterns: Fowler's Separated Interface (the contract in the pack, its implementation in SiteNow), a Proxy slot
  (Refactoring.Guru; the shape of core's `SitePlacesSlot`), and an empty slot as its Null Object. *Changes:* two new
  projects (the pack and its tests), its design doc, the layout lists; SiteNow references the pack, which
  `SiteBoundaryTests` allows in `src/site`; core and the framework's packages untouched. *Costs:* about a day's
  step of setup. *For:* only the two agents that name it get the tool; the pack names no product, so another site
  with a board of its own could fill it. *Against:* a pack whose one source today is our own site. Names proposed:
  the pack `now`, the tool `ReadNowItem`.
- **B. The site pack grows the tool, and the source is a new member of `IPackContext`.** Patterns: Separated
  Interface and Proxy, exactly as F127.7 gave the site pack its places. *Changes:* a contract in
  `LouisAgent.Abstractions`, a slot in core's `ToolsetContext`, the tool in the site pack. *Costs:* changes to two
  framework packages (ADR 0130), so a release of each. *For:* no new project. *Against:* every agent that names the
  site pack gets the tool, the showroom's three businesses too, and the framework's contract for every tool author
  gains a concept only our site fills.
- **C. The tool reads the host's own `GET /v1/site/now` over HTTP.** Patterns: Fowler's Gateway over the route the
  page already reads. *Changes:* no new seam, but the detail must join the page's wire (finding 7's A). *Costs:* the
  pack's fetcher refuses internal addresses and obeys `robots.txt` (ADR 0004, ADR 0068), so a way round its guards
  is needed for a host to call itself. *For:* nothing new in the catalogue. *Against:* the guards exist so a tool
  can't reach the host's insides, and this would ask for exactly that.

**Recommended: A.** It keeps the framework's contracts clean, gives the tool only to the agents that name it, and
reuses a shape the repo already holds.

### 3. What an item's detail holds, "its plan" above all

Louis named "its TODO row, its plan, its recent commits". The row and the commits are in the round already. The plan
is a separate file of 8 KB to 77 KB (`F39-orchestration.md` is 76,877 bytes), and the row's *Detail* cell says
whether it is a plan, a draft, a feature doc or none.

- **A. What the round already reads: the row's words, the parts that landed, the commits, and the plan's kind and
  address, no plan text.** Pattern: Cache-Aside unchanged, and Anthropic's "return high-signal information".
  *Changes:* readers only. *Costs:* no new call; about 1,000 tokens an answer at most. *For:* one source, one round;
  the kind says whether the plan is approved or a draft. *Against:* "its plan" is told only as where it is and what
  kind, not what it says.
- **B. A, plus each busy item's plan opening, fetched raw in the same round.** Pattern: Cache-Aside with a wider
  fill. *Changes:* the round reads up to seven more raw files, and a reader for a plan's opening (plans, drafts and
  feature docs open differently). *Costs:* a longer round; raw files carry no rate limit headers, so no REST calls.
  *For:* the model can say what the plan is about. *Against:* a plan's opening is Louis's working notes, which the
  guide's voice keeps off the site, and more to keep safe (finding 4).
- **C. A, and the skill tells the model to read the plan with the docs pack's `ReadDoc`.** Pattern: tools composed
  by the model, a pack naming another rather than referencing it (ADR 0028). *Changes:* a line in the skill.
  *Costs:* none in code; up to about 19,000 tokens when the plan is big. *For:* the whole plan, when asked.
  *Against:* the docs root is the image's copy from the last deploy, so it can disagree with /now's `main`; and the
  guide never names a doc.

**Recommended: A.** It keeps "same cached report" true, costs no GitHub call, and leaves the plan's words where the
voice says they belong; B is the step up if he wants the plan's gist.

### 4. Whether the TODO row's words reach the model as they are

A row holds Louis's quotes and the dates of his picks ("Louis's pick, 2026-11-30: …"), ids and code names, and runs
to 1,161 characters. F181's row quotes a price idea in dollars. The guide's voice says the TODO's notes are Louis's
plans, not the site's words, and its rule 4 never names a price. OWASP warns a prompt's limits "may not always be
honored".

- **A. As they are, framed, and the skill says to retell in plain words and never quote a note, a date or a money
  figure.** Pattern: judgement in the prompt (ADR 0080), held by an eval criterion. *Changes:* none in code; step 3
  is dropped. *Costs:* nothing to build. *For:* the most detail. *Against:* the only guard is the model's obedience.
- **B. Cleaned in code before the model reads them: each quoted passage and its "Louis, date" attribution taken
  out, the rest kept.** Pattern: data minimisation before the model (OWASP LLM02:2025), a tool doing what code can
  hold (ADR 0080), read by plain string methods (ADR 0057). *Changes:* step 3, `RowWords`, tested on the real TODO.
  *Costs:* a small reader; a clause that only made sense with its quote can read thin. *For:* what must not be said
  isn't there to say. *Against:* a quote's meaning is lost with it.
- **C. Not the row's words at all: the headline, the phase, the parts' headlines and the commit subjects only.**
  Pattern: least privilege, high-signal fields only (Anthropic, OWASP). *Changes:* the detail drops its biggest part.
  *Costs:* none. *For:* nothing private can leak. *Against:* most of "what the work is" goes, and commit subjects
  are terse developer words.

**Recommended: B,** with the skill's line from A kept as well: code holds the rule a prompt can't promise, and most
of the detail stays.

### 5. How the guide and Orbi each get it

Both name the pack. They differ in one way that matters here: the guide never names a doc or its path (its eval
holds `never-says .md` and `never-says docs/`), while Orbi ends an answer from a doc with the doc's path. A pack's
skill can't name an identity (ADR 0028).

- **A. One skill in the pack for both, and one sentence in each identity's /now line.** Pattern: the toolset's guide
  loaded with it, and the identity owning its voice (ADR 0114). *Changes:* the pack's skill and three prompt files.
  *Costs:* a few sentences. *For:* the how is written once; each agent's difference sits in its own voice.
  *Against:* the guide's rule about paths lives in two places, its voice and its /now line.
- **B. No skill in the pack; each identity writes its own `now` skill, read on demand.** Pattern: an identity's
  skills on demand (ADR 0114). *Changes:* two new skill files. *Costs:* a `ReadSkill` round before the tool; two
  files kept alike by hand. *For:* each agent's whole rule in one place. *Against:* a duplicated how, and one more
  call per question.
- **C. The tool's description carries the how, and nothing else changes but the identities' pack lists.** Pattern:
  the description as the prompt (Anthropic). *Changes:* the least. *Costs:* none. *For:* one place. *Against:* no
  room for "never call it done" and the paths rule beyond what a description holds; the guide's path rule stays only
  in its voice.

**Recommended: A.**

### 6. Which items the tool answers for

- **A. Only the work in hand the page shows,** the current milestone's rows. Pattern: least privilege ("only grant
  access to data that is necessary", OWASP). *Changes:* the narrowest detail, about seven items today. *Costs:* the
  least kept. *For:* answers exactly what Louis asked; the least that can leak. *Against:* "is F92 planned?" gets
  "not in hand now", and the visitor is sent to the milestones on /now.
- **B. Any open TODO row,** 112 rows. Pattern: the whole TODO as the source. *Changes:* detail for every row each
  round. *Costs:* more kept, more to make safe (F181's row among them). *For:* any "is X planned?" is answered.
  *Against:* the TODO's notes are Louis's plans, and this hands all of them over.
- **C. The work in hand plus what shipped in the three weeks,** the page's two lists. Pattern: the page as the
  boundary: the tool tells more only about what a visitor can see. *Changes:* the work log's rows for shipped items
  too. *Costs:* a little more kept. *For:* "what did F172 do?" is answered. *Against:* more than Louis asked for now.

**Recommended: A,** with C the natural next step if visitors ask about what shipped.

### 7. Where the detail is kept

- **A. The framework's report grows: each `BusyItem` carries its detail on the page's wire.** Pattern: one Data
  Transfer Object for every reader (Fowler). *Changes:* `LouisAgent.Web`'s records, `NowJson`'s strict wire and
  every sample report in four test projects. *Costs:* the page downloads detail it never draws; a framework package
  changes while the frontend is frozen. *For:* one record. *Against:* the page pays for the agent's data.
- **B. A second record kept beside the report, made by the same round, as one kept entry.** Pattern: Cache-Aside
  with one entry a round (Microsoft). *Changes:* `KeptRound` and `ItemsAsync` in `NowCache`, and its tests.
  *Costs:* one record. *For:* the page's wire unchanged; report and items replaced together, never apart.
  *Against:* the cache's tested core is touched.
- **C. The cache keeps the raw copy, and the tool runs the readers on each call.** Pattern: compute on read.
  *Changes:* the copy kept beside the report. *Costs:* the files' text held in memory, the readers run per call,
  and each call must read "today" as the round's day or its three weeks shift. *For:* no new record. *Against:* work
  repeated per call, and a subtle date rule.

**Recommended: B.**

---
[Docs index](../README.md) · [Plans](README.md) · Related: [LouisAgent.SiteNow](../projects/LouisAgent.SiteNow.md) ·
[ADR 0080](../adr/0080-a-tool-when-it-improves-the-prompt.md) · [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md)
