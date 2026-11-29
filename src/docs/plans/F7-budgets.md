# F7 Cost you can see and stop: budgets

> **Plan.** A parent with three children: the agent's own budgets, set on an admin page, that warn as they fill and
> stop or ask before the account's own limit is ever reached. **Elsewhere:** the feature doc it replaces,
> [F07-budgets.md](../features/F07-budgets.md); its first child, F7.1, is done, and what it built is in
> [LouisAgent.Api.Budgets](../projects/LouisAgent.Api.Budgets.md) and [LouisAgent.Web.Budgets](../projects/LouisAgent.Web.Budgets.md).

![F7 at a glance: the admin page and store first, then the check that warns and stops, then the ask to continue](diagrams/F7-budgets-overview.svg)

## Context

F7 is next in the TODO's chain, after F8, and Louis said "nxt" on 2026-11-27, then "research first". Its feature doc
dates from 2026-10-07 and still carried F6 (estimates) and F11 (the usage tab) inside it, and an orchestrator story
that has since moved to F39.

What the research found, that day. Today the only limits are the provider's: Anthropic caps spending per organisation
or workspace, monthly only, and F8 now names that refusal. Every request of ours is priced and written to the monthly
ledger, which on Azure lives on the apps' file share and so survives a deploy, and a turn's and a chat's totals are
kept as they go; no budget of our own exists. Others: OpenAI's project limits check recorded spend, and say their
"enforcement is not instantaneous, so recorded spend can slightly exceed the configured amount"
([OpenAI](https://developers.openai.com/api/docs/guides/spend-limits)); LiteLLM has budgets per key, user, team,
customer and agent session, any period, alerts at 85% and 95%, and reserves an estimate before each request
([LiteLLM](https://docs.litellm.ai/docs/proxy/users)); Portkey has budgets per credential with alert thresholds
([Portkey](https://portkey.ai/docs/product/enterprise-offering/budget-limits)).

Louis's picks, each over two others: **the scopes the doc planned** (session, task, run, day and month, with warn, ask
and stop), over a visitor's chat first and over the instance's month and day first; **checked before each request on
the cost so far**, over an estimate and over Anthropic's token count, so a request may overshoot by its own cost as
OpenAI's limits do; **set on an admin page**, over settings and over a budgets file; **the page first**, then the
check, then the ask; and **new packages, as the evals are**, with "it should be a web package of its own". F6 and F11
stay in the TODO as their own features.

A budget is also for someone (Louis: "we will have a budget for visitors, tenants"): everyone, the site's visitors
together, each visitor, or a tenant. For visitors, his picks were **each chat, all of them together, and each visitor
per day**, over leaving out the per-visitor budget and over visitors alone; and, for a visitor's day, **a salted hash of
their address on the ledger**, over keeping it in memory as the open door's count is and over the address itself, so
a visitor's day survives a restart while no address is stored.

## The children

| Child | What it builds | Done when |
|---|---|---|
| **F7.1 The budgets page** (done 2026-11-28) | `LouisAgent.Api.Budgets` (a budget store, in memory or MongoDB, the admin routes, and the use read from the ledger, a visitor's requests carrying a salted hash of their address) and `LouisAgent.Web.Budgets` (the admin page that lists budgets, for everyone, visitors or each visitor, with their use, and adds, changes and removes them), opted into by each site | Budgets are set and removed on the admin page of `:5080`, `:5084` and `:5082`, kept across a restart with MongoDB, and the day's and month's spending shows beside them |
| **F7.2 A budget warns and stops** (done 2026-11-29; what it built is in [LouisAgent.Core](../projects/LouisAgent.Core.md), [LouisAgent.Api.Budgets](../projects/LouisAgent.Api.Budgets.md), [LouisAgent.Api](../projects/LouisAgent.Api.md), [LouisAgent.Web](../projects/LouisAgent.Web.md) and the [write-up](../learning/13-cost-and-token-economics.md)) | The check before each model request, on what the scope has spent: a warning as each threshold is passed, and at the limit the request isn't sent, the turn ends with `budget_error`, an eval run stops | A chat over a session budget stops with the budget's words before its next request, a warning shows at each threshold, and an eval run stops at a run budget |
| **F7.3 Ask to continue** | A budget whose action is ask: the chat offers to continue with more, and continuing raises that session's limit | A chat at an ask budget offers to continue, and the button raises its limit and carries on |

Each child has its own plan, branch, pull request to `main` and write-up, written when it starts.

## With tenants

A budget is also a tenant's own (Louis, 2026-11-27: "with tenants … a budget is also for a tenant specific"). Tenants
come with F43, not yet planned: today a session knows its opener's tenant (`SessionOpener.TenantId`, from the
account's claims) but the ledger's records carry none. So F7 builds budgets for the whole instance, and when F43 brings
tenants, each budget belongs to one: it names its tenant, its use is read from that tenant's requests once the ledger
carries the tenant, the check in F7.2 applies a tenant's budgets to that tenant's sessions only, and a tenant's admin
sees and sets only theirs. The record and the store are shaped so that adding the tenant is one field and one filter,
not a new design.

## Approved during the build

**2026-11-29, FX268: a budget is best effort.** The context above says a request may overshoot by its own cost. A
review of F7.2's pull request showed that holds one request at a time only: requests in flight together each pass the
check before their cost is counted. Louis picked "best effort, said" over a hard limit now (reserving an estimate per
request) and over serializing the requests under each budget; the hard limit is F183.

---
[Docs index](../README.md) · [Plans](README.md)
