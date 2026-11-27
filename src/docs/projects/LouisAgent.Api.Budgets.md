# LouisAgent.Api.Budgets — design

> **Explanation.** How a host keeps the budgets its admin sets. **Elsewhere:** what a budget is, its check and its
> wire, in [LouisAgent.Api.Contracts](../../hosts/LouisAgent.Api.Contracts) (`Budgets/`); the store it sits beside,
> for chats, in [LouisAgent.Api](LouisAgent.Api.md).
> **Kind:** library (`net10.0`) · **Path:** `src/hosts/LouisAgent.Api.Budgets/` · **References:** LouisAgent.Api

![What the budgets' library holds today: one seam for keeping budgets, with a store in memory and one in MongoDB](diagrams/LouisAgent.Api.Budgets.svg)

## Purpose

A budget is a limit an admin sets on what the agent may spend: who it is for (everyone, the site's visitors, or each
visitor), what it covers (a chat, a task, a run, a day or a month), how many US dollars, when it warns on the way, and
what it does at the limit. This library is where a host keeps those budgets, so they are there when it needs them.

Today it holds the keeping and the adding up: one seam that lists, saves and removes budgets, a store that keeps them
in this process's memory and one that keeps them in MongoDB, and what has been spent, from the ledger. The doc walks a
budget being saved and listed, says why the seam is shaped as it is, then how MongoDB keeps a budget, then how the
spending is added up, and ends with the lookup tables.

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

![A save, step by step: the budget takes its id's place, whether that place was empty or held an older budget](diagrams/LouisAgent.Api.Budgets-flow.svg)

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
isn't counted as free: what was spent stays unknown when nothing was priced, and the reply says how many requests
this month had no price.

`BudgetUse` reads no file. It's handed the records and hands back the reply, so a test gives it a ledger of its own;
whoever answers the page reads the month's ledger file and calls it.

## Structure

```
src/hosts/LouisAgent.Api.Budgets/
├── BudgetUse.cs                  # what was spent today and this month, from the ledger's records
├── Store/
│   ├── IBudgetStore.cs           # the seam: list by id, save by id, delete
│   ├── InMemoryBudgetStore.cs    # budgets in this process's memory
│   └── Mongo/
│       ├── MongoBudgetStore.cs   # budgets in MongoDB's `budgets` collection
│       └── BudgetDocument.cs     # a budget as the collection keeps it
└── Messages/                     # BudgetMessage and its Holes/
src/tests/hosts/LouisAgent.Api.Budgets.Testing/           # BudgetStoreContract: what every store keeps
src/tests/hosts/LouisAgent.Api.Budgets.Tests/             # the contract on memory, the document's round trip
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

## Tests

`BudgetStoreContract`, in `LouisAgent.Api.Budgets.Testing`, holds what every budget store keeps: a saved budget is
listed as it was saved, its warnings too; saving under a kept id changes it; the list comes by id whatever order the
budgets were saved in; and a delete forgets one, an unknown id being no error. It's a static class of checks, not
a fixture, since the store is internal and a fixture NUnit runs must be public, so each store's own public fixture
calls it. `InMemoryBudgetStoreTests` runs it on the in-memory store, each check on a store of its own.
`MongoBudgetStoreTests`, in `LouisAgent.Api.Budgets.IntegrationTests`, runs it on a real MongoDB, a database of its
own per test, dropped after it; it runs where `SESSIONS_MONGO_TEST_URL` names one, the setting the session store's
tests read, and skips itself elsewhere. `BudgetDocumentTests` holds a document's wire names, its round trip, and a
stored choice nobody knows failing loud. `BudgetUseTests` hands `BudgetUse` a ledger across two days, two months and
two visitors, with one request unpriced: the day and the month by everyone and by the visitors, the busiest visitor's
day, the unpriced request counted apart, and a ledger with nothing priced reading as unknown, never as nothing.

## Limits and plans

Nothing reads the budgets yet: no route, no page, no check, and no host picks a store or reads the ledger for
`BudgetUse`. The project is not a
package ([ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md)).

## Related docs

[LouisAgent.Api](LouisAgent.Api.md) · [LouisAgent.Api.Evals](LouisAgent.Api.Evals.md) · [Test projects](tests.md)

---
[Projects](README.md) · Previous: [LouisAgent.Api.Evals](LouisAgent.Api.Evals.md) · Next: [Test projects](tests.md)
