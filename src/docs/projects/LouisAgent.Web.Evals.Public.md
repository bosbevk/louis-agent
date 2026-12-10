# LouisAgent.Web.Evals.Public — design

> **Kind:** Razor library (`net11.0`, runs in the browser) · **Path:** `src/web/LouisAgent.Web.Evals.Public/` ·
> **References:** LouisAgent.Web.Evals · **Used by:** no site yet
> **Also shows:** `activity`, `sequence`

![What a site needs to show one of its runs in public: the page that explains the evals and shows the run, the run it publishes, read from its own files, the check that run passes first, and the public addresses of its conversations](diagrams/LouisAgent.Web.Evals.Public.svg)

## Purpose

This project lets a site show one real run of its own agent to any visitor, read-only. The live sites run no
evals, so a run can't be fetched from them the way the admin's pages fetch one. Instead a person picks a run, copies
it into the site's own files as `evals/{eval}.json`, writes a short note beside it, and publishes it with the site.
This project reads that file back, checks it holds nothing a stranger shouldn't read, and draws it on the site's
Evals page at `/evals`, under a plain explanation of how an agent is tested.

It sits apart from [LouisAgent.Web.Evals](LouisAgent.Web.Evals.md), the admin's eval pages, so a site can show a
public run without the admin's pages ever reaching its router. It references that project for the parts both
share: a run's records, the seam a run's links are built through, and the parts a run is drawn with.

The doc follows a run from the site's files to a page: how a site takes the project, how the run and its note are
read, how the check reads every field, where a conversation's link goes, and how the Evals page draws it all.

## How it works

### 1. A site takes it with one word

A site names `.PublicEvals("guide")` among its areas, with the name of the eval whose run it publishes, and
`PublicEvalsArea` does the rest. It hands the site's router this library's own assembly, `PublicEvalsLibrary`, and
never the admin's, so a site that names only the public evals has none of the admin's pages. It registers the
reader of the published run for that eval, over the site's own files, and the public addresses. The area has
no link or card in the admin, so it needs no admin frame: a site with no admin can name it. A site that names both
`.Evals()` and `.PublicEvals(eval)` has each library's pages once.

### 2. The run and its note are read from the site's own files

`PublishedRun` reads two files under the site's `evals` folder: the run, `evals/{eval}.json`, and the note beside
it, `evals/{eval}.note.json`. The note is a `PublishedRunNote`, the commit the run was made on and, in a line, why
this run was picked. Both are read with `RunJson.Options`, the options a run is written with, so the reader is as
strict as every reader of a run: a field it doesn't know, a field written twice, or a missing one is refused with
a `JsonException`, never half-read.

The reader never fetches a file itself. It asks `ISiteFiles` for the file by its path under the site's web root, the
file's own name with nothing escaped, and the same page can be drawn in two places, so two things answer that ask.
When the host draws the page on the server as HTML, the prerenderer hands it
`WebRootFiles`, which opens the file straight from the web root
([LouisAgent.Api](LouisAgent.Api.md)). In the browser no such files are registered, so the area falls back to
`SiteFilesOverHttp`, which asks the site's own address for the file. That one escapes each part of the path as it
builds the address, so a name with a space or a `#` asks for the file it names. Either way the page reads the same
file, and no site wires either.

A site that publishes no run has no file, and the reader answers none, so a page can say so in its own words. In the
browser that is a `404`. Any other failure there, such as a site that can't be reached, throws, since a page must not
say "no run" when it only failed to ask. A client with no base address has nowhere to ask, so it asks nothing and
answers none.

![The published run read: a page asks the reader for the run and its note, each one file under the site's evals folder, opened by its path through the site's files, and a file the site doesn't have is none](diagrams/LouisAgent.Web.Evals.Public-sequence.svg)

### 3. The check reads every field

A published file can be downloaded whole, not only what a page draws, so `PublishedRunCheck.FindProblems` reads
every field of the run before it is published. It writes the run as its JSON with the run's own options, the shape
the file has, and walks every value. Each string is asked four questions. A flip's note is a problem whatever it
says, since it is a person's internal words; the flip itself is fine and says only that the judge was overruled. A
key is a problem: `sk-ant-` or `ghp_` followed by a secret of at least sixteen key characters (`ShortestKey`), a
bearer token as long, or `ApiKey` given such a value after a colon or an equals sign. An e-mail address is a problem
unless it is at `example.com` or a name under it. A path to a user's own folder is a problem: `C:\Users\` either way
of slashing, also as a tool's JSON escapes it, or `/home/` followed by a name, though not inside a web address,
where `/home/` follows a host's or a folder's name.

Each problem is a `PublishProblem`: its kind, a `PublishProblemKind`, and where it is, the path of its field in the
run's JSON, such as `conversations[0].repeats[0].turns[0].transcript.calls[1].result`. Every problem is handed back
at once, never only the first, so a person fixes a file in one round. Reading the JSON rather than the records means
a field added to the run later is read too. The check uses plain string readers, not regular expressions
([ADR 0057](../adr/0057-regex-is-the-last-option.md)). What code can't judge, a person reads before the file is
copied.

![The check, step by step: every string of the run is asked four questions, and each yes is a problem kept with the path of its field](diagrams/LouisAgent.Web.Evals.Public-check.svg)

### 4. A conversation's link stays public

The admin's run parts build a conversation's link through a small seam, `IRunAddresses`, which each page hands
down. `PublicRunAddresses` is the public side of it: a conversation is at `/evals/run/{conversation}`, and a repeat
one level deeper, `/evals/run/{conversation}/{repeat}`, each name escaped so it can't change the address's shape.
The site publishes one run, so no address names a run or an eval.

![Its classes: the area registers the reader, over the site's files or the browser's fallback, and the public addresses, which answer the admin's seam; the check hands back a problem for each thing it finds](diagrams/LouisAgent.Web.Evals.Public-classes.svg)

*Decided in:* [ADR 0134](../adr/0134-an-eval-is-one-file-of-conversations.md), on a public run;
[ADR 0120](../adr/0120-nothing-is-hand-wired-from-the-framework.md), on an area a site names;
[ADR 0049](../adr/0049-nothing-is-compatible-before-a-sale.md), on a strict reader.

### 5. The Evals page explains, then shows the run

`PublicEvalsPage`, at `/evals`, is what a visitor opens. It is built of bands, and each band has an id, so each is
a place with its own address, such as `/evals/how-it-works`. The first two bands explain how an agent is tested,
in plain words: a conversation is a visitor's words kept in one file beside the agent, facts are checked in code, a
judge model marks each criterion with its reason and a person can overrule it, and each conversation is played
several times. A line under the tiles says that a recorded run plays back for nothing.

Then the page reads the run and, when there is one, its note. The third band says plainly that this is a published
snapshot, not a live test: the day it ran, the commit and why it was picked when the note says them, and the
agent's model and the judge's. Under that line are the run's figures, each asked of the run's own record: how many
conversations passed of how many, the repeats, both costs (unknown when none was priced, never 0) and the facts and
criteria met. The figures' names are the admin's own words, and so is how each is said: the page asks the same
`EvalsWords` sayings the admin's run page does, for a cost, a count of marks met and the passed line under the big
number, so the two pages can't say a figure two ways.

The last band is the run's conversations, drawn by the admin's own `RunConversations`. The page hands it the public
addresses as a cascading `IRunAddresses`, so every row links to `/evals/run/{conversation}`, and it hands no flip,
so nothing on the page changes a mark. It hands no line for a flipped conversation either, so a conversation that
passed only because a person overruled the judge says "Passed after a person's flip", the row's own default, and a
visitor is never told it was their flip. A site that publishes no run says so in a line and draws no conversations.
A run that can't be fetched, or a file that isn't a run, says that it couldn't be read, never that there is none.
The page's title and its description for search come from the same words, `PublicEvalsWords`, keyed by
`PublicEvalsPart`, as every word on it does.

![The Evals page: the explainer's bands, the run's band with the snapshot's line and its figures, and the admin's conversations part handed the public addresses](diagrams/LouisAgent.Web.Evals.Public-components-evals-page.svg)

*Decided in:* [ADR 0107](../adr/0107-every-section-has-an-address.md), on a band's address;
[ADR 0125](../adr/0125-a-site-is-configured-framework-components.md), on a page of the framework's controls;
[ADR 0132](../adr/0132-words-come-from-a-dictionary-factory.md), on the page's words.

## Structure

The place to look things up.

```
src/web/LouisAgent.Web.Evals.Public/
├── PublicEvalsArea.cs     # .PublicEvals(eval): the router's pages, the reader, the addresses
├── PublicEvalsLibrary.cs  # the assembly the router is handed
├── _Imports.razor         # the folders the page uses
├── Pages/                 # PublicEvalsPage: /evals, the explainer and the published run
├── Words/                 # PublicEvalsWords, and Parts/PublicEvalsPart: every word on the page
├── Runs/                  # PublishedRun, PublishedRunNote, SiteFilesOverHttp, PublicRunAddresses: the run read, and its links
└── Checks/                # PublishedRunCheck, PublishProblem, PublishProblemKind: what keeps a run back
src/tests/web/LouisAgent.Web.Evals.Public.Tests/   # the area, the reader, the addresses, the check, the page
```

## Configuration

None of its own. It reads the site's files the host gives, or else asks over the site's own `HttpClient`, and the
eval's name comes from the site's areas.

## Tests

`LouisAgent.Web.Evals.Public.Tests` holds the area (`PublicEvalsAreaTests`): what it registers, that it needs no
admin, that it brings none of the admin's pages and `.Evals()` none of its own, and that a site naming both has
each library's pages once. It holds the reader over a fake of the site's files (`PublishedRunTests`): a run and its
note read whole, each asked for by its plain path, a missing file as none, and a file that isn't a run refused. It
holds the browser's files over a stub of the site (`SiteFilesOverHttpTests`): a file read back, each part of a path
escaped into the address, a missing file as none, a site that fails, and a client with no address. It holds the addresses (`PublicRunAddressesTests`), and the check (`PublishedRunCheckTests`), which
puts each kind of finding in every string field of a run and finds it there, finds a flip's note, hands back every
problem at once, and finds nothing in a clean run that comes close to each.

The page is held with bUnit over a stub of the site (`PublicEvalsPageTests`): each band's id, the four tiles, the
snapshot's line with and without a note, the figures as the run's own answers, the rows linking to public addresses
with nothing that flips, a flipped conversation said as a person's flip with no "your" among the conversations, a site
with no run, and a run that can't be read. `PublicEvalsWordsTests` holds that every
part has its words, that none holds a colon or a semicolon, the description's length and how a day is written.

## Limits and plans

No site names it yet. A conversation's link leads to a page this project doesn't have yet. It is not a package
([ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md)).

## Related docs

[LouisAgent.Web.Evals](LouisAgent.Web.Evals.md) · [LouisAgent.Evals.Contracts](LouisAgent.Evals.Contracts.md) ·
[Run an eval](../guides/run-an-eval.md) · [Test projects](tests.md)

---
[Docs index](../README.md) · Related: [Projects](README.md) · [Plans](../plans/README.md)
