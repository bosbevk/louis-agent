# Usage, costs and budgets

> **Reference.** How the framework measures every model request, prices it, totals it and stops spending at a
> limit: each feature, how far it is built, and where it lives. **Elsewhere:** why every request is measured in
> [ADR 0007](../adr/0007-measure-every-request.md); the budget routes in [Hosts and the API](hosts-and-api.md);
> the budget pages in [The web](web.md).

![Usage and budgets: every model request becomes one ledger line, priced from a dated table, added to running totals, and checked against the budgets before the next request](diagrams/usage-and-budgets.svg)

An agent that talks to a paid model spends money on every turn, so the framework measures every single request and
writes it down. That one record, the usage ledger, is the only source of what anything cost. Every host shows the
same totals from it, and a budget reads them before each request to warn, to ask the person who pays, or to stop.

The pages go in that order: what is measured, how it is priced, how it is totalled, and how a budget acts on it. A
path is under `src/engine/LouisAgent.Core/` unless it names another project.

## What is measured

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Every request measured | Each model request, in every round of the tool loop, becomes one `UsageRecord`: when, which round, why, which host, session, turn, task, run and service, the model, the tokens, how long it took and why it stopped | Built | `Usage/Records/UsageRecord.cs` |
| Tokens by kind | Input, output, cache writes and cache reads, each mapped from what the provider reports | Built | `Usage/Records/UsageTokens.cs`, `Llm/UsageMapping/`, each provider's usage mapper |
| Why it was asked | Every record names its purpose: `turn`, `continue`, `summary`, `compaction`, `triage`, `grading` (an eval's judge), `tool` (a pack's tool asking its model) or `sub_session` (a child's roll-up) | Built | `Usage/Records/UsagePurpose.cs` |
| Children rolled up | A subagent's requests are kept on its own session and also added to its parent's turn as one roll-up row, so a total counts them once | Built | `Usage/Records/UsageRecord.cs`, `Usage/Sessions/` |
| Visitors tagged | On a site, each request carries a visitor's day tag, a hash of their address made with a secret salt, never the address itself | Built | `LouisAgent.Api/Config/OpenDoorOptions.cs` |
| Unknown stays unknown | A cancelled request, or one with no price, is recorded with what is known; an unknown cost is `null`, never 0 | Built | `Usage/Records/UsageCost.cs` |

## How it is priced

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| A dated price table | Each model's price per million tokens for input, output, cache writes and cache reads, with the date the prices are from | Built | `Pricing/Prices/PriceTable.cs`, `ModelPrice.cs` |
| Long-prompt prices | A model that charges more past a prompt length gets its second tier | Built | `Pricing/Prices/LongPromptPrices.cs` |
| Prices from an address or a file | A host reads the table from `Agent:PricesUrl` (another host's `GET /v1/prices`) when it answers within `PricesUrlTimeout` (10 s), else from `Agent:PricesFile` | Built | `Pricing/Prices/PriceTableLoader.cs` |
| Priced when written | A record's cost is worked out as it is written, so the ledger keeps what was charged at the time | Built | `Pricing/Prices/PricingUsageSink.cs`, `CostCalculator.cs` |
| US dollars underneath | Every cost is kept in dollars | Built | `Pricing/Prices/` |
| A currency to show it in | Costs can be shown in another currency, picked from the host's culture (`en-ZA` shows rand), at a daily rate from Frankfurter (the ECB's rates, no key) or a rates file; only the display is converted | Built | `Pricing/Rates/DisplayCurrency.cs`, `ExchangeRatesLoader.cs`, `Config/AgentOptions.cs` |
| A usage unit of the site's own | A site sells usage in a unit it names, with its own rate and margin | Planned (F181) | |
| Cost estimates before a run | What a run will cost, said before it starts | Planned (F6); an eval already shows a live run's likely cost | |

## How it is totalled

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| The usage ledger | One JSON line per record, appended to `usage-YYYY-MM.jsonl` in the host's ledger folder; a failed write logs a warning and never stops the model call | Built | `Usage/Sinks/JsonlUsageSink.cs` |
| Running totals | Totals kept in memory as records arrive: per session, run, task, visitor's day, service's day and month, and everything in a day and a month | Built | `Usage/Sinks/SpendTally.cs`, `SpendKeyKind.cs` |
| Reports | A session's, a turn's and a lifetime's totals, written the same way in every host: `/usage` in any chat, the web's usage line, and in Rider a usage line after each answer when `Agent:UsageInChat` is on | Built | `Usage/Reports/` |
| Cache gaps | From the ledger, the gaps between requests that share a cached prefix, and what each cache lifetime would have cost on them | Built | `Usage/Reports/CacheGaps.cs`, `src/tools/LouisAgent.UsageProbe` |
| The admin's overview | Spend today and this month, split by part and by identity, and the latest talks, read from the ledger and the turn log | Built | `GET /v1/admin/overview`, `LouisAgent.Api` |
| The ledger checked against the bill | The ledger's totals compared with what the provider billed | Planned (F11) | |

## Budgets

A budget is a limit in dollars on one kind of total. The engine asks `IBudgetCheck` before each model request, and
`LouisAgent.Api.Budgets` answers it from the running totals, so the engine never knows whose budgets they are.

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Checked before each request | Every request of a turn goes through `BudgetCheckingChatClient`, which asks the budgets first | Built | `Usage/Budgets/BudgetCheckingChatClient.cs` |
| What a budget covers | A session, a task, a run, a day or a month | Built | `LouisAgent.Api.Contracts/Budgets/BudgetScope.cs` |
| Who it covers | Everyone, visitors together, or each visitor on their own (a session or a day only) | Built | `LouisAgent.Api.Contracts/Budgets/BudgetFor.cs` |
| What it does at the limit | `warn` lets the request go with a warning, `stop` refuses it, `ask` stops and waits for the person who pays to say go on | Built | `LouisAgent.Api.Contracts/Budgets/BudgetAction.cs`, `LouisAgent.Api.Budgets/Check/BudgetCheck.cs` |
| Warnings on the way | A budget warns at its threshold, once for each total, so the chat isn't told "80%" at every request | Built | `LouisAgent.Api.Budgets/Check/WarningsGiven.cs` |
| The chat sees it | A warning arrives in the stream as `budget_warning`; a stop as `budget_error`, an ask as `budget_ask_error` | Built | `LouisAgent.SessionStream` |
| A visitor's ask, answered | The chat reads its ask, the owner approves or refuses it in the admin, and the chat goes on from where it stopped | Built | `LouisAgent.Api.Budgets/Asks/` |
| Budgets kept | Budgets and asks are kept in MongoDB when the host has one, in memory otherwise; the check keeps them in memory and reads them again when the admin saves one | Built | `LouisAgent.Api.Budgets/Store/`, `Asks/Mongo/` |
| The admin's budget page | Add, change and remove budgets, see what each has used, and answer asks | Built | `src/web/LouisAgent.Web.Budgets` |
| A hard limit | Each request reserves its likely cost before it is sent, so two requests in flight can't pass a limit together | Planned (F183) | |
| Across copies of a site | One running total every copy of a site reads | Planned (F184); today each process keeps its own | |
| Budgets per agent or tenant | A limit on one agent's or one tenant's spending | Planned (F43 adds the tenant) | |

---
[Docs index](../README.md) · Related: [the catalogue](README.md), [the engine](engine.md),
[Hosts and the API](hosts-and-api.md), [LouisAgent.Api.Budgets](../projects/LouisAgent.Api.Budgets.md)
