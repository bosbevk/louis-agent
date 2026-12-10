# F200: How AI is tested, in public

![F200 How AI is tested, in public: a section on both sites that explains the evals and shows one real run read-only, from a file published with the site, drawn by the admin's own parts](diagrams/F200-public-evals-overview.svg)

> **Plan, waiting for Louis's approval.** Nine steps, each one commit with its test. **Branch:**
> `feature/F200-public-evals`, off `main`. Its pull request opens after #712 (FX406) has merged, one at a time.

## Context

**What Louis asked.** On 2026-12-10: "I want to add a public Evals page, which maybe replays a run". Then, of the
frontend freeze: "this is for exposure and it should not be a major change so I authorise it just this time". Then:
"both can have it, like a dedicated Evals section which explains how AI is tested". On two cards the same day he
picked **a real run, read-only**, and **the Strategy, cascaded** (both under *Your answers*).

**What is there today.** The admin of each site has the eval pages (`LouisAgent.Web.Evals`): the evals, a run's
page with its figures and its conversations, and a conversation's page that reads one repeat turn by turn, each
mark with the judge's reason. They read runs over the API with the admin key. The evals run on this PC, so the live
sites hold no runs at all. The framework site's `/cost-and-evals` tells of the evals in two short bands, and shows
no run. louis-agent.dev says nothing of them.

**What was looked up, on 2026-12-10.**

- The code: `EvalsArea` (`.Evals()`), `EvalAddress`, `RunPage`, `ConversationPage`, `RunConversations`,
  `ConversationRow` and `RepeatSwitch` (the two parts that build an admin address), `TurnCard` and `MarkLine` (the
  two that show Flip whenever they are drawn), the run's records in `LouisAgent.Evals.Contracts` and `RunJson`,
  both sites' areas (`LouisAgentDevAreas`, `FrameworkAreas`), louis-agent.dev's header (`SiteLayout`) and
  `sitemap.xml`, the framework's contents (`FrameworkContents`, its *Decide* group), `/cost-and-evals`, and the
  guide's `site-map` skill, which names the site's pages by hand.
- The rules that reach it: `FolderSizeTests` (`Pages/` already holds six files, so the public pages need a folder of
  their own), `PagesHoldNoHtmlTests` and ADR 0125 (configured framework controls only), ADR 0132 (words from a
  dictionary factory), ADR 0107 (every place on a page has its own address), ADR 0084 (what both sites draw is the
  framework's), `CatalogueTests`, and the prompts' rules for the guide's site map.
- The patterns, read that day: Refactoring.Guru's [Strategy](https://refactoring.guru/design-patterns/strategy),
  Fowler's [Flag Argument](https://martinfowler.com/bliki/FlagArgument.html) ("Rather than use a flag argument, I
  prefer to define separate methods"), and Microsoft's
  [Blazor cascading values and parameters](https://learn.microsoft.com/aspnet/core/blazor/components/cascading-values-and-parameters).

**Not confirmed.** Whether a page that reads a file from the site's own address prerenders for search the way the
site's other pages do: step 4 proves it, and the plan stops there to ask if it doesn't. What a re-record of the two
agents' evals costs: about $6 by today's runs, reported after step 8.

## Design

**The shape, in plain words.** Each site gets an Evals section at `/evals`. It opens by explaining how an AI agent
is tested here: an eval is one file of conversations, code checks facts for free, a model judge marks plain
criteria yes or no with its reason, each conversation is played several times because a model is not the same
twice, a person can overrule the judge, and a recorded run plays back for nothing. Then it shows one real run of
that site's own agent, as it came out, misses included: the guide's on louis-agent.dev, the framework Orbi's on the
framework site. The score, what it cost, which models, and each conversation with its tick or cross. A
conversation opens on its own page, turn by turn, with what was asked, what the agent answered, the tools it
called and every mark with the judge's reason.

**A run published with the site.** The run is a file in the site's own `wwwroot/evals/`, `guide.json` and
`framework.json`, copied from a run on this PC and committed, the way the showroom's recorded chats are. A person
picks which run to publish, and the page shows the date it ran. The page reads it from the site's own address with
`RunJson`'s options, so it is as strict as every reader of a run. No route, no key and no store is added, since the
live sites run no evals.

**The admin's parts, reused read-only.** The public pages draw the run with the parts the admin uses, so the two
can't drift apart. Two things differ. First, a link: a conversation's row and the repeat switch build their address
from a small interface, `IRunAddresses`, that each page hands down once as a cascading value. The admin's
implementation gives today's `/admin/evals/…` addresses, and the public one gives `/evals/run/{conversation}` and
`/evals/run/{conversation}/{repeat}`. Second, Flip: a mark shows it only when the page gave a flip handler, so the
public page, which gives none, shows marks with no Flip. The admin pages change in what they hand down, never in
what they draw, and their tests hold that.

**One word a site names.** `.PublicEvals("guide")` among a site's areas gives the router the public pages and
registers the published run's reader and the public addresses, as `.Evals()` does for the admin. A site that names
none ships none.

**Found where people look.** louis-agent.dev's header gets an Evals link and its `sitemap.xml` the address. The
framework's *Decide* group gets Evals beside *Cost and evals*, whose two eval bands link to it. The guide's site map
names `/evals`, since the guide sends no one to a page it doesn't know, and so does the framework Orbi's. Those two
prompt changes are what step 8 re-records.

![The interface design: each page hands down the addresses its links use; the admin's and the public's implementation, the published run's reader, and the parts that read them](diagrams/F200-public-evals-interface-design.svg)

![A visitor opens /evals: the page reads the published run from the site's own address, draws the explainer and the run with the admin's parts, and a conversation's row leads to its public page](diagrams/F200-public-evals-communication.svg)

*Architecture* is not drawn: no host, container or service changes, and no project references another that didn't.
*Objects* is not drawn: a page holds one run, as the admin's pages do.

### Namespace map

| Type | Folder | Namespace | Step |
|---|---|---|---|
| `IRunAddresses` (interface) | `LouisAgent.Web.Evals/Client/` | `LouisAgent.Web.Evals.Client` | 1 |
| `AdminRunAddresses` | `LouisAgent.Web.Evals/Client/` | `LouisAgent.Web.Evals.Client` | 1 |
| `ConversationRow`, `RepeatSwitch` (changed) | `Components/Runs/`, `Components/Conversations/` | as today | 1 |
| `RunPage`, `ConversationPage` (changed: hand the addresses down) | `Pages/` | `LouisAgent.Web.Evals.Pages` | 1 |
| `MarkLine`, `TurnCard` (changed: Flip only with a handler) | `Components/Marks/`, `Components/Conversations/` | as today | 2 |
| `PublishedRun` | `LouisAgent.Web.Evals/Public/` | `LouisAgent.Web.Evals.Public` | 3 |
| `PublicRunAddresses` | `LouisAgent.Web.Evals/Public/` | `LouisAgent.Web.Evals.Public` | 3 |
| `PublicEvalsArea` (`.PublicEvals(eval)`) | `LouisAgent.Web.Evals/` | `LouisAgent.Web.Evals` | 3 |
| `PublicEvalsPage` (`/evals`) | `LouisAgent.Web.Evals/Public/Pages/` | `LouisAgent.Web.Evals.Public.Pages` | 4 |
| `PublicEvalsWords`, `Parts/PublicEvalsPart` | `LouisAgent.Web.Evals/Public/Words/` | `LouisAgent.Web.Evals.Public.Words` | 4 |
| `PublicConversationPage` (`/evals/run/{conversation}`) | `LouisAgent.Web.Evals/Public/Pages/` | `LouisAgent.Web.Evals.Public.Pages` | 5 |
| Tests of each, mirrored | `src/tests/web/LouisAgent.Web.Evals.Tests/…` | mirrored | 1–5 |
| `guide.json`, `framework.json` (published runs) | each site's `wwwroot/evals/` | — | 6, 7 |

### What is reused

The run's records and `RunJson` (`LouisAgent.Evals.Contracts`); the admin's run and conversation parts; the
framework's controls for the explainer (`Band`, `Steps`, `TermList`, `DocLinks`, as `/cost-and-evals` draws); the
places that give each band its address; Bootstrap for layout. No new package.

## Steps

1. **A run's addresses, as a Strategy.** `IRunAddresses` and `AdminRunAddresses`; `RunPage` and
   `ConversationPage` hand it down, and `ConversationRow` and `RepeatSwitch` read it. Test first: a row and the
   switch link where the addresses they are handed say. The admin's tests stay as they are and pass.
2. **Flip only where a page gives a handler.** `MarkLine` and `TurnCard` show Flip only with an `OnFlip`. Test
   first: a mark drawn with no handler has no Flip, and the admin's flip tests pass unchanged.
3. **A published run, and the area.** `PublishedRun` reads `evals/{eval}.json` from the site's own address, strictly,
   and answers none when there is no file; `PublicRunAddresses`; `.PublicEvals(eval)`. Tests first, over a stub
   handler: a run read, a missing file, a file that isn't a run.
4. **The Evals page.** `/evals`: the explainer, each band with its own address, then the published run's figures and
   conversations, read-only, with the date it ran; a page title and description for search. Tests first, with
   bUnit. Then the prerender check (*Not confirmed*), and a stop to ask if it fails.
5. **A conversation's public page.** `/evals/run/{conversation}` and `…/{repeat}`: the repeat switch, the turns with
   their marks and the judge's reasons, no Flip, no copy, a way back to `/evals`. Tests first.
6. **louis-agent.dev shows it.** `.PublicEvals("guide")`, the header's Evals link, `sitemap.xml`, and
   `wwwroot/evals/guide.json` from the last guide run on `main`'s prompt. Tests first: the site draws the page, and
   the published file reads with `RunJson`.
7. **The framework site shows it.** `.PublicEvals("framework")`, Evals in the *Decide* group, links from
   `/cost-and-evals`' two eval bands, and `wwwroot/evals/framework.json`. Tests first, as step 6.
8. **The two agents know the page.** The guide's and the framework Orbi's site maps name `/evals`, through
   `/write-a-prompt`; both evals run live on Haiku 5.5 and Sonnet 5.5 at low, and their recordings are taken again.
   Paid, about $6. The published files are then taken from those runs.
9. **Looked at, and the docs.** `/check-a-page` at 1920 and 390 on both sites, light and dark; the design doc of
   `LouisAgent.Web.Evals`, both sites' docs, the catalogue's row, *Publish a run* in
   [Run an eval](../guides/run-an-eval.md), the write-up, the work log, and this plan folded and deleted.

**Which model does which work.**

| Work | Model and effort | Why |
|---|---|---|
| Steps 1 to 7 and 9 | Opus 5.5, medium | Small Razor and C# steps on parts that already exist |
| Step 8's prompts and their runs | Opus 5.5 writes; the agents run on Haiku 5.5 and Sonnet 5.5 at low | The models the sites ship on |
| The eval's judge | Sonnet 5.5, high | As every run is judged today |

## Verification

The tests of each step, written first and seen failing. The full suite of unit tests before the pull request, with
`main` merged in. The pages looked at by hand on `:5080` and `:5084` at 1920 and 390. Step 8's paid runs.

**Done when.** Both sites have an Evals section at `/evals`, linked from where each site lists its pages, that
explains how the evals test an agent and shows one real run of that site's agent read-only, each conversation
openable turn by turn with the judge's reasons; the admin's pages draw exactly as before; and the two agents can send
a visitor there.

## Concepts

Step 1 is the Strategy pattern in a UI: what varies (where a link goes) is one small interface, chosen by the page.
Steps 3 to 7 are evals as evidence: a run is a measurement a buyer can read, and publishing one with its misses is
what makes the score believable. Step 8 is the same eval discipline the guide is held to. *Skill 12, evaluation*,
and *Skill 3, prompt design*, in [GOAL.md](../GOAL.md).

## Waiting for you

Your approval of this plan. One more: whether the decision "a public page shows a run published with the site, a
person picking which" should be a line in ADR 0134, which owns the evals. It would need your word as a new rule.

## Your answers

- 2026-12-10, of the frontend freeze: "this is for exposure and it should not be a major change so I authorise it
  just this time".
- 2026-12-10: "both can have it, like a dedicated Evals section which explains how AI is tested".
- 2026-12-10, on a card: **A real run, read-only**, over a conversation played back like the showroom and an
  explainer only.
- 2026-12-10, on a card: **Strategy, cascaded**, over a read-only flag and separate public parts.

## Approved during the build

Nothing yet.

---
[Docs index](../README.md) · Related: [Plans](README.md) · [LouisAgent.Web.Evals](../projects/LouisAgent.Web.Evals.md)
