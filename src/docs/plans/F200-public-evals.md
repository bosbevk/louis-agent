# F200: How AI is tested, in public

![F200 How AI is tested, in public: a section on both sites that explains the evals and shows one real run read-only, from a file published with the site, drawn by the admin's own parts](diagrams/F200-public-evals-overview.svg)

> **Plan, approved 2026-12-10, revised after the design review of PR #713.** Nine steps, each one commit
> with its test, and nine is the limit: anything more is a new row in the work log, not a tenth step. **Branch:**
> `feature/F200-public-evals`, off `main`.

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

**What the review found, checked in the code.** A run is an internal record. `TurnCard` shows each tool call's whole
input and result, and `MarkLine` shows a flipped mark's note and an Undo with no check for a handler. The guide's last
run is 875 KB. Scanned on 2026-12-10, it holds local addresses from the docs it read (`127.0.0.1:5082`), a frame's
random boundary, `example.com` addresses and the public WhatsApp number, and nothing secret, but nothing checked
that either. So publishing has a gate of its own (*A run is checked before it is published*, below).

**Not confirmed.** Whether a page that reads a file from the site's own address prerenders, survives a refresh and
opens on a deep link the way the site's other pages do: step 4 proves it on the host, step 9 on the live sites, and
the plan stops to ask if it doesn't. Whether 875 KB is too much for a phone: step 4 measures what the page loads,
and a smaller published form is a new row, not more of this plan. What a re-record of the two agents' evals costs:
about $6 by today's runs, reported after step 8.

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
`framework.json`, copied from a run on this PC and committed, the way the showroom's recorded chats are. Beside it,
`guide.note.json` says the commit the run was made on and, in a line, why this run was picked. The page says plainly
that it shows a published snapshot, not a live test: when it ran, on which commit, the agent's model and the judge's,
and the line of why.

**A run is checked before it is published.** The whole file can be downloaded, not only what the page draws, so the
check reads every field: each ask, answer, tool input and result, error and note. `PublishedRunCheck` hands back
every problem it finds, each with where it is: a key-shaped string (`sk-ant-`, `ghp_`, a bearer token, an
`ApiKey` value), an e-mail address outside `example.com`, a path on a person's machine (`C:\Users`, `/home/{user}`),
and a person's flip note, which is internal words. Each site's tests run it on the file that site publishes, so a
file with a problem can't be committed green. What code can't judge, a person does: *Publish a run* in the guide
lists what to read before copying, and the plan's step 6 and 7 commits name who read it. The page reads it from the site's own address with
`RunJson`'s options, so it is as strict as every reader of a run. No route, no key and no store is added, since the
live sites run no evals.

**The admin's parts, reused read-only.** The public pages draw the run with the parts the admin uses, so the two
can't drift apart. Two things differ. First, a link: a conversation's row and the repeat switch build their address
from a small interface, `IRunAddresses`, that each page hands down once as a cascading value. The admin's
implementation gives today's `/admin/evals/…` addresses, and the public one gives `/evals/run/{conversation}` and
`/evals/run/{conversation}/{repeat}`. Second, Flip and Undo: a mark shows Flip only when the page gave a flip
handler, and Undo and a flip's note only when it gave an undo handler. The public page gives neither, so a mark is
read-only whether or not it was flipped, and a flipped one says only that a person overruled the judge. The admin pages change in what they hand down, never in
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
| `PublishedRun`, `PublishedRunNote` (record) | `LouisAgent.Web.Evals/Public/` | `LouisAgent.Web.Evals.Public` | 3 |
| `PublishedRunCheck`, `PublishProblem` (record) | `LouisAgent.Web.Evals/Public/` | `LouisAgent.Web.Evals.Public` | 3 |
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
2. **Flip and Undo only where a page gives a handler.** `MarkLine` and `TurnCard` show Flip only with an
   `OnFlip`, and Undo and the note only with an `OnUndo`. Tests first, for every state of a mark: a fact, an
   unflipped criterion and a flipped one, each with no handlers, show neither Flip nor Undo nor the note; the admin's
   flip tests pass unchanged.
3. **A published run, its check, and the area.** `PublishedRun` reads `evals/{eval}.json` and its note from the
   site's own address, strictly, and answers none when there is no file; `PublishedRunCheck`; `PublicRunAddresses`;
   `.PublicEvals(eval)`. Tests first: a run read, a missing file, a file that isn't a run, and the check finding each
   kind of problem in every field, and none in a clean run.
4. **The Evals page.** `/evals`: the explainer, each band with its own address, then the published run's figures and
   conversations, read-only, under the snapshot's line (when, which commit, which models, why this run); a page title
   and description for search. Tests first, with bUnit. Then on the site's host, in process: `/evals` and a
   conversation's deep link answer 200 with the run in the prerendered page, and the file answers 200 as JSON. If
   it doesn't prerender, a stop to ask.
5. **A conversation's public page.** `/evals/run/{conversation}` and `…/{repeat}`: the repeat switch, the turns with
   their marks and the judge's reasons, no Flip, no copy, a way back to `/evals`. Tests first.
6. **louis-agent.dev shows it.** `.PublicEvals("guide")`, the header's Evals link, `sitemap.xml`, and
   `wwwroot/evals/guide.json` with its note, from the last guide run on `main`'s prompt, read by a person first.
   Tests first: the site draws the page, the published file reads with `RunJson`, and `PublishedRunCheck` finds no
   problem in it.
7. **The framework site shows it.** `.PublicEvals("framework")`, Evals in the *Decide* group, links from
   `/cost-and-evals`' two eval bands, and `wwwroot/evals/framework.json`. Tests first, as step 6.
8. **The two agents know the page.** The guide's and the framework Orbi's site maps name `/evals`, through
   `/write-a-prompt`; both evals run live on Haiku 5.5 and Sonnet 5.5 at low, and their recordings are taken again.
   Paid, about $6. The published files are then taken from those runs.
9. **Looked at, and the docs.** `/check-a-page` at 1920 and 390 on both sites, light and dark; after the deploy,
   `/evals`, a deep link and a refresh on each live site; the design doc of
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
explains how the evals test an agent and shows one real run of that site's agent read-only, said to be a published
snapshot with its date, commit, models and why it was picked, each conversation openable turn by turn with the
judge's reasons, on a deep link and after a refresh on the live site; no mark offers Flip or Undo or shows a note;
each published file passes the check; the admin's pages draw exactly as before; and the two agents can send a
visitor there.

## Concepts

Step 1 is the Strategy pattern in a UI: what varies (where a link goes) is one small interface, chosen by the page.
Steps 3 to 7 are evals as evidence: a run is a measurement a buyer can read, and publishing one with its misses is
what makes the score believable. Step 8 is the same eval discipline the guide is held to. *Skill 12, evaluation*,
and *Skill 3, prompt design*, in [GOAL.md](../GOAL.md).

## Waiting for you

Your approval of this plan. One more: whether the decision "a public page shows a run published with the site, a
person picking which, and only after it passes the check" should be a line in ADR 0134, which owns the evals. The
design review recommends it, since it decides what the evals expose. It would need your word as a new rule.

## Your answers

- 2026-12-10, of the frontend freeze: "this is for exposure and it should not be a major change so I authorise it
  just this time".
- 2026-12-10: "both can have it, like a dedicated Evals section which explains how AI is tested".
- 2026-12-10, on a card: **A real run, read-only**, over a conversation played back like the showroom and an
  explainer only.
- 2026-12-10, on a card: **Strategy, cascaded**, over a read-only flag and separate public parts.

## Approved during the build

- 2026-12-10, the plan approved by Louis's "finish unattended findings go for investigation, and delegate the steps
  to agents with the model and effort required by the step, then check the work and move to the next step". Step
  8's paid run and the ADR 0134 line waited for his word.
- 2026-12-10, step 1: `IRunAddresses` and `AdminRunAddresses` live in `LouisAgent.Web.Evals/Client/Addresses/`
  (namespace `LouisAgent.Web.Evals.Client.Addresses`), not `Client/`, which would hold seven source files, over
  `FolderSizeTests`' six. The interface sits beside its admin implementation and `PublicRunAddresses` stays with the
  public area in `Public/`, as `IAccountMenu` and `AccountMenu` are placed (ADR 0010). The investigator's pick A,
  under Louis's "findings go for investigation".
- 2026-12-10, Louis: "paid run and adr approved". Step 8's live runs, about $6, may go ahead, and ADR 0134 has its
  line: a public page shows only a run published with its site, picked by a person and passed by the check.
- 2026-12-10, step 3, the investigator's picks under Louis's "findings go for investigation". The check reads every
  field by walking the run as `RunJson` writes it, "where" being the JSON path, so a field added later is read with no
  list to keep; and `RunJson.Options` refuses a key written twice, so a hand-edited file can't hold text the record
  never shows. The public pages, the reader, the check and `PublicEvalsArea` move to a project of their own,
  `LouisAgent.Web.Evals.Public` (not packable, on `LouisAgent.Web.Evals`), since one shared assembly would route
  `/evals` on every site naming `.Evals()`, the code-review app too, with no reader behind it (ADR 0092: nobody is
  made to take what they don't use). Its namespaces follow its folders, and its tests are
  `LouisAgent.Web.Evals.Public.Tests`.
- 2026-12-10, step 4, the investigator's pick A under Louis's "findings go for investigation": the prerendered
  `/evals` reads the run through `ISiteFiles` (`LouisAgent.Api.Contracts.Site`), the site's own files by path. The
  framework fills it on the server from the web root, where `PagePrerenderer` already adds its other stand-ins, and
  the area falls back to reading over the site's address in the browser, so no site wires it (ADR 0120). Rejected: the
  prerenderer's client given a base address (the place index and the eval page read render at `localhost` and would
  fail, `/now` would freeze) and the run embedded in the assembly (every visitor downloads it). ADR 0109's list of
  what the framework adds gains the site's files: Louis, 2026-12-10, "agree continue".
- 2026-12-10, step 4, two more from the investigator. The conversation row's line for a conversation that passed
  only after a flip is handed down by the page, "Passed after a person's flip" by default and the admin's "Passed after
  your flip" from `RunPage`, so the admin draws as before and a visitor never reads "your". The figures' sayings (a
  cost or "unknown", a count of marks met, a run's passed line) move to `EvalsWords` and every page calls them, as ADR
  0123 settles. Step 5's conversation page passes no `History`, whose line says "you".
- 2026-12-10, step 6, the investigator's pick under Louis's "findings go for investigation": a Linux machine path is
  `/home/{user}/` and more path, a page number alone excepted, since a leaked folder goes on past the user's name and a
  user's name can't be told from a place's by its spelling (louis-agent.dev's landing is `/home/morning` and the
  rest). Rejected: the site's `SiteAddresses` handed in (its `Read` takes any id under the home word, so it would pass
  `/home/louis`, and the framework site's docs say `/home/welcome` under another home word) and renaming the home word
  (public addresses changed for a private check). A bare `/home/{name}` is left to the person's read.
- 2026-12-10, step 7, the investigator's pick under Louis's "findings go for investigation": the framework site adds
  Evals to its own menu through `.Framework(contents => …)`, after *Cost and evals*, so the page turn at the foot of
  /cost-and-evals leads there (ADR 0084: the eval pages' links are the site's choice; ADR 0120). No band links in the
  shared page; the done-when asks only for the link where each site lists its pages. The menu line, the sitemap, the
  card and the framework Orbi's skill lines move to step 8, since a skill change turns the replay red until its
  re-record. Rejected: the line in `FrameworkContents` (breaks `TheFramework_BringsItsContents_EachAPageOfIt`, and
  a dead link on any site without `.PublicEvals`) and the area bringing its own menu line (a seam with one user).
- 2026-12-10, step 8, the investigator's picks under Louis's "findings go for investigation". The public pages end
  their titles with the site's name, which the site hands in as a required argument, `.PublicEvals(eval, siteName)`,
  so `/evals` is branded like every other page and the card tool draws its card. Rejected: a card tool that takes an
  unbranded title (it removes the guard that caught this) and no card (a rule test bent to get green). The published
  framework run stays the Haiku run, unedited: its walkthrough cites a doc that doesn't exist and corrects itself next
  turn, an honest miss the judge didn't mark. Rejected: the Sonnet run (not the site's model) and a fresh run (picking
  a run for how it looks). A work-log row holds "an answer ends only with a doc it read". Step 8 lands as two
  commits, so each note names the commit that holds the prompt its run measured.
- 2026-12-10, step 8, the investigator's pick under Louis's "findings go for investigation": each site names the
  `/evals` page by its own rule, handed in with its name. The framework site's titles are its menu names, so its
  title is "Evals · louis-agent" and its share card fits; louis-agent.dev names a business page for what the visitor
  gets, so it keeps "How an AI agent is tested · louis-agent". Rejected: one shared "Evals" title (jargon on the
  business site) and a card tool that shrinks or wraps a long name (a redesign for one page).

---
[Docs index](../README.md) · Related: [Plans](README.md) · [LouisAgent.Web.Evals](../projects/LouisAgent.Web.Evals.md)
