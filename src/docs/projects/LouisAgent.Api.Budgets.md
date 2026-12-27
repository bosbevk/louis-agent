# LouisAgent.Api.Budgets — design

> **Explanation.** How a host keeps the budgets its admin sets, adds up what was spent, and serves both behind the
> admin key, and a visitor their own day by their session. **Elsewhere:** what a budget is, its check and its
> wire, in [LouisAgent.Api.Contracts](../../hosts/LouisAgent.Api.Contracts) (`Budgets/`); the store it sits beside,
> for chats, in [LouisAgent.Api](LouisAgent.Api.md).
> **Kind:** library (`net11.0`) · **Path:** `src/hosts/LouisAgent.Api.Budgets/` · **References:** LouisAgent.Api

![What a site's API takes for its budgets: one seam for keeping them, in memory or MongoDB, what was spent, and the routes](diagrams/LouisAgent.Api.Budgets.svg)

## Purpose

A budget is a limit an admin sets on what the agent may spend: who it is for (everyone, the site's visitors, or each
visitor), what it covers (a chat, a task, a run, a day or a month), how many US dollars, when it warns on the way, and
what it does at the limit. A site's API program takes this library to keep those budgets, show an admin what has
been spent beside them, and let them be set over its own API.

Today it holds four things: one seam that lists, saves and removes budgets, with a store that keeps them in this
process's memory and one that keeps them in MongoDB; what has been spent, from the ledger; the routes an admin
uses; and the check the engine asks before each model request. The doc walks a budget being saved and listed, says
why the seam is shaped as it is, then how MongoDB keeps a budget, how the spending is added up, how the routes refuse
a budget before they keep one, and how the check reads a budget against what was spent, and ends with the lookup
tables.

## How it works

### 1. One seam, a store per need

Whoever needs the budgets asks `IBudgetStore`, and never knows where they are kept. That's the shape the API's
session store already has: one interface with a store for each need, so a test and a host with no database keep
budgets in memory, and a host with a database keeps them there, with nothing that reads a budget changing.

![The classes: the store's seam, the store that keeps budgets in memory, and the budget it keeps](diagrams/LouisAgent.Api.Budgets-classes.svg)

The seam asks three things of a store. It lists every budget, by id, so every store lists them in the same order. It
saves one: a new id adds it, and an id it already keeps is changed to the new budget, never kept twice. And it removes
one by id, where an id it never had is no error, so removing twice does no harm.

### 2. A budget saved

The in-memory store keeps a budget under its id. A budget is a record, a value with no identity of its own besides
its id, so saving is one step: the budget takes whatever place its id had, and a second save under the same id
simply replaces the first. Nothing is checked here; whether a budget can be kept is the budget's own question
(`Budget.FindProblems`), asked by whoever hands it over.

### 3. The budgets listed

A list is every budget kept, sorted by id with an ordinal comparison. Sorting there, rather than in whoever reads
the list, means the same budgets come back in the same order from any store, so a page that shows them doesn't jump
about after a restart.

![A budget saved, changed and listed: the second save takes the first one's place, and the list comes by id](diagrams/LouisAgent.Api.Budgets-sequence.svg)

The in-memory store forgets everything when the process stops. That's what a test wants, and what a host with no
database gets.

### 4. Kept in MongoDB

A host that keeps its chats in MongoDB keeps its budgets there too, in a `budgets` collection of the same database.
On Azure that database is the chats' DocumentDB cluster, Azure's MongoDB, which speaks MongoDB's protocol, so the
same driver reaches it and no store of its own is needed.

A budget is kept as a `BudgetDocument`: its id is the document's id, its three choices (who it is for, what it
covers, what it does at the limit) are their wire names, such as `each-visitor`, and its limit and warnings are
MongoDB's own decimals, which the driver writes for a .NET `decimal` since its version 3. A save is a replace by id
with upsert, so the id's place is taken whether it held a budget or not, as in memory. The list is sorted by id in
the query.

Reading a document back turns each wire name into its choice again. A name no choice has means the document was
written by something else, so the store fails loud with the budget's id and the word, rather than hand back a
different budget than the one an admin set.

### 5. What has been spent

Beside the limits, the page shows what has been spent, and `BudgetUse` works that out from a month of the ledger's
records. It adds up today and the month, each twice: by everyone, every request the host made, and by the
visitors, the requests of the sessions the open door let in, which carry its `open-door` service tag. It also finds
the most any one visitor spent today, by adding up each visitor's requests under their day's tag, so a budget for
each visitor can be read against its busiest visitor.

It adds up the way every other reading of the ledger does, with core's `UsageReport.Total`, and it decides what
"today" and "this month" are with core's `UsagePeriod`, by each request's UTC day, the same period the admin's
overview uses. Amounts are in US dollars, the currency the price table prices in. A request nobody could price
isn't counted as free: what was spent stays unknown when there were requests but none was priced, and the reply says
how many requests this month had no price. A period with no requests at all is different: nothing was asked, so
nothing was spent, and it reads 0, the busiest visitor of a day no visitor came too.

A subagent's own requests are counted once. They're in the ledger, and so is the roll-up row their parent wrote for
them, so `BudgetUse` leaves out a record that `UsageRecord.IsRolledUpByItsParent` says its parent's roll-up already
counts. It's the same rule core's running total follows for what is known to be spent, asked of the record in both
places, so the page and a stop's words never disagree about what a delegation cost.

`BudgetUse` reads no file. It's handed the records and hands back the reply, so a test gives it a ledger of its own;
the routes read the month's ledger and call it.

### 6. The routes

A site's API program takes the budgets as one part of its web host, `.Budgets()` in `AddLouisAgent`, as it takes the
evals. The part registers the budgets' services, `AddBudgets`, while `AddLouisAgent` runs, and maps their routes on
the API's group in the routes stage, behind the admin key the API's part read once (F140.2). The services pick the
store. When the API keeps its chats in MongoDB it registers that database as a service, and the budgets take it, so
both live in one database on one setting; otherwise they're kept in memory. They also find the ledger where the host
writes it, in its log folder, or none when the host keeps no ledger. The routes are three, all behind the admin key:

| Route | What it answers |
|---|---|
| `GET /v1/admin/budgets` | Every budget, by id, what has been spent today and this month, and what each budget did today (`BudgetsReply`) |
| `PUT /v1/admin/budgets/{id}` | Adds or changes the budget at that address: `204`, or a `400` with the reasons |
| `DELETE /v1/admin/budgets/{id}` | Removes it: `204`, whether it was kept or not |

A put asks every reason to refuse a budget before it keeps one, and answers each in a sentence an admin can act on. A
body that isn't a budget, read strictly so an unknown scope or a missing field counts, is refused first. Then a budget
whose id isn't the one in its address, so a page can't change one budget by sending another. Then every problem the
budget names about itself, all at once in one answer, the limit, the warnings and a visitor's budget that covers more
than a day. Last, a budget for each visitor on a host with no `Api:Door:VisitorSalt`: with no salt no visitor is tagged, so
such a budget could never be read. Only then is it kept.

![A put, step by step: every reason to refuse a budget asked first, then it's kept](diagrams/LouisAgent.Api.Budgets-flow.svg)

### 7. A visitor's own day

A visitor can see their own limit and what they have used, and the guide's talk shows it at its foot. They ask by
the session the open door opened for them, `GET /v1/sessions/{id}/budget`, beside the session's own routes and with
no key. The door passes it as it passes every call of a session it admitted, and answers for the visitor that
session counted for: `OpenDoor.VisitorTagOfSession` gives that visitor's tag for today. A session the door didn't
open, one opened with the key for no open identity, is no visitor's, and the route says it isn't found. Asking by the
session means nobody reads another's day without that session's id, and nothing new is counted.

The answer, `VisitorBudgetReply`, holds two figures in US dollars. Their limit is the tightest budget that limits each
visitor's day (`Budget.LimitsEachVisitorsDay`, worked out and never sent), or none when no such budget is set. What
they spent is the ledger's requests under their tag today: 0 when they asked nothing, unknown when none of them was
priced, never 0 for unknown.

### 8. The check before each request

The engine asks before every model request whether it may go, through its own seam, `IBudgetCheck`, which knows
nothing of whose budgets they are. `BudgetCheck` answers it for the admin's budgets. `AddBudgets`
registers it twice over, as itself and as that seam, so the turns ask the very check the routes keep up to date.

![The check: the engine's seam, answered from the budgets kept in memory and the host's running total](diagrams/LouisAgent.Api.Budgets-check.svg)

It reads the budgets from the store once, the first time it's asked, and keeps them. A put or a delete on the
routes saves the change and then asks the check to read them again, so a budget the admin has just set is obeyed at
the next request, with no restart.

For each budget, in order of id, it first works out which total that budget reads for this turn (`BudgetTotal`). A
budget's *for* says whose sessions it covers. A budget for everyone covers every session; one for the visitors
covers only the sessions the open door let in, which carry its `open-door` tag, so the admin's own chats are left
alone; one for each visitor covers a session that carries a visitor's day tag. Its *scope* then names the total. A
chat's, a task's or a run's budget reads that chat's, task's or run's own total, so one chat's spending stops no
other. A day's or a month's reads everything, the visitors' together, or the one visitor's day, by its *for*.

It reads that total from the host's running total (`AgentHostContext.Spending`), a lookup rather than a read of the
ledger. What counts there is more than what was spent. An answer that was stopped or broke off has no known cost, so it
counts toward the limit at the most it can have cost, a subagent's too, and it counts the same after a restart. The
check holds the limit and the warnings by that reading, `SpendTally.TowardLimit`. Every amount it hands on is the
other one, `SpendTally.Spent`, the known cost: in a stop, in a warning and in the owner's list of asks. So a budget can
stop a chat whose known spending is still under its limit, and the stop's words and the log's line say why. The figures
on the budgets page and a visitor's own day don't change either, since `BudgetUse` reads known costs from the ledger.
A request on a model with no price still counts nothing.

Each warning the total has passed is given once (`WarningsGiven`): it remembers the budget, the total and the
threshold, so a chat isn't told "80%" at every request after it, and a day's total names its day, so tomorrow's
warning is a new one. A warning says whether it's the visitor's own to see (`Budget.IsTheVisitorsOwn`): a chat's
budget, or each visitor's day, is theirs, while everyone's or all the visitors' day or month is the admin's.

At the limit, a stop budget stops the request, and so does an ask budget until the person who pays says to go on. The
first budget at its limit names the stop, with what is known to be spent toward it, its limit, and, for a day or a month, when it opens again, at the next UTC midnight or on the first of the next month. A
warn budget at its limit doesn't stop: it warns a last time at the whole limit and lets the request go. A host that
keeps no ledger has no running total, and then nothing is stopped. The check says which it is (`Counted`), so the
budgets' list carries it (`BudgetsReply.Counted`) and the budgets page shows a line over the budgets saying they stop
nothing, and the host warns once in its log as it maps the routes, naming `Agent:UsageLedger` and `Agent:LogDirectory`.

As it answers, the check counts what each budget did today for the admin's page (`BudgetsToday`): each warning it
gave and each request it stopped. The list route hands the counts back beside the budgets, as `BudgetToday`, one for
each budget that warned or stopped; a quiet one isn't listed. The counts start again when the UTC day turns, and,
kept in memory, after a restart. They are operational figures, not a record. So the reply also says since when they
were kept, `TodaySince`: the host's start, on the day it started, and nothing on later days, when they cover the
whole day.

### 9. Asks, kept

A budget whose action is ask lets a chat go on past its limit when the person who pays says so. Each chat's ask on
such a budget is a small record, `BudgetAsk`: the chat, the budget, where it stands (waiting, approved or refused),
how many times the chat was given one more of the budget's limit, and when it last asked. There is one per chat and
budget.

Asks are kept through one seam, `IBudgetAskStore`, the budget store's shape again: a store in memory for tests and a
host with no database, and one in MongoDB, a `budget_asks` collection in the chats' database beside the budgets, so a
restart loses no ask and no grant. They are kept by chat beside the budgets rather than inside the chat's own
record, because the owner's list gathers asks from every chat and the session store loads one chat by its id. A
store finds an ask by its chat and budget, keeps one by that pair (a second save takes the first one's place),
lists only the waiting ones, the oldest first, and forgets one once its chat is gone. In MongoDB the pair is the
document's id, `{session}/{budget}`, and the answer is kept by its wire name; an answer nobody knows fails loud with
the ask's id and the word. `AddBudgets` picks the store as it picks the budgets' (`AskStoreFor`) and hands
it to the check.

The check reads a chat's ask for each ask budget that covers it. The budget's limit for that chat is its limit times
one plus the chat's grants, so a $0.10 budget with one grant stops that chat at $0.20, and every other chat still at
$0.10. At that limit the stop says it can be asked (`BudgetReached.Asks`). A visitor's chat, one the open door let in,
then keeps a waiting ask for the owner: a first ask, or again after an approval's grant is used up, its grants kept;
an ask already waiting, or refused, is left as it is, so the owner is asked once. The owner's own chat keeps
nothing, since it goes on at its own word. A stop budget's stop never asks.

A chat learns where it stands by its own id, `GET /v1/sessions/{id}/budget/ask`, beside its other routes, so the
open door passes a visitor's as it passes every call of a session it let in. The route asks the API's one public
seam for a chat, `IChatFacts`, whether the chat is there, whether it's a visitor's and its tags, and asks the check
which ask budget stops that chat now: the first by id at its limit for the chat, as a turn's stop is picked. Nothing
about the budget travels in the address or on the stream, since the check knows. The answer, `BudgetAskReply`, says
one of four things. The owner's own chat at an ask budget may go on (`go_on`). A visitor's stopped chat is waiting
(`waiting`), or was refused (`refused`), or was approved and may go on (`go_on`), even while it is still over its
new limit, as when it had spent more than the budget before the budget was set; the turn it carries on then asks the
owner again. A visitor's chat the owner approved at any ask budget may go on too, since its grant lifted its limit. Anything else has nothing to ask (`none`). A chat that is gone isn't found.

Going on is `POST /v1/sessions/{id}/budget/ask/go-on`. In the owner's own chat it grants one more of the limit of
the ask budget that stops it, kept as an approved ask with one more grant. A grant is given only while a budget
stops the chat, so a second tap is refused with "nothing to go on from" rather than piling up grants. Two taps at
once can't both be given one either: the store adds the grant only while the chat's grants are still the ones read
(`TryGrantAsync`), one conditional update in MongoDB and one step under a lock in memory. A visitor's
chat may go on once the owner approved it; before that the route refuses, saying the site's owner hasn't agreed.
Both refusals are a conflict, 409, in words.

Going on is a permission, not the turn itself. Once it is given, the chat sends an ordinary message with
`carryOn` and no words, and the API's own message route asks the model, in its own words, to carry on from where
it stopped. So the answer runs the one path every turn takes, with its files, its pacing, its save and the budgets'
check, and the budgets library never starts a turn. A `carryOn` sent without the permission does no harm: the check
stops it again at the same budget.

The owner answers behind the admin key. `GET /v1/admin/budgets/asks` lists the asks waiting, oldest first, as
`WaitingBudgetAsksReply`: each ask's chat, its budget, the grants it already had, when it asked, and what the chat has
spent at that budget, which the check works out from the running total (none when the budget has since been
removed). `POST /v1/admin/budgets/asks/{session}/{budget}/approve` gives the chat one more of the limit, so it may go
on, and `…/refuse` keeps it at its limit, its grants as they were. An ask is answered once: answering one that no
longer waits is a conflict, so a second approval can't pile up grants. The store checks that the ask waits and
answers it in one step (`TryAnswerAsync`, a MongoDB `FindOneAndUpdate` whose filter says it waits), so of two
answers at once, two admins' or a double click's, only one is kept. An ask nobody made isn't found. An unanswered
ask stays until its chat is gone: whenever the list or an answer meets an ask whose chat `IChatFacts` no longer
knows, that ask is dropped, and an answer to it isn't found.

## Structure

```
src/hosts/LouisAgent.Api.Budgets/
├── BudgetsStartup.cs             # AddBudgets (AddLouisAgentBudgets by hand), MapLouisAgentBudgets: the store, the routes
├── Hosting/BudgetsPart.cs        # Budgets(), the budgets as a part of a web host (F140.2)
├── BudgetHandlers.cs             # the list, a put's refusals first, a delete; the check told after a change
├── BudgetUse.cs                  # what was spent today and this month, from the ledger's records
├── Asks/
│   ├── BudgetAskHandlers.cs      # a chat's ask routes: where it stands, and going on
│   ├── BudgetAskAdminHandlers.cs # the admin's: the waiting asks, approve, refuse; a gone chat's dropped
│   ├── IBudgetAskStore.cs        # the seam: find, save, answer or grant once, the waiting ones, delete
│   ├── InMemoryBudgetAskStore.cs # asks in this process's memory
│   └── Mongo/
│       ├── MongoBudgetAskStore.cs  # asks in MongoDB's `budget_asks` collection
│       └── BudgetAskDocument.cs    # an ask as the collection keeps it
├── Check/
│   ├── BudgetCheck.cs            # the engine's question before each request, answered from the budgets
│   ├── BudgetTotal.cs            # which total a budget reads for a turn, and when it opens again
│   ├── WarningsGiven.cs          # each threshold warned once per total
│   └── BudgetsToday.cs           # each budget's warnings and stops today, for the page
├── Store/
│   ├── IBudgetStore.cs           # the seam: list by id, save by id, delete
│   ├── InMemoryBudgetStore.cs    # budgets in this process's memory
│   └── Mongo/
│       ├── MongoBudgetStore.cs   # budgets in MongoDB's `budgets` collection
│       └── BudgetDocument.cs     # a budget as the collection keeps it
└── Messages/                     # BudgetMessage and its Holes/
src/tests/hosts/LouisAgent.Api.Budgets.Testing/           # BudgetStoreContract, BudgetAskStoreContract: what every store keeps; KnownChats, the chats a test has
src/tests/hosts/LouisAgent.Api.Budgets.Tests/             # the contract on memory, the document's round trip, the check
src/tests/hosts/LouisAgent.Api.Budgets.IntegrationTests/  # the contract on a real MongoDB
```

| Type | What it is |
|---|---|
| `IBudgetStore` | Where a host keeps its budgets: list, save, delete |
| `InMemoryBudgetStore` | The store that keeps them in memory |
| `MongoBudgetStore` | The store that keeps them in MongoDB |
| `BudgetDocument` | A budget as MongoDB keeps it, by wire names |
| `BudgetMessage` | The budgets' words, such as a stored choice nobody knows |
| `BudgetUse` | What was spent today and this month, by everyone, by the visitors, and by the busiest visitor |
| `BudgetsStartup` | How a site's API takes the budgets: their services, and their routes behind the admin key |
| `BudgetHandlers` | The routes: the list with what was spent, a put that refuses in words, a delete, and a visitor's own day by their session |
| `BudgetCheck` | The engine's `IBudgetCheck`: before each request, every budget that covers the turn against its total, a warning once, a stop at the limit |
| `BudgetTotal` | Which running total a budget reads for a turn, and when a day's or a month's opens again |
| `WarningsGiven` | The warnings given, each threshold once per budget and total, forgotten when the month turns |
| `BudgetsToday` | Each budget's warnings and stopped requests today, started again when the day turns |
| `IBudgetAskStore` | Where a host keeps the chats' asks: find by chat and budget, save, answer or grant in one step, the waiting ones, delete |
| `InMemoryBudgetAskStore`, `MongoBudgetAskStore` | The asks in memory, or in MongoDB's `budget_asks` |
| `BudgetAskHandlers` | A chat's ask routes: where it stands at its ask budgets, and going on, granted for the owner's own chat and approved first for a visitor's |
| `BudgetAskAdminHandlers` | The admin's ask routes: the asks waiting, with what each chat spent; approve or refuse one, once; a gone chat's ask dropped |
| `BudgetAskDocument` | An ask as MongoDB keeps it, under its chat and budget, its answer by name |

## Tests

`BudgetStoreContract`, in `LouisAgent.Api.Budgets.Testing`, holds what every budget store keeps: a saved budget is
listed as it was saved, its warnings too; saving under a kept id changes it; the list comes by id whatever order the
budgets were saved in; and a delete forgets one, an unknown id being no error. It's a static class of checks, not
a fixture, since the store is internal and a fixture NUnit runs must be public, so each store's own public fixture
calls it. `InMemoryBudgetStoreTests` runs it on the in-memory store, each check on a store of its own.
`MongoBudgetStoreTests`, in `LouisAgent.Api.Budgets.IntegrationTests`, runs it on a real MongoDB, a database of its
own per test, dropped after it; it runs where `SESSIONS_MONGO_TEST_URL` names one, the setting the session store's
tests read, and skips itself elsewhere. `BudgetDocumentTests` holds a document's wire names, its round trip, and a
stored choice nobody knows failing loud. The asks have the same three: `BudgetAskStoreContract` (found by chat and
budget, the same pair changed, only the waiting listed, the oldest first, a delete), run in memory by
`InMemoryBudgetAskStoreTests` and on MongoDB by `MongoBudgetAskStoreTests`, and `BudgetAskDocumentTests` for the
document's id, its round trip and an unknown answer failing loud. `BudgetUseTests` hands `BudgetUse` a ledger across two days, two months and
two visitors, with one request unpriced: the day and the month by everyone and by the visitors, the busiest visitor's
day, the unpriced request counted apart, a ledger with nothing priced reading as unknown, never as nothing, and a day
with no requests reading as nothing, never as unknown.
`BudgetRoutesTests` runs the API in memory with the budgets mapped: a budget put, listed, changed and removed; the
routes refused without the admin key; a budget with problems refused with every reason and not kept; a body that
isn't a budget, or isn't this one, refused; a budget for each visitor refused on a host with no salt; and a host
with no database keeping its budgets in memory. The MongoDB side of that choice is in the integration tests, beside the
store's contract, since only there may a test build a MongoDB client. It also holds that a budget put or removed is
what the check obeys from then on, and that the check the turns ask is the same one.
`BudgetCheckTests` hands the check a store of budgets and a running total with spending in it, and asks it about a
turn: under every limit the request goes; a stop budget and an ask budget at the limit stop it, naming the budget,
the spent and the limit; a warn budget warns at the whole limit and goes on; a threshold warns once; one chat's
total stops no other; a day's and a month's budget say when they open again; a budget for the visitors leaves the
admin's chat alone; each visitor's warning is theirs and the month's isn't; a run's budget adds up every session of
the run; a budget saved later applies once the check reads the store again; a host with no ledger stops nothing; and
each budget's warnings and stops are counted for the day and gone the next. `BudgetUseTests` also holds that a
subagent's own request is counted once, through its parent's roll-up.
`StoppedAnswerBudgetTests` puts a finished and a stopped answer in the ledger: whichever total a budget reads, the
stopped one brings it to its warning, its limit or its ask, while the stop, the warning, the owner's list, the page's
figures, the visitor's own day and a turn's closing usage all still say the known cost.

## Limits and plans

louis-agent.dev, the framework's own site and the code-review demo take the budgets, and their admins show them on
the budgets' page (`LouisAgent.Web.Budgets`). A chat's turn asks the check before each request, and a budget at its
limit ends the turn with `budget_error`, or `budget_ask_error` when it asks to go on, and a warning that is the
visitor's own reaches their chat as `budget_warning`, which the framework's chat draws as a notice in the answer.
An eval run asks the same check for its agent's turns and its judge's requests, and stops at a budget, an asking one
too, naming it. The CLI and Rider take no budgets.

A waiting chat checks for the owner's answer for 15 minutes. An approval after that reaches it on its next message,
since the check on the server knows. A waiting ask of a budget the admin has since removed still shows on the list,
with no spending beside it, until it is answered or its chat is gone.

The limits are read the way the providers' own are. OpenAI's project limits check recorded spend, and say their
"enforcement is not instantaneous" ([OpenAI](https://developers.openai.com/api/docs/guides/spend-limits)). LiteLLM
reserves an estimate before each request ([LiteLLM](https://docs.litellm.ai/docs/proxy/users)), which is what the
hard limit below would add.

A budget will belong to a tenant when tenants come (F43). Today a session knows the tenant its opener was in
(`SessionOpener.TenantId`), but the ledger's records carry none, so the budgets are the whole instance's. With
tenants, a budget names its tenant, its use is read from that tenant's requests once the ledger carries them, the
check applies a tenant's budgets to that tenant's sessions only, and a tenant's admin sees and sets only theirs. The
record and the store are shaped so that this is one field and one filter.

A budget is a best-effort limit. The check reads what has been spent, and a request's cost is counted only when it
ends, so requests in flight together, several chats under one day's or month's budget, or a turn's parallel tool
calls, each pass it, and a budget can end above its limit by what they cost together. A hard limit, which reserves
each request's estimated cost before it is sent and settles it after, is planned (F183).

The budgets hold only while a site runs as one copy. The running total and the budgets the check keeps live in one
process's memory, so two copies of a site would each count what they alone spent and each approve requests on
their own. Each site's app file sets `maxReplicas: 1`, with a line beside it saying why, and nothing else keeps it
so. A total shared between copies is planned (F184), and comes before any site runs more than one. A restart is
different: the total reads the month's ledger again, so no spending is forgotten.

The project is not a
package ([ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md)).

## Related docs

[LouisAgent.Api](LouisAgent.Api.md) · [LouisAgent.Api.Evals](LouisAgent.Api.Evals.md) · [Test projects](tests.md)

---
[Projects](README.md) · Previous: [LouisAgent.Api.Evals](LouisAgent.Api.Evals.md) · Next: [Test projects](tests.md)
