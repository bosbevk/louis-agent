# LouisAgent.Api.Budgets — design

> **Explanation.** How a host keeps the budgets its admin sets. **Elsewhere:** what a budget is, its check and its
> wire, in [LouisAgent.Api.Contracts](../../hosts/LouisAgent.Api.Contracts) (`Budgets/`); the store it sits beside,
> for chats, in [LouisAgent.Api](LouisAgent.Api.md).
> **Kind:** library (`net10.0`) · **Path:** `src/hosts/LouisAgent.Api.Budgets/` · **References:** LouisAgent.Api

![What the budgets' library holds today: one seam for keeping budgets, with the store that keeps them in memory](diagrams/LouisAgent.Api.Budgets.svg)

## Purpose

A budget is a limit an admin sets on what the agent may spend: who it is for (everyone, the site's visitors, or each
visitor), what it covers (a chat, a task, a run, a day or a month), how many US dollars, when it warns on the way, and
what it does at the limit. This library is where a host keeps those budgets, so they are there when it needs them.

Today it holds the keeping and nothing else: one seam that lists, saves and removes budgets, and a store that keeps
them in this process's memory. The doc walks a budget being saved and listed, says why the seam is shaped as it is,
and ends with the lookup tables.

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

## Structure

```
src/hosts/LouisAgent.Api.Budgets/
└── Store/
    ├── IBudgetStore.cs          # the seam: list by id, save by id, delete
    └── InMemoryBudgetStore.cs   # budgets in this process's memory
src/tests/hosts/LouisAgent.Api.Budgets.Testing/   # BudgetStoreContract: what every store keeps
src/tests/hosts/LouisAgent.Api.Budgets.Tests/     # the contract, run on the in-memory store
```

| Type | What it is |
|---|---|
| `IBudgetStore` | Where a host keeps its budgets: list, save, delete |
| `InMemoryBudgetStore` | The store that keeps them in memory |

## Tests

`BudgetStoreContract`, in `LouisAgent.Api.Budgets.Testing`, holds what every budget store keeps: a saved budget is
listed as it was saved, its warnings too; saving under a kept id changes it; the list comes by id whatever order the
budgets were saved in; and a delete forgets one, an unknown id being no error. It's a static class of checks, not
a fixture, since the store is internal and a fixture NUnit runs must be public, so each store's own public fixture
calls it. `InMemoryBudgetStoreTests` runs it on the in-memory store, each check on a store of its own.

## Limits and plans

The budgets are kept only in memory, and nothing reads them yet: no route, no page, no check. The project is not a
package ([ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md)).

## Related docs

[LouisAgent.Api](LouisAgent.Api.md) · [LouisAgent.Api.Evals](LouisAgent.Api.Evals.md) · [Test projects](tests.md)

---
[Projects](README.md) · Previous: [LouisAgent.Api.Evals](LouisAgent.Api.Evals.md) · Next: [Test projects](tests.md)
