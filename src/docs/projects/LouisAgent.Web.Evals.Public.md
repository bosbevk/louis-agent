# LouisAgent.Web.Evals.Public — design

> **Kind:** Razor library (`net11.0`, runs in the browser) · **Path:** `src/web/LouisAgent.Web.Evals.Public/` ·
> **References:** LouisAgent.Web.Evals · **Used by:** LouisAgent.Site, LouisAgent.SiteFramework
> **Also shows:** `activity`, `sequence`

![What a site needs to show one of its runs in public: the page that explains the evals and shows the run, the run it publishes, read from its own files, the check that run passes first, and the public addresses of its conversations](diagrams/LouisAgent.Web.Evals.Public.svg)

## Purpose

This project lets a site show one real run of its own agent to any visitor, read-only. The live sites run no
evals, so a run can't be fetched from them the way the admin's pages fetch one. Instead a person picks a run, copies
it into the site's own files as `evals/{eval}.json`, writes a short note beside it, and publishes it with the site.
This project reads that file back, checks it holds nothing a stranger shouldn't read, and draws it on the site's
Evals page at `/evals`, under a plain explanation of how an agent is tested. Each of the run's conversations opens
on a page of its own, turn by turn, with every mark and the judge's reason.

It sits apart from [LouisAgent.Web.Evals](LouisAgent.Web.Evals.md), the admin's eval pages, so a site can show a
public run without the admin's pages ever reaching its router. It references that project for the parts both
share: a run's records, the seam a run's links are built through, and the parts a run is drawn with.

The doc follows a run from the site's files to a page: how a site takes the project, how the run and its note are
read, how the check reads every field, where a conversation's link goes, how the Evals page draws it all, and how a
conversation's page reads one repeat.

## How it works

### 1. A site takes it with one word

A site names `.PublicEvals("guide", site)` among its areas, with the name of the eval whose run it publishes and a
`PublicEvalsSite`, and `PublicEvalsArea` does the rest. The `PublicEvalsSite` holds two names: the site's own, which
every page's title ends with, and what the site calls the Evals page by its own rule for naming pages. The framework's
site names its pages by their menu names, so it hands in "Evals". louis-agent.dev names a page for what the visitor
gets there, so it hands in "How an AI agent is tested". Both words stay in the library's dictionary, so the library
names no site and a site only picks. Both names are required, not options, since the pages can't be titled without
them (required for existence, ADR 0040).

The area hands the site's router this library's own assembly, `PublicEvalsLibrary`, and never the admin's, so a site
that names only the public evals has none of the admin's pages. It registers the reader of the published run for that
eval, over the site's own files, the public addresses, and the `PublicEvalsSite` the titles are made of. The area has
no link or card in the admin, so it needs no admin frame: a site with no admin can name it. A site that names both
`.Evals()` and `.PublicEvals(eval, site)` has each library's pages once.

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

A page doesn't sort those answers out itself. It asks the reader once, with `ReadAsync`, and gets back a
`PublishedRunResult` that says what the read came to, as a `PublishedRunOutcome`. It is *found*, holding the run and
its note, the note left empty when the site wrote none. It is *none published* when the run's file isn't there, and
then the note isn't asked for. And it is *unreadable* when the site failed when asked, when it took longer than its
client waits, when the site couldn't open a file or wasn't allowed to, or when either file isn't what it should be.
A wait the client gave up on comes as a cancellation that carries a `TimeoutException`, and only that one is read as
unreadable. A read the caller called off itself is the caller's, so it comes through as it is, and nothing wider is
caught. So both public pages tell "no run" from "couldn't read it" by the same answer, and neither holds its own copy
of the rule.

![The published run read: a page asks the reader once, the reader opens the run and its note, each one file under the site's evals folder, by its path through the site's files, and answers found, none published or unreadable](diagrams/LouisAgent.Web.Evals.Public-sequence.svg)

### 3. The check reads every field

A published file can be downloaded whole, not only what a page draws, so `PublishedRunCheck.FindProblems` reads
every field of the run before it is published, and every field of the note beside it too. It writes each as its
JSON with the run's own options, the shape the file has, and walks every value, so a problem in the note is found
at `commit` or `why` the same way. Each string is asked four questions. A flip's note is a problem whatever it says,
since it is a person's internal words; the flip itself is fine and says only that the judge was overruled.

A key is a problem, and the check knows the keys the framework's programs hold. The first kind is a key that starts
the way its service writes them: Anthropic's `sk-ant-`, GitHub's `ghp_`, `github_pat_`, `gho_`, `ghu_`, `ghs_` and
`ghr_`, Notion's `ntn_` and `secret_`, Tavily's `tvly-`, Resend's `re_`, Google's `AIza`, or a bearer token. Such a
start counts only where a word starts, with no letter, digit or underscore right before it, so the `re_` inside a
test's name such as `Architecture_NoFileInCore_…` is only part of that name. It must then be followed by a secret of
at least sixteen key characters (`ShortestKey`). The second kind is a setting that holds a secret, given such a
value after a colon or an equals sign: `ApiKey`, `x-api-key`, `NotionApiToken`, `GitHubToken`, `ClientSecret`,
`AuditHashKey` or `VisitorSalt`. Each name is written out whole rather than matched by its ending, because an ending
such as `Token` is also a plain word in code, as in `cancellationToken: cancellationToken`. The third kind is a
password inside a value, as the test of the committed settings files looks for one: a connection string's
`Password=` or `Pwd=` followed by a value, or an address whose user carries a password, as
`scheme://user:password@host`. An address with a user and no password, such as `ssh://git@github.com`, isn't a key,
and its user isn't taken for an e-mail address either.

An e-mail address is a problem unless it is at `example.com` or a name under it. A path to a user's own folder is a
problem: `C:\Users\` either way of slashing, also as a tool's JSON escapes it, or `/home/` followed by a name and
more path, a slash and then a folder or a file that isn't only digits, as in `/home/louis/src`. A folder that leaked
goes on past the user's name, and a user's name can't be told from a site's place by its spelling, so a bare
`/home/morning`, one of louis-agent.dev's own places, isn't a problem, and nor is `/home/demos/2`, the second page of
a place. A bare name is left to the person who reads the run before it is published. Inside a web address, where
`/home/` follows a host's or a folder's name, it isn't a path at all.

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
snapshot, not a live test, and that its figures count this one run, since another run can score differently. It
says the day it ran, the commit and why it was picked when the note says them, and the agent's model and the
judge's. Under that line are the run's figures, each asked of the run's own record: how many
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
`PublicEvalsPart`, as every word on it does. The title's words are two holes, the page's name the site
handed in and then the site's own, so it reads "Evals · louis-agent" on the framework's site and "How an AI agent is
tested · louis-agent" on louis-agent.dev.

![The Evals page: the explainer's bands, the run's band with the snapshot's line and its figures, and the admin's conversations part handed the public addresses](diagrams/LouisAgent.Web.Evals.Public-components-evals-page.svg)

*Decided in:* [ADR 0107](../adr/0107-every-section-has-an-address.md), on a band's address;
[ADR 0125](../adr/0125-a-site-is-configured-framework-components.md), on a page of the framework's controls;
[ADR 0132](../adr/0132-words-come-from-a-dictionary-factory.md), on the page's words.

### 6. A conversation's page reads one repeat, turn by turn

A row on the Evals page leads to `PublicConversationPage`, at `/evals/run/{conversation}`, or one level deeper at
`/evals/run/{conversation}/{repeat}`. It reads the published run through the same `ReadAsync`, once, so moving to
another repeat changes only the address. The repeat it opens is the conversation's own answer, the one the admin's
page asks too: the repeat the address names, or else the first that failed, since that is the one worth reading
first, or else the first.

The first band names the conversation and says how it went, in the admin's own sentence: passed, failed, or passed
after a person's flip, how many repeats passed, and which repeat is on show. Under it is the way back to `/evals`,
always there, whatever the page found. A site that publishes no run, a run that can't be read, a conversation the
run doesn't hold and a repeat the conversation doesn't hold are each one plain line in that band, beside the way
back, and the page draws no turns. With no run, the line says there is no conversation to show, in this page's own
words. The lines for a missing conversation or repeat are the ones the admin's page shows.

The second band is the repeat, drawn by the admin's own parts. When the conversation was asked more than once, the
admin's `RepeatSwitch` comes first, handed the public addresses as a cascading `IRunAddresses`, so each repeat links
to its public page. Then a `TurnCard` per turn: what was asked, the tool calls folded away, the answer, what it cost
and each mark with the judge's reason. The page hands the cards no flip, no undo and no history of runs, so no mark
offers Flip or Undo, a flipped mark says only that a person overruled the judge and never shows the person's note,
and nothing says "you". The admin's copy of a conversation isn't drawn here. The last band is the repeat's figures:
how long it took, what the agent's turns cost, and the facts and criteria met, named and said by the admin's own
words, as the Evals page's figures are.

Each band has an id, as on the Evals page, so a link can point into the page, and a name in words, which a
layout's list of the page's places shows: the figures' band, which has no topic, gives its title as that name. The conversation and each of its
repeats have an address of their own, but its bands don't get addresses of their own beneath it, since `SiteAddresses` gives places only to
pages whose route takes no parameter. So the address bar stays on `/evals/run/{conversation}` while the visitor
scrolls or picks a band in the index: the index's links are the bands on this page, `#the-turns`, which only
scroll, and the frame writes no place into the bar on a page the site's addresses can't read. The page's title names the conversation and ends with the site's name, as in
"guide-pricing, a conversation the agent was tested on · louis-agent", and its description for search comes
from `PublicEvalsWords`, with the band headings and the way back.

![A conversation's public page: the first band with how it went and the way back, the turns band with the admin's repeat switch and turn cards handed the public addresses and no flip, and the repeat's figures](diagrams/LouisAgent.Web.Evals.Public-components-conversation-page.svg)

*Decided in:* [ADR 0107](../adr/0107-every-section-has-an-address.md), on a conversation's and a repeat's address;
[ADR 0123](../adr/0123-ask-the-type.md), on which repeat opens and how a figure is said;
[ADR 0125](../adr/0125-a-site-is-configured-framework-components.md), on a page of the framework's controls.

## Structure

The place to look things up.

```
src/web/LouisAgent.Web.Evals.Public/
├── PublicEvalsArea.cs     # .PublicEvals(eval, site): the router's pages, the reader, the addresses, the site
├── PublicEvalsLibrary.cs  # the assembly the router is handed
├── PublicEvalsSite.cs     # the site's name and what it calls the Evals page, which the titles are made of
├── _Imports.razor         # the folders the page uses
├── Pages/                 # PublicEvalsPage: /evals, the explainer and the published run; PublicConversationPage: a conversation, turn by turn
├── Words/                 # PublicEvalsWords, and Parts/PublicEvalsPart: every word on the page
├── Runs/                  # PublishedRun, PublishedRunNote, PublishedRunResult, PublishedRunOutcome, SiteFilesOverHttp, PublicRunAddresses: the run read, and its links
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
note read whole, each asked for by its plain path, a missing file as none, and a file that isn't a run refused,
and a page's read, which finds the run and its note, is none published with no file and asks for no note then, and
is unreadable for a site that fails or a file that isn't a run. It holds the browser's files over a stub of the site (`SiteFilesOverHttpTests`): a file read back, each part of a path
escaped into the address, a missing file as none, a site that fails, and a client with no address. It holds the addresses (`PublicRunAddressesTests`), and the check (`PublishedRunCheckTests`), which
puts each kind of finding in every string field of a run and finds it there, finds a flip's note, hands back every
problem at once, and finds nothing in a clean run that comes close to each.

The page is held with bUnit over a stub of the site (`PublicEvalsPageTests`): each band's id, the four tiles, the
snapshot's line with and without a note, the figures as the run's own answers, the rows linking to public addresses
with nothing that flips, the rows' own words holding no colon, a flipped conversation said as a person's flip with no "your" among the conversations, a site
with no run, and a run that can't be read. A conversation's page is held the same way
(`PublicConversationPageTests`): each band's id, each band named in words in the page's index, the ask, the answer, the marks and the judge's reasons drawn, the
repeat switch linking each repeat's public address, the first failed repeat opening when none is named, nothing to
press that flips, undoes or copies, no flip's note and no "you" or "your", no colon in the page's own words on a
flipped repeat or a failed one, the way back to `/evals`, a conversation
or a repeat the run doesn't hold, a site with no run, and the page's description for search. `PublicEvalsWordsTests` holds that every
part has its words, the page's name a site's menu shows among them, that none holds a colon or a semicolon, the description's length and how a day is written.

## Limits and plans

louis-agent.dev names it, with the guide's run ([LouisAgent.Site](LouisAgent.Site.md)), and the framework's site
with the framework Orbi's ([LouisAgent.SiteFramework](LouisAgent.SiteFramework.md)). It is not a package
([ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md)).

## Related docs

[LouisAgent.Web.Evals](LouisAgent.Web.Evals.md) · [LouisAgent.Evals.Contracts](LouisAgent.Evals.Contracts.md) ·
[Run an eval](../guides/run-an-eval.md) · [Test projects](tests.md)

---
[Docs index](../README.md) · Related: [Projects](README.md) · [Plans](../plans/README.md)
