# LouisAgent.Web.Budgets — design

> **Kind:** Razor library (`net11.0`, runs in the browser) · **Path:** `src/web/LouisAgent.Web.Budgets/` ·
> **References:** LouisAgent.Web, LouisAgent.Api.Contracts, LouisAgent.Choices

![The admin's budgets page: what was spent on top, the form at its own address, one row a budget, all drawn with the framework's controls](diagrams/LouisAgent.Web.Budgets.svg)

## Purpose

A site's admin sets limits on what its agents may spend, and sees what was spent beside them, on one page. A site
takes the page with one word among its areas, `.Budgets()`, which gives its router the page, its admin's sidebar a
link and its home a card; a site that names no budgets ships none of it. The page reads and calls the budget routes
of `LouisAgent.Api.Budgets`.

The doc walks the page from the top: what was spent, the form, the rows, and how a budget is read against the
spending; then the words and the lookup tables.

## How it works

### 1. One page, drawn with controls

The page holds no HTML of its own (ADR 0125): its top is `PageTop` with an add and a reload, and below it three parts
of its own, each made of the framework's controls. `BudgetSpent` is a `Panel` of `Figures`: today and this month, by
everyone and by the visitors, the busiest visitor's day, and how many requests had no price. When some had none, a
`Well` under the figures says the amounts leave those out, and what each kind does to a budget. An answer that was
stopped or failed counts toward the limit at the most it can have cost, so a budget can stop a chat while its known
spending is under the limit. A request on a model with no price counts for nothing, so a budget can miss what it cost.
The page has one count for both kinds, so the line explains both. `BudgetForm` is a
`Panel` of fields: for a new budget two `ChoiceField`s for who it is for and what it covers, a `NumberField` for its
limit in US dollars, a `TextField` for the percents it warns at, a `ChoiceField` for what it does at the limit, and
`ActionButton` and `ActionLink` to save or cancel. A kept budget's form has no fields for who and what. It says them
in words over the other fields, such as "each visitor, a day", with a quiet line on how to change them. `BudgetRows` is a `Panel` holding a
`DataTable` of the budgets, each row with its use beside its limit, a link to change it and a button to remove it.

Above the spending, when any chat waits, `BudgetAsks` is a `Panel` holding a `DataTable` of the chats' asks to go on
past an ask budget, oldest first: each row the chat, the budget it stopped at, what it spent there, how many more
limits it was given before, and when it asked, in UTC, with `ActionButton`s to approve or refuse it. An answer reads
the page again, so the ask leaves the list. With no ask waiting the panel isn't drawn. The home's card counts the
asks waiting beside the budgets and the month's spending.

![The budgets page: what it holds, from the spending to the form and the rows](diagrams/LouisAgent.Web.Budgets-components-page.svg)

The form has its own address, `/admin/budgets/new` for a new budget and `/admin/budgets/{id}` for a kept one, so it
can be linked and the browser's Back closes it (ADR 0107). The page reads the budgets once it opens, again on Reload,
and again after every save and removal, never adding its own change to what it shows (ADR 0042). Amounts are the
ledger's US dollars, shown in the currency the admin picked, and redrawn when that changes; unknown spending reads
"unknown", never $0.

### 2. A budget, as the form holds it

`BudgetDraft` holds what the admin is typing. Its id is who and what together, such as `each-visitor-day`, so one
budget is kept for each pair, and a kept budget's who and what stay fixed: the form shows them as words, not as
fields that can't be used, and to change them a new budget is added and this one removed. The warnings are typed as
percents, "50, 80", and become fractions. On save the form asks the budget its own problems first (`FindProblems`,
the same check the API runs) and says them in its words before anything is sent; when the API still refuses, its
reason shows on the form.

### 3. How much of a budget is used

`BudgetUsed` reads a budget against the one spending figure that is its: a day's or a month's, by everyone or the
visitors, and a budget for each visitor against the busiest visitor's day; its share of the limit is that figure over
the limit, rounded down. A budget for each chat, task or run has no one figure, since each has its own, and says so.

Each row also says what the budget did today, from the list's `Today`: "warned 1 · stopped 2", a count of 0 left
out, or "quiet" when it did neither. The counts are the API's, kept as the budgets' check answers, so the page shows
what the agents were actually told and refused, not a guess from the spending. They live in the host's memory and
start again when it restarts, so on the day it started the column says since when: "Today, since 09:12 UTC", from
the list's `TodaySince`. On any later day they cover the whole day, and it says "Today".

![Its classes: the page reads the budgets through the client; the form holds a draft; each row's use is asked of BudgetUsed](diagrams/LouisAgent.Web.Budgets-classes.svg)

### 4. The words

Every word the page's code picks is in `BudgetsWords`, one entry a part of `BudgetsPart`, and how each of a budget's
choices and problems is said (ADR 0132). A test holds that every part, choice and problem has its words.

## Structure

| Folder | What is there |
|---|---|
| (root) | `BudgetsArea`, `.Budgets()` among a site's areas; `BudgetsLibrary`, the assembly the router is handed |
| `Pages/` | `BudgetsPage`, at `/admin/budgets` and `/admin/budgets/{id}` |
| `Components/` | `BudgetSpent`, `BudgetForm`, `BudgetRows`, `BudgetAsks` (the chats' asks to go on, F7.3) |
| `Admin/` | `BudgetsLinks`, the sidebar's link; `BudgetsCard`, the home's card, with the asks waiting |
| `Client/` | `BudgetsApi`, the routes read and called; `BudgetAddress`, every address in one place |
| `Drafts/`, `Figures/` | `BudgetDraft`, a budget as typed; `BudgetUsed`, a budget read against the spending |
| `Words/` | `BudgetsWords` and `Parts/BudgetsPart` |

## Tests

`LouisAgent.Web.Budgets.Tests` renders the page with bUnit over a stub of the routes: the spending and each row, an
empty list, a new budget saved and read again, what is wrong said before sending and the API's reason after, a kept
budget's form, and a removal. `BudgetUsedTests` and `BudgetDraftTests` hold the two pieces of logic,
`BudgetsWordsTests` the words and `BudgetsAreaTests` the area.

## Limits

louis-agent.dev, the framework's own site and the code-review demo name `.Budgets()` among their areas. The page
shows and keeps budgets; nothing enforces them yet. A visitor sees their own day elsewhere, at the foot of the guide's
talk (`TalkDay` in `LouisAgent.Web`), read from `LouisAgent.Api.Budgets`'s visitor route.

---
[Docs index](../README.md) · Related: [Projects](README.md) · [LouisAgent.Api.Budgets](LouisAgent.Api.Budgets.md)
