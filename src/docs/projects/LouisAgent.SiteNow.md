# LouisAgent.SiteNow — design

> **Kind:** library (`net11.0`) · **Path:** `src/site/LouisAgent.SiteNow/` · **References:** LouisAgent.Web,
> LouisAgent.Api, and ASP.NET Core as a framework reference · **Used by:** LouisAgent.SiteApi and
> LouisAgent.SiteFrameworkApi, the hosts of louis-agent.dev and framework.louis-agent.dev
> **Also shows:** `deployment`

![The /now report, and its parts: the route, the cache, the two sources and the readers, with its one setting and its words](diagrams/LouisAgent.SiteNow.svg)

## Purpose

Both sites have a `/now` page. It is the project's public work log: what we're busy with, what shipped in the last
three weeks, and where the roadmap is going next. Each site's host makes it live from two things it reads on GitHub,
and this library is how it does that.

The first is the public work feed, `public-work.json`, a file in this library's own folder. A person keeps it, in the
pull request that starts, pauses or finishes a piece of work, so its words are written for a visitor. The work itself
is planned in a private repository, and nothing from there reaches the page but what someone wrote in the feed. The
second is the commits on `main`. Each names its item in its scope, as in `feat(f172): …`, and that is how the page
knows which day an item was last worked on.

The report itself, and the board that draws it, belong to the framework's web, in
[LouisAgent.Web](LouisAgent.Web.md). This library fills the framework's records from our own feed, so it stays in
`src/site` beside the hosts that use it, out of the framework's packages.

The rest of this doc follows one visit to `/now` from the outside in: how a host takes the library, the route the
page asks, the cache in front of the sources, one round of reading them, and how the report is made.

## How it works

### 1. A host takes it with one line

Each site's program adds the library on its builder, beside its other parts:

```csharp
.SiteNow()
```

`SiteNow`, in `Hosting/NowPart`, binds the host's `Now` settings and registers the rest through the builder's
services. There's one `NowCache` for the host's whole life. There are the two readers it asks, `PlanningRepo` for the
feed and `GitHubRepo` for the commits, each over an `HttpClient` of its own. And there's the route, added through the
builder's routes door, so it lands on the API's group in the routes stage ([LouisAgent.Api](LouisAgent.Api.md)). The
host's own `TimeProvider` is used when it has one, and the system's otherwise, so the cache and the rest of the host
read the same time.

The client that lists the commits says who it is. Its `User-Agent` names our product, the repository's address, and
that it reads the public commit history for the `/now` page. GitHub asks for that, and it never passes for a browser
(ADR 0038). Both clients live as long as the host, so their connections are renewed every fifteen minutes, as
Microsoft advises for a long-lived client, to follow a change of GitHub's addresses.

The host owns those clients. Each is a singleton the host's container makes, held under its reader's own type as its
key, so no other part that asks the host for an `HttpClient` is handed one of them. Since the container made them, it
disposes them when the host shuts down. A reader only uses the client it's handed and never disposes it, as
Microsoft's guidance on dependency injection asks of a class given a disposable. The same holds in a test, which
hands a reader a client over a fake handler and keeps it its own.

*Decided in:* [ADR 0137](../adr/0137-a-host-composes-through-one-builder.md),
[ADR 0139](../adr/0139-a-hosts-settings-are-options-appsettings-their-defaults.md),
[ADR 0038](../adr/0038-the-browser-says-what-it-is.md);
[Microsoft's HttpClient guidelines](https://learn.microsoft.com/dotnet/fundamentals/networking/http/httpclient-guidelines)
and [its dependency injection guidelines](https://learn.microsoft.com/dotnet/core/extensions/dependency-injection-guidelines#disposal-of-services),
read 2026-11-30.

### 2. The page asks its own host

The page in the visitor's browser never talks to GitHub. It asks its own host for `GET /v1/site/now`, beside the
sites' other open routes. The route is marked open, so the key check lets a visitor through, and the API's error
shape holds for it too.

![Where it runs: each site's host is the only caller of GitHub, and the page asks its own host](diagrams/LouisAgent.SiteNow-deployment.svg)

The handler, `NowHandlers.ReportAsync`, is a named method that returns typed results. It asks the cache for the
report. With one, it answers 200 with the report, written with the report's own options, `NowJson.Options`, the same
ones the page reads it with. Those options refuse a field the page doesn't know and a field that's missing, so the
host and the page can't drift apart without a test seeing it.

With no report, the handler answers 503 in the API's own error shape, with the words "The project status couldn't be
read yet, so there is no report of what we're busy with. Try again in a few minutes." A report is never made up. What
the page shows then is the page's side, in [LouisAgent.Web](LouisAgent.Web.md).

![A visitor opens /now: the page asks its host, which answers with the report it keeps at once and reads GitHub behind the visitor once its wait has run out](diagrams/LouisAgent.SiteNow-sequence.svg)

*Decided in:* [ADR 0039](../adr/0039-api-routes-under-v1.md), [ADR 0045](../adr/0045-typed-answers-and-a-shared-contract.md),
[ADR 0051](../adr/0051-flat-conditionals-and-named-endpoints.md).

### 3. The cache in front of the sources

GitHub is slow next to memory, and it limits how often an address may call it. So the host keeps the report and
answers every visitor from memory. Only an ask that comes after the wait has run out reads GitHub. That's the
Cache-Aside pattern: look in the cache first, and fill it from the source on a miss.

![One ask for the report, step by step: the wait, a kept report answered at once with a refresh behind it, the one round a visitor with none waits for, the two sources, and the 200 or the 503](diagrams/LouisAgent.SiteNow-flow.svg)

The cache holds two entries. The first is the last good report, kept with the moment its round ended. It never runs
out, and it's set never to be pushed out. The second is the wait, which runs out when GitHub may be asked again.
That's fifteen minutes after a round ends, `NowCache.KeptFor`. The wait counts from the end of the round, not its
start, since a round reads page after page of commits, one call after another. A round that took longer than fifteen
minutes would otherwise leave a wait that had already run out, and the next visitor would start another round at
once.

Once the cache holds a report, nobody waits for GitHub. A visitor who comes after the wait has run out gets the
kept report at once, and the cache starts one round behind them, in the background, to refresh it. That's
stale-while-revalidate, the idea HTTP caches name in RFC 5861: serve what you have, and fetch the new one behind it.
The next visitor after that round ends gets the new report. Only a visitor who finds no report at all, because no
round has ever read one, waits for the round to answer.

One round runs at a time. A round, whether a first read or a refresh, is one task the cache keeps, and a visitor
decides what to do behind a small gate: with the wait still on, the kept report; with a report kept, that report at
once, and a round started only if none is out already; with no report, the round that's out, or a new one. So
visitors who come together cost one round, not many, and a visitor with no report who comes while another's round
is out simply waits for that same round. Their request's cancellation lets them stop waiting on a round another
visitor started. A round they started themselves runs on and answers them.

A round never runs on a visitor's cancellation. It runs on a token the cache owns, so a visitor who closes the tab
can't cut the round off part way and leave the next visitor to start it all again. Each call is still bounded by
the client's own timeout, and only the cache going away stops a round, when the host disposes it. A round stopped
that way ends there: it logs nothing and sets no wait, since the cache is going and GitHub didn't fail. Only when one
source had already failed by itself is that failure still logged.

The two sources don't weigh the same when one fails. The feed is the report, so when it can't be read the round
fails, and the last good report stays as it was. The commits only add the days. So when they alone fail, the round
still makes a report from the feed, marked with `GitHubActivityAvailable` as false, and the page says that recent
activity is missing. A commits call that times out counts the same as one GitHub refuses.

Either failure waits. So when GitHub is down, an outage costs one round in fifteen minutes, not one a visitor. Every
kind counts: a refusal or a server error, a network that's down, a call that timed out, a feed that isn't the JSON it
reads, or something nobody planned for, such as a commit GitHub sends with no message. Each is logged at Warning
through `ILogger`, with when GitHub will be asked again and the reason.

When GitHub says its rate limit is spent, the wait runs until the limit resets, if that's later than fifteen
minutes after the round ended. Part 4 says how that refusal is read. So the cache doesn't ask while a call would
only be refused again. When the feed failed in the same round, the feed's failure decides instead, whichever of the
two failed first. The cache then waits the fifteen minutes and logs the feed's reason, since without the feed there's
nothing new to show. GitHub may then be asked again before its limit resets.

The cache keeps its own memory, a `MemoryCache` of its own rather than the host's shared one. Nothing the host sets
on its cache, such as a size limit, can then push the report out. That memory runs on the time the cache is given,
through a small adapter, `CacheClock`, so an entry runs out by the same clock the cache reads, in a host and in a
test that moves a fake time. The cache owns that memory, its token and the round that may be out.

When the host shuts down, it disposes the cache, and the cache lets go in an order that never hurts a visitor
still waiting. It closes the gate first, so no round can start after that, then stops the round that's out and waits
for it to end, since the round writes to the memory. Only then does the memory go, then the token. A visitor waiting
on a first read when that happens gets no report, the 503 of part 2, rather than an error. The cache can be let go
both ways, as Microsoft's guidance on implementing `DisposeAsync` advises a class to be ready for: asynchronously,
as the host's container does, and synchronously, for a host that only knows `IDisposable`. Letting go a second time
does nothing, and a visitor who comes after the cache has gone is told so with an `ObjectDisposedException`, as
.NET's design guidelines ask of a member that can't be used after disposal.

When no round has ever read a report, there is none, and the route answers 503, as part 2 says.

*Decided in:* [Microsoft's Cache-Aside pattern](https://learn.microsoft.com/azure/architecture/patterns/cache-aside),
[RFC 5861's stale-while-revalidate](https://www.rfc-editor.org/rfc/rfc5861#section-3),
[Microsoft's guidance on implementing DisposeAsync](https://learn.microsoft.com/dotnet/standard/garbage-collection/implementing-disposeasync)
and [the dispose pattern's design guidelines](https://learn.microsoft.com/dotnet/standard/design-guidelines/dispose-pattern),
read 2026-11-30, [ADR 0046](../adr/0046-dates-are-utc.md).

### 4. One round of reading

A round reads the feed and the commits at the same time, both from the repository `bosbevk/louis-agent` on its branch
`main`.

`PlanningRepo` reads the feed, one file, raw from `raw.githubusercontent.com`. It sends no token and no credentials.
Work and milestones come out of that one read, so a report never mixes two versions of the feed.

`GitHubRepo` lists the commits through GitHub's REST API, at `api.github.com`. It asks for every commit since
midnight UTC on the first of the last 21 days, a hundred to a page, newest first. It reads page after page while a
page comes back full, and stops at the first page with fewer than a hundred. It reads 50 pages at most,
`GitHubRepo.MostCommitPages`, about twice what three weeks took when it was measured, so a round stays bounded even
if GitHub kept sending full pages. Should it reach that bound, it keeps the newest commits it read and logs at
Warning that it stopped. Each call asks for GitHub's own media type and the API's version `2022-11-28`. Of each
commit it keeps only two things: the first line of its message, its subject, and the day it was committed, in UTC.
A commit that came in through a merge keeps the day it was made on its branch, the day the work was done.

GitHub allows an address 60 calls an hour without a token, counted per address. Three weeks of commits took about 24
calls to list when it was measured, so a host can't refresh every fifteen minutes on that alone. That's why the
host takes an optional read-only token, `Now:GitHubToken`. With it, the calls that list the commits carry the token
as a bearer token, and they count against the token's own limit, which GitHub sets at 5,000 an hour for a personal
token. Unset, GitHub is read as anyone reads it.

The token is guarded. `NowOptions` is a record, and a record prints every property, so it prints only whether a
token is set, never the token, and it can't reach a log that way. Blank or missing, there's no token, and the value
read is trimmed of spaces.

GitHub refuses with a 403 or a 429 when the hour's calls are spent, and says so with `x-ratelimit-remaining: 0`. It
gives the reset in `x-ratelimit-reset`, in seconds since the epoch in UTC, and asks a client not to call again
before then. `RateLimit.TryRead` reads exactly that: one of those two codes, nothing left, and a reset it can read.
Such a refusal throws `GitHubLimitedException` with when the limit resets, and the cache waits for it. That
exception is an `HttpRequestException`, since a refused call is a failed request. A refusal that doesn't say both
headers isn't a spent limit, and fails like any other answer that isn't a success.

*Decided in:* [ADR 0041](../adr/0041-json-through-records-by-hand-only-for-bytes.md);
[GitHub's rate limits](https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api) and
[its list of commits](https://docs.github.com/en/rest/commits/commits#list-commits), read 2026-11-30.

### 5. The feed becomes the report

The feed is a list of rows, each a `PlanningRow`. A row says what kind it is, a feature, a fix, a cleanup or a
milestone, with its id, its name and one of three statuses: *Not started*, *In progress* or *Done*. The rest depends
on the kind. Open work has a phase and perhaps a number of children, finished work its day, and a milestone its number,
when it's expected and the ids of its work. Any row may have a *Detail*, a sentence or two for the visitor.

`PlanningFeed` checks every row before anything is shown. An empty file, a row with no name, a status it doesn't
know, or an id that isn't one of ours refuses the whole feed, so the cache keeps the last good report rather than
show half of one. What passes is a `PlanningCopy`: the work and the milestones.

`PlanningCopy.ToReport` then turns the copy and the commits into the framework's `NowReport`, dated the moment its
round ended. It's a plain function, with today handed in rather than read from a clock, so it's tested with no network
and no time that moves. The three weeks are `RecentDays`: today and the twenty days before it, 21 days in all.

`ItemId` knows what an id is: a feature `F169`, its child `F169.4`, a cleanup `CL68` or a fix `FX220`. It knows which
ids are an item's own parts too, so `F169.7` belongs to `F169`, and `F16` has nothing to do with `F169`. Nothing else
compares the text of two ids. They're read with plain string methods, not patterns (ADR 0057).

**What shipped lately.** The done rows of the last 21 days are grouped by day, newest first. A day lists its features
and cleanups, then its first two fixes in the feed's own order, and counts all its fixes, so the fixes a visitor would
care about go first in the file. A closed parent's own row is left out when one of its children landed in the same
weeks, since the children's rows already show that work.

**A headline.** `HeadlineReader` cuts a row's name, after its id, down to the few words a visitor reads, so a tile says
"Flat has no depth" and not the whole sentence. It cuts in three steps. First it takes the words before the first colon
or semicolon, or before an aside's opening bracket if that comes sooner. Then it drops the note that follows a comma:
a clause that says the item is the parent, that it closed, that its children are done, or that names another item.
A comma that belongs to the headline, as in "The card, the brand and the close", stays. Last, it keeps the headline
to 60 characters, `HeadlineReader.Limit`, what a tile's title holds. A longer one ends at its last whole clause that
fits, and only when its first clause alone is too long, at its last whole word.

**A detail.** `NowDetailReader` fits a row's *Detail* to the board. It drops a leading "Now, ", turns a colon or a
semicolon into a full stop, and cuts a note longer than 180 characters at its last whole word, with "…" after it.

**What each commit was for.** A commit's scope names its item, as Conventional Commits writes a subject:
`feat(f169.7): …`. `Commit.Scope` reads the type as the letters before the bracket, the scope between the brackets,
and a colon after it, with an optional `!` before the colon. It reads the scope upper-cased, as an id is written. A
subject with no scope, a merge, or a scope that is no item's id, such as `docs(roadmap)`, names none. `CommitScopes`
then keeps each named item's latest day, whatever order the commits come in.

**What we're busy with.** The current milestone decides, not what happened lately. That's the first milestone in
progress, by its number. Its row's *References* names the ids of its work, in the order the board shows them. Each id
is folded to the open row that holds it: `F106.3.3` and `F106.2` both become F106's row, and F106 is listed once, where
it's first named. An id with no open row is left out, so open work shows only when the current milestone names it. With
no milestone in progress, nothing is busy.

Each busy item then carries four things. The last day it was worked on is the newest day in the last three weeks
that it or one of its parts was done, or that a commit's scope named it or one of its parts. With no work in those
weeks it has no day. Its parts come only from the number of children its row states: that many are planned, and the
parts in are its direct children, one level down, with a done row anywhere in the feed. So a finished child needs a
row of its own, or the count is one short. Its phase is the row's own, read once as the framework's `WorkPhase`, and
a word that's no phase gives none rather than an error. And its detail says where the work is.

**Where it's going.** The current milestone is the one the busy work belongs to, so the report names it on its own,
as its `CurrentMilestone`, and the board's busy heading says it, with when it's expected in the feed's own words. The
report's milestones are the ones after it, in number order, that haven't started or have started too, since two can be
in progress at once. A finished milestone isn't listed, and the current one isn't repeated under the board. A
milestone may carry a short description from its row's *Detail*, and the board says it beside when the milestone is
expected.

![The interface design: the part a host takes, the route, the cache, the two sources and the copy that makes the framework's report](diagrams/LouisAgent.SiteNow-interface.svg)

*Decided in:* [ADR 0057](../adr/0057-regex-is-the-last-option.md), [ADR 0123](../adr/0123-ask-the-type.md),
[ADR 0040](../adr/0040-records-for-values-classes-for-things.md).

## Structure

The place to look a file up.

| Path | What's in it |
|---|---|
| `public-work.json` | The public work feed: the rows both sites show, read from `main` |
| `Hosting/NowPart.cs` | `SiteNow()` on the builder: the settings, the cache, the two readers with their clients, and the route |
| `Hosting/NowEndpoints.cs`, `NowHandlers.cs` | `MapSiteNow`, `GET /v1/site/now` open to anyone; the handler, the report or a 503 |
| `NowCache.cs`, `CacheClock.cs` | The cache, kept fifteen minutes and refreshed behind the visitor, one round at a time, with its own memory on the time it's given; let go both ways |
| `NowOptions.cs` | The one setting, `Now:GitHubToken`, printed only as whether it's set |
| `GitHubRepo.cs` | The commits of the last three weeks, paged |
| `GitHub/` | GitHub's answers as records (`GitHubCommit`, `GitHubCommitDetail`, `GitHubSignature`, read with `GitHubJson`), `RateLimit` and `GitHubLimitedException` |
| `Reading/` | `RecentDays`, `ItemId` and `HeadlineReader` |
| `Reading/Planning/` | The feed: `PlanningRepo` reads it, `PlanningRow` is a row, `PlanningFeed` checks them, `PlanningCopy` with its `PlanningWorkItem` and `PlanningMilestone` makes the report, and `NowDetailReader` fits a detail |
| `Reading/Commits/` | `Commit` and `CommitScopes` |
| `Messages/` | Its words as enum templates (ADR 0009): `NowLogMessage.DataUnread` and `NowLogMessage.CommitsCutShort` with their holes, `NowErrorMessage.RateLimitSpent`, and `NowUserText.NoReportYet`, the 503's words |

The report's records, `NowReport`, `BusyItem`, `ShippedDay`, `ShippedItem` and `Milestone`, with `NowJson`, are in
`LouisAgent.Web`'s `Now/` folder.

## Configuration

One setting, optional. `Now:GitHubToken` is a read-only GitHub token, bound from the host's `Now` section and sent
only on the calls that list the commits. It goes in each site's user secrets, `louis-agent-site` and
`louis-agent-framework`. In the compose file each service reads it from its own secrets file, which
`docker/settings.ps1` writes from that store. In Azure the release script carries it as the vault secret
`now-github-token`, one both apps share, and an app gets it only when the vault holds it. Unset, `/now` still works,
reading GitHub as anyone does. [Setup](../SETUP.md) lists it with the other secrets, and the sites'
[config README](../../site/config/README.md) says where it goes.

## Extending it

To change what the page says, change `public-work.json`. No code changes, and the page follows once the change is on
`main`. The feed is public, so a row never holds anything private.

A new field in a row is a property on `PlanningRow`, passed on by `PlanningFeed`. What the page shows of it is a
record in `LouisAgent.Web`'s `Now/`, since the framework owns the report and the board. The repository and the branch
are constants in `PlanningRepo` and `GitHubRepo`.

## Tests

The tests are in `src/tests/site/LouisAgent.SiteNow.Tests`, on NUnit, in folders that mirror the library's.

`PlanningRepoTests` hold the feed. One read supplies the work and the milestones, a milestone's detail reaches the
report, a later milestone in progress stays among the coming ones, and an empty or malformed feed, or an id that isn't
ours, is refused. One of them reads the published `public-work.json` itself, so a row the page can't read fails before
it's merged. `FakePlanning` plays the feed for the other tests.

`PublicWorkTests` hold the published feed to the rest of the repository, so it can't quietly fall behind. Every fix the
[fixes table](../fixes/README.md) says is done, from FX308 on, has its Done row in the feed. And the note on an open
row never names an item the feed says is done. Such a note says in words what is in, so an id in it is always work
still to come.

On a pull request, CI asks one more thing in its step *The /now page's rows*: each item named in a commit's scope or
in the title's has a row. Scopes with commas ask for each item, and a range such as `fx422-424` asks for its two ends.
A parent is content with a row for one of its parts. A scope that names no item, such as `guide`, asks for nothing. A
title changed after the last push is read again on the next one.

`HeadlineReaderTests` hold a long row ending at its last whole clause, a long first clause at its last whole word, and
a short one staying whole. `ItemIdTests` hold a child as one level down only. `CommitScopesTests` hold a scope naming
its item, a subject with no item naming nothing, and an item keeping its latest day.

GitHub's API is faked by `FakeGitHub`, a handler that serves pages of commits and records every call. `GitHubRepoTests`
hold the commits paged, the paging stopped at its bound with what was read kept, a commit as its first line on its day
in UTC, a spent limit read with its reset, a 403 with calls left as a plain failure, the token on the commit calls
only when there is one, and a failure that never says the token.

`NowCacheTests` move a fake time, and some hold the fake's calls until the test lets them through, so a test can ask
while a round is still out. They hold one round in fifteen minutes, the report made by the readers, a report made from
the feed alone when GitHub refuses the commits, answers with an error or times out, the last good report kept when the
feed fails, no call before the limit's reset and one after it, the feed's failure setting the wait when both fail, and
no report when none was ever read. They hold the refresh behind a kept report: a visitor past the wait answered at
once while GitHub is still answering, and many such visitors starting one refresh. They hold the one round too, two
visitors with no report costing one round, and that a visitor who leaves doesn't stop the round. A server error, a
timeout and a failure nobody planned for each set the wait. A round that takes longer than fifteen minutes counts its
wait from its end.

`NowCacheDisposalTests` hold how the cache is let go. Disposing it stops a refresh still out, and waits for a first
read still out, whose visitor then gets no report rather than an error; the fake there holds its answer past the
cancellation, so the test sees the cache wait for the round to end. Letting it go asynchronously does the same.
Letting it go while a visitor starts a refresh never leaves a round behind it. A round stopped that way logs nothing.
And once the cache is gone, a visitor is told so.

`NowOptionsTests` hold the token read and trimmed, a blank setting as none, and the token never written out.

`Hosting/NowHandlersTests` hold a 200 with the report in its own JSON, its body as the page reads it, a report from
the feed when only GitHub's commits are down, and a 503 in the API's error shape when both sources are.
`Hosting/NowPartTests` hold one cache for the host, the reader's client let go when the host shuts down, the token
taken from the `Now` section, the route added in the routes stage, and the route as `GET /v1/site/now` open to anyone.
`Messages/NowMessageHolesTests` hold the log lines' holes.

## Limits and plans

A person keeps the feed, so the page is only as right as its last edit. The tests and CI catch a finished fix with no
Done row, an open note that names work the feed says is done, and an item with no row whose id is in a commit's scope
or a pull request's title. They can't know that work was paused, that a date moved, that a feature was finished with
its row still open, or that the plan changed. Those are still a person's to write down.

Without a token, the commits alone can spend an address's 60 calls an hour in under three refreshes, since three
weeks of commits took about 24 calls when they were measured. The cache then waits for the reset and shows the last
report, so the page stays up but falls behind. The token removes that.

GitHub's page on rate limits doesn't say whether a raw file counts against the REST API's limit. A raw file's answer
carries no `x-ratelimit-*` headers, so by its headers it sits outside that limit, and it carries
`cache-control: max-age=300`, so GitHub may hand out a copy of a file up to five minutes old. Put together with the
fifteen-minute wait, a merge reaches the page within about twenty minutes, plus the time a round takes. It shows
only once a visitor has come after the wait: that visitor still gets the older report and starts the refresh, and
the visitors after the refresh ends see the merge. It isn't known whether the two sites' apps
in Azure share one outbound address. Each host keeps a cache of its own, so the two sites may show reports read up
to fifteen minutes apart.

## Related docs

[LouisAgent.Web](LouisAgent.Web.md) · [LouisAgent.SiteFramework](LouisAgent.SiteFramework.md) ·
[LouisAgent.Site](LouisAgent.Site.md) · [LouisAgent.Api](LouisAgent.Api.md) ·
[14 · Reliability](../learning/14-reliability.md)

---
[Docs index](../README.md) · Related: [Projects](README.md) · [Plans](../plans/README.md)
