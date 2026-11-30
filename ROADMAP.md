# Roadmap

> **Plan.** Where this is going and in what order: what we sell, what exists, the phases with their ids, how it earns
> money, what we watch and what could go wrong. **Elsewhere:** what is open, one row each, in [TODO.md](TODO.md);
> what was finished in the [work log](src/docs/work-log.md); the why of each lasting choice in the
> [ADRs](src/docs/adr/README.md); the goal it all serves in [GOAL.md](src/docs/GOAL.md). The long plan this replaced
> (Louis, 2026-11-07) is at the tag `pre-roadmap`; the feature plans it carried are drafts in
> [src/docs/plans/](src/docs/plans/README.md).

## In one minute

Puls is a South African AI assistant that knows your town. Ask it for tonight's braai and it answers in one go with a
local recipe, which nearby shops stock the ingredients and what they cost in rand. It runs on louis-agent, our own
agent engine in C# on .NET, built so Louis learns AI engineering: a learning choice, not the moat.

The problem. General assistants know the world, not your town; a local, priced, buyable answer takes many follow-ups,
and the prices they give are guessed.

Our edge. Local data read in code rather than guessed by the model, a South African voice (English and Afrikaans), and
the control layer around the agent.

Learning first, selling second (Louis, 2026-10-19). When a sale and the learning pull apart, the learning wins.

## Where it ends

The framework's end goal is to become a tool over MCP, so that you can ask an AI "build me a system" and the
framework builds it: a site, an agent, or an app such as a maintenance system. Louis named it on 2026-11-27: "a safe
way for AI to generate APPS with my framework". MCP is the open protocol an AI client such as Claude uses to call a
server's tools.

An app can be built two ways, both over MCP. The AI writes a description, data the framework checks and builds from
parts tested by hand, and that is the way we call safe. Or it writes code on the framework's packages, for what no
description can say yet, and a person reviews that code. Either way a person confirms what goes live
([ADR 0136](src/docs/adr/0136-an-app-is-built-from-a-description-or-code.md)).

It comes one kind of description at a time. The first is a diagram, drawn from its JSON by a tool on the MCP host, as
the docs already draw theirs. The second is a website with an agent, from one record per business (F133). The third
is records with an agent, with a maintenance system as its test. None of these is built yet. Each product we make,
such as the bill checker, is also proof that the framework can carry it.

## What we sell

Four offers on one engine. Nobody pays for the loop (Microsoft's `FunctionInvokingChatClient` is free); they pay for
the **control layer** around it: cost they can see and stop, answers checked in code, guards in code, every agent
measured, their data on their own model, their systems plugged in without code, configured rather than coded.

| Offer | Who buys | What they get | How it is paid | When |
|---|---|---|---|---|
| **A website with an agent** | A small business in South Africa | Its website, hosted, with an agent in the corner that knows the business and takes bookings and questions; a custom agent quoted on a call | Two monthly plans: R500 and R1,000 | Now: louis-agent.dev sells it (Louis, 2026-11-09) |
| **Puls** | The public in South Africa; local businesses listed beside its answers | A local guide on cloud models, with sources and dates | Credits per question (F23), to be decided | After hosting; a hobby and the showpiece (Louis, 2026-10-30) |
| **A configured agent, hosted** | A business with no developers | Its own identity and packs, hosted and measured; every request priced by the usage ledger | A monthly fee per agent plus usage | First sale after Phase 9 |
| **The engine** | A team building its own agents on .NET | The application framework for AI agents in .NET: the package, the two contracts, the control layer, the evals (being rebuilt, F126) | A licence per instance per year | First: the framework before the agents (Louis, 2026-11-07) |

**The site sells first** (Louis, 2026-11-09: "Our goal is to sell websites with agents, and custom agents, for now.
The framework takes second place to that."; [ADR 0112](src/docs/adr/0112-the-site-sells-first.md)). louis-agent.dev
offers a website with an agent today, and the framework is its proof. What follows was written two days earlier and
still orders the engine's own work.

**The framework first, then the agents** (Louis, 2026-11-07: "focus on the framework first then build the agents").
The framework's track ([draft](src/docs/plans/F106-framework-track.md)) comes before the configured agents: a builder
for the common path, its own docs, an example outside Puls, a measured side-by-side with Microsoft Agent Framework and
the package. Configured agents (we run them, so we see every failure) are then built on that framework, as a
developer would. No pilot or sale starts before Phase 9: until then an agent is only shown (the playground's simulations) and priced (the ten
conversations). A buyer compares us with free, so the loop is not the reason to buy; the control layer, on .NET,
fitted to South African buyers (POPIA, rand, local models), with simulations that show after every change whether an
agent still does its task, is.

## What exists

Phases 0 to 3 are done: the docs, three security doors closed, and the engine cut apart from Puls into identities
and packs. Their evals, and 3b's after them, are deleted, to be rebuilt from scratch (F126.1,
[ADR 0134](src/docs/adr/0134-an-eval-is-one-file-of-conversations.md)). Since then (2026-10-30 to 2026-11-13):

- **The cook** (F35, F48.1 to F48.3): 45 South African recipe sites read as data under every site's robots.txt and
  no-AI signals, a search over many sites at once, a find-recipe minion, a recipe library of its own with a counter,
  and the maths (`ScaleRecipe`, yields, a recipe or a meal). The hand-built shop reader was removed on 2026-11-04 when
  no retailer answered; prices now come from Stats SA's published averages, uploaded in the admin portal (F55), and
  branches from OpenStreetMap (F50.2); the packs' feeds are MCP resources (F56).
- **The engine, measured and shown**: every request traced through OpenTelemetry (F52); the engine's own website with
  two films (F54, F57); the hosts are libraries and core ships no agent (ADR 0076); the packs are one area (CL32).
- **Every site on the framework's web** (F59): the admin and chat frames, described screens, the pack web projects, a
  starter template (`dotnet new louis-site`); the coding agent's landing page.
- **Accounts** (F61.1 to F61.5): ASP.NET Core Identity on SQL Server, a tenant from the host name, social logins,
  passkeys and a second factor, as a library a site opts into (CL30).
- **The framework's website, louis-agent.dev** (F109, F115 to F124, F128): its own project and host in `src/site`
  (ADR 0111), live in Azure and deployed from GitHub on every merge with no stored password (ADR 0097). A guide in
  its corner knows the page a visitor reads, takes them to a section, and draws cards and forms in the chat. Every
  page is served as HTML with its own description, so a search engine can read it (F121, F123). Since 2026-11-09 it
  sells first and the framework is the proof (ADR 0112).
- **A site's areas in the framework** (F127, F144): a showroom of three made-up businesses whose agents a visitor
  tries live; a site names its areas with one builder and wires nothing by hand (ADR 0120); the admin is a frame its
  areas plug into, with an overview of the talks and what they cost.
- **One address for every agent call** (F127.3, F127.5, ADR 0117): `AskAgent("puls.cook", …)` asks a subagent, a
  one-task lookup agent on a cheap model, or an agent on another server, and an identity lists in code whom it may ask.
- **A triage team, the example outside Puls** (F106.3.1, F106.3.2, F106.3.4): a manager with a sorter, an
  investigator and a reviewer on a triage pack, each ending its work with a typed tool checked in code; one real
  triage of a sample service, recorded, plays on the site.
- **Smaller prompts and pictures from data**: an identity's skills load always or on demand, the guide's fixed
  prefix 14% smaller, measured live (F129, ADR 0114); every diagram in the docs is data our own renderer draws
  (CL60, ADR 0118).

The [work log](src/docs/work-log.md) has the counts and every row.

| What | Result | Measured |
|---|---|---|
| Puls's cook: a local recipe with shop prices (the shop reader since removed) | 31 of 31 answers right: 26 ingredients priced with sources, 5 correctly left unpriced where no supported shop is | Run of 2026-10-18, $0.118 |
| Shop data read in code, not pages read by the model | Sourced prices from 0 of 32 to 31 of 31 | Three runs, 2026-10-17 to 2026-10-18 |
| Recipes read as a page's own data, not its text | 45 of 74 South African recipe sites allow a reader; 14 publish Recipe data, 31 are read from their text | Checked 2026-11-04 (F35.1) |
| Prompt caching | A demo run from $0.66 to $0.13, all 10 fixes still correct | Engine benchmark |
| Tool sets per conversation | The fixed part of each request from about 48,500 to 24,400 tokens | Engine benchmark |
| Puls's agents tested by the old evals in C# | The cook 23 of 24, the routing 72 of 72, $0.37 together; a replay costs $0 | 2026-10-29 |

Puls is not yet open to the public: the shops refuse automated readers, so the cook gives estimates from Stats SA's
averages and says where to buy until a retailer says yes (F85). Puls ran from Azure on mypuls.co.za from 2026-11-07
(F61.4) until 2026-11-09, when the free SQL offer ran out and took the site down (FX122): since then only
louis-agent.dev is deployed, with no VM and no databases, and mypuls.co.za shows a coming-soon page. Puls is paused
while the site and the framework come first; the final cook's paid measure is still owed.

## The phases

One at a time, in this order; Puls's own track takes its turns between them. Since 2026-11-07 the framework's track comes first, and the [TODO](TODO.md)'s rows are the build order. An id links the TODO's row; a phase is
done when Claude has written its learning write-up and Louis has read it.

| Phase | What | The selling point | Status | Ids |
|---|---|---|---|---|
| 0 to 3 | Docs and ADRs; three doors closed; the cut into engine, identities and packs; evals in C# | Measured | Done | — |
| 3b | Evals as content: an eval is files beside its identity, a pack ships its checks, a studio in the admin portal | Measured | Done, then deleted to be rebuilt (F126.1) | F49 |
| 3c | The cook: recipe sources read as data, then the cook as a home cook and teacher | Measured | Next, after the framework's first children; F48.1 to F48.3 done | [Puls's TODO](https://github.com/bosbevk/puls/blob/main/TODO.md) |
| 3d | Localisation: every text from a resource file beside its enum | Configured, not coded | Next, after the framework | F46 |
| 3e | Puls's local specialists: the where-to-buy, shop-prices and weather packs, then one specialist at a time | Measured | Next, after the framework; F50.2 done | [Puls's TODO](https://github.com/bosbevk/puls/blob/main/TODO.md) |
| 4 | The sales playground: the demo identity, each pitch a simulation over made-up data, cost on screen | Measured | Next, after the framework | F40 |
| 5 | Cost you can see and stop: estimates, budgets that warn, ask or stop, cost per customer, the bill check | Cost | Now, F8 done (2026-11-27) | F7 |
| 6 | Orchestration, the engine's workflow: one delegation function, hand-off, typed results checked in code (the orchestrator as an identity dropped, 2026-11-07) | Checked, not trusted | Now, after the builder | F39 |
| 7 | Checked and guarded: append-only history, drafts a person approves, safety and audit | Guards in code | Now: FX4 after durable sessions, F41 and F42 after the builder, F140 (2026-11-29) | FX4, F41, F42 |
| 8 | Their systems, no code: someone else's MCP server plugged in as a pack, our guards around it | Their systems | Next | F36 |
| 9 | What a sale needs: accounts and tenants, reliability, local models, the engine as a product, hosting | Your data, your model | Next; F61.1 to F61.5 built the accounts and F61.4 put Puls in Azure, taken down again on 2026-11-09 (louis-agent.dev runs alone); F43's first child, durable sessions, comes after F171.1 and before F157, and F8's reliability follows FX4 (2026-11-22) | F43, F8, F15, F44, F51, F61 |
| Framework | The framework's track: a builder for the common path, its own docs, an example outside Puls, a side-by-side with Microsoft Agent Framework, packaging in place; its own repo after the engine features | The engine | Now; the example outside Puls has its service, pack, identity and recorded demo (F106.3.1, F106.3.2, F106.3.4), its workflow and second department remain; the builder comes after F42 (F140, 2026-11-22) | F106, F140, F74, F44, F47, F126 |
| The site | louis-agent.dev: a website that sells websites with agents, its guide, its showroom, then the chat on any website and a site set up by talking to it | The offer, shown | Now, first since 2026-11-09 (ADR 0112); F124, F127, F128 and F144 done | F146, F147, F145, F139, F141, F138, F125, F131, F132, F130, F133, F134, F137, F143 |
| Puls | Places, local businesses, sources as data, credits, vision, the cook's waves | Puls | Between the phases | [Puls's TODO](https://github.com/bosbevk/puls/blob/main/TODO.md) |
| Later | Knowledge and retrieval, long chats, settings per role, the coding identity, and the rest | — | Later | the TODO's *Later* rows |

**Production ready first.** Louis, 2026-11-22: "to get it ready production ready for apps to be built on it", "The
framework production ready". So the rows that make the framework safe to build on come before the products, whatever
phase they sit in. After the old words are renamed (CL69) come the evals (F126), so every later change can be proved
to have kept an agent working. Then a photo or a PDF reaches a tool (F171.1), which is engine work though the bill
checker asked for it, and then durable sessions (F43's first child), so a restart no longer ends a conversation.
Five rows from Phases 5, 7 and 9 follow, in the order of what hurts a person using an agent first: append-only
history (FX4), reliability (F8) and budgets (F7). Then came the builder (F140), moved up on 2026-11-29 to right
after the budgets (Louis: "we have to make it easy for devs to work with, to add an agent and to configure a host",
"after f7"), and now built: every host's program is one call on .NET's host builder, so the first product host
outside this repository is written on it, and an agent is one package a host adds with one line. Drafts and approvals (F41) and safety and audit (F42) close the run. The bill checker's
other children and the Google suite (F157) come after. The order follows what others name for production, read on
2026-11-22: evals early and a regression suite
([Anthropic](https://www.anthropic.com/engineering/demystifying-evals-for-ai-agents)), sessions that survive a
restart ([Microsoft](https://learn.microsoft.com/en-us/azure/durable-task/sdks/durable-agents-microsoft-agent-framework),
[LangGraph](https://docs.langchain.com/oss/python/langgraph/persistence)), a person approving a high-risk action
([OpenAI](https://openai.com/business/guides-and-resources/a-practical-guide-to-building-ai-agents/)), and prompt
injection, excessive agency and unbounded consumption on
[OWASP's 2025 list](https://genai.owasp.org/llm-top-10/).

**3b to 3e.** 3b was built (F49.1 to F49.5: the checks catalogue, evals as files, checks in packs, the studio), and
is deleted with the old evals (F126.1). 3c: F35's
recipe sources, library and minion are built and F48's maths too (`ScaleRecipe`, yields, a recipe or a meal); the rest
of `WriteRecipe` (the list and its prices, F48.4), the pantry and the teaching answers (F48.5) and the cook's first wave
(F48.6) remain, in that order ([plan](https://github.com/bosbevk/louis-agent/blob/puls-moved-out/demos/puls/docs/plans/F48-cook-and-teacher.md)). 3d is one feature, F46. 3e is
F50: the where-to-buy and shop-prices packs are built (F50.2: branches from OpenStreetMap, Stats SA's average prices
in Mongo, uploaded in the admin portal), the weather pack is next, then gardener, farmer, stargazer, braaimaster and
the rest, each a role on the packs it names with its eval, run before it is shown.

**4, the sales playground** ([draft plan](src/docs/plans/F40-sales-playground.md)). The demo identity: each pitch is a
mode, a role and a small pack over made-up data, born as a simulation, so a pitch is also a measurement. The first
three are the business plan's top ideas: the practice's invoice clerk, "get paid", the area guide; a pitch that sells
moves to a real identity or pack in its own feature. It never touches the engine or Puls.

**5, cost.** Budgets that warn, ask or stop, set on each site's admin page (F7, built:
[LouisAgent.Api.Budgets](src/docs/projects/LouisAgent.Api.Budgets.md)); estimates (F6); the room's cost view and the
ledger checked against the bill (F11); a customer on every ledger row with tenants (F43). OWASP LLM10:2025 is the
standard.

**6, orchestration** ([draft plan](src/docs/plans/F39-orchestration.md)), which builds the framework's fourth concept, the
**workflow**: how one agent delegates to another, hands off, and decides on what comes back, an engine capability, never
an identity (Louis, 2026-11-07: "abandon the workflow identity idea"). Part A: one delegation function in the engine,
transport, credentials per peer, policy and limiter, hand-off to a named peer, typed results checked in code. Part B's
`voorman` orchestrator as an identity is dropped; what remains is a demo of the engine's workflow, triaging a
service's errors. With F43's saved conversations it is pulled up the TODO to right after the builder.

**7, checked and guarded** ([draft plan](src/docs/plans/phase-7-checked-and-guarded.md)). FX4 first: each
conversation's prompt and tools frozen, so an approval no longer breaks an open chat. Then F41, drafts validated in code
and approved by a person, approval per risk from each tool's declared effect; and F42, the untrusted-content frame,
the audit log, rate limits, injection simulations as the red-team suite.

**8, their systems** ([draft plan](src/docs/plans/F36-mcp-packs.md)). An MCP client with our guards around someone
else's tools, listed once when the host starts; annotations that only tighten approval. Every pack stays convertible
to MCP until then (ADR 0028).

**9, what a sale needs** ([draft plan](src/docs/plans/phase-9-what-a-sale-needs.md)). F61 built sign-in, tenants,
social logins and passkeys; Puls ran from Azure (F61.4, [ADR 0095](src/docs/adr/0095-puls-runs-from-azure-and-nothing-points-at-the-pc.md))
until FX122 took its app down on 2026-11-09, and the framework's site runs there alone, without accounts. F43's durable sessions and the tenant on every ledger row, F8's
reliability (retries, a fallback model, timeouts), F15's local models given their whole prompt, F44's speed, metrics
and packages, F51's gateway and uptime remain.

**The framework's track** ([draft](src/docs/plans/F106-framework-track.md)). Louis, 2026-11-07: "focus on the framework
first then build the agents", so this track runs now, and the configured agents of Phases 4 to 9 are built on it. The
positioning: the application framework for AI agents in .NET, in four concepts (the engine is how an agent runs, an
identity is who it is, a pack is what it can do, a workflow is how one agent delegates to another and decides on the result; Louis, 2026-11-07),
judged by one question, does it make an agent application easier to build, extend, test or operate. Its first children: a
builder so a first agent takes a few lines (F106.1), the framework's own docs (F106.2), an example outside Puls
(F106.3), the same application built in Microsoft Agent Framework and compared (F106.4), and packaging in place
(F74, the [Phase 10 draft](src/docs/plans/phase-10-engine-package.md)'s Stage A). The engine's own repo (Stage B) still
waits for the engine features; a developer's product, never a business's. Built so far: the example's service and
pack (F106.3.1), its identity (F106.3.2) and its recorded demo (F106.3.4); its workflow in code (F106.3.3) and its
second department (F106.3.5) remain. The builder returned as F140 and is built: one builder a host names its parts with, and an agent one package a host
adds with one Add method ([Ship an agent as a package](src/docs/guides/ship-an-agent.md)). The evals
were redesigned in F126: one file of conversations beside each agent, replayed free
([ADR 0134](src/docs/adr/0134-an-eval-is-one-file-of-conversations.md)).

**The site** ([ADR 0112](src/docs/adr/0112-the-site-sells-first.md)). Louis, 2026-11-09: "Our goal is to sell websites
with agents, and custom agents, for now. The framework takes second place to that." louis-agent.dev is that offer,
shown: its guide, its showroom and its admin are built (F124, F127, F128, F144). Next, in the TODO's order: a
business's agent that reports back to the guide (F146), page suggestions (F147), who a talk was with and a privacy
page (F145), a site's own cards (F139), every part of the web ready for an agent (F141), the guide explaining with
drawings (F138); then an agentic site ([F125](src/docs/plans/F125-an-agentic-site.md)), the chat on any website from
one script tag ([F131](src/docs/plans/F131-the-chat-on-any-website.md)), the subdomains (F130), and a website with
an agent set up by talking to it ([F133 draft](src/docs/plans/F133-self-serve-sites.md)).

**Puls's track** ([draft](https://github.com/bosbevk/puls/blob/main/docs/plans/puls-track.md)). Every source that knows the place answers through a few tools
whose sites are data: businesses that join, open place data, a site's own JSON-LD, a few hand-built readers where terms
allow, the open web cited last. Listings and credits are sold only with Phase 9's accounts.

## How it makes money

> Written 2026-10-30, before the site began selling websites with agents (2026-11-09). The ideas, the path and the
> prices below are from then and have not been revised.

Every idea is the same product in different clothes: a hosted assistant that does one admin job inside a business's
own systems, with answers checked in code, cost in rand and a person approving what matters. Ten ideas scored for
South Africa (2026-10-30; the research is in the project files), the top four:

| Idea | Who pays | Why |
|---|---|---|
| **A practice assistant for bookkeepers and tax practitioners** | The practice | 19,000+ SAIPA and SAIT members; 79% use AI already; nobody does the work between systems (email, WhatsApp, PDFs, SARS letters) with checks |
| **"Get paid", a debtors agent for small businesses** | The business, through its accountant | 91% of SA SMEs are paid late; first-party collection stays outside the Debt Collectors Act |
| **A FICA agent for small law firms and estate agencies** | The firm | 25,000 practitioners and agencies registered with the FIC; one firm fined R7.7 million |
| **.NET agent engineering for companies**, services first, the licence later | A company on .NET | Money now, no new build, and the road to the engine licence |

**The path.** One product for practices (idea 1) whose first job is chasing late payments for the practice's clients
(idea 2): one product, two buyers, a practice a channel to 20 to 80 businesses, sold mostly in writing. .NET agent
work alongside, capped at two days a week. FICA as the second product once the first has three paying clients. Puls
stays the hobby and the showpiece: its measured numbers go on the CV and on a public results page.

| Step | Done when |
|---|---|
| Now (F62): one-question emails to 20 people, three one-page service offers, a public results page | 3 or more replies |
| Before the first invoice: (Pty) Ltd, SARS representative, bank account, B-BBEE affidavit, one attorney hour (POPIA) | Done |
| Phase 4: the invoice clerk and "get paid" as simulations with cost on screen, a four-minute video | 3 of 10 practices name a price |
| Phases 5 to 8: a price sheet (R1,500, R3,500, R6,000 a month), Xero and Sage developer accounts | Listed |
| After Phase 9: three 60-day pilots at R1,500, setup waived | 2 of 3 renew at full price |
| After the pilots: full price, a practice resells "get paid", FICA as product two | Ten paying clients |

**The money, one practice at full price:** fee R3,500; model about R600 (2,000 conversations at R0.30); hosting about
R130 (Azure South Africa North, shared over five clients); EFT R10; **about R2,760 left before Louis's time (79%)**.
Pricing rules: a fixed fee that covers expected usage three times over, the ledger shown to the client, a budget that
warns and stops, rand prices with a 20% buffer for the dollar.

**Rules before the first invoice** (general information, not legal advice): we are the operator for a client's data
under POPIA (a written operator agreement; the model runs abroad under section 72, Bedrock in `af-south-1` for clients
who want their data in SA); debt collection first-party only, never for a cut; a FICA agent fills the forms and a person
signs; health data not before a partner carries the compliance; (Pty) Ltd before invoicing.

## The numbers we watch

| Number | Target | If missed |
|---|---|---|
| Replies to the 20 emails | 3 or more | Change the subject line and the job named, not the product |
| Practices that name a price | 3 of 10 | Change the kind of business before Phase 4 |
| Cost per business conversation (the ledger) | Under R1 | Check the prompt's size |
| Pilots that renew at full price | 2 of 3 | Fix the job, not the price |
| Support hours per client a month | Under 4 | Fix checks, budgets and audit before the next client |
| Gross margin per client | Above 70% | Raise the fee or cap usage |
| Churn | Under 3% a month | Ask every leaver why |

## Risks

| Risk | What answers it |
|---|---|
| Local data is hard to get: one hand-built shop reader took 45 commits and was removed when no retailer answered (2026-11-04) | Published data first (Stats SA's averages, OpenStreetMap's branches); a retailer's own prices only with its permission or feed (F85); businesses that join supply their own |
| Website terms forbid reading | A source is turned on only after its terms are read (ADR 0023); every fetch obeys robots.txt (ADR 0068) |
| The grocers' own AI cooks and Google's local search | Puls competes on cross-shop, local, sourced answers, not a better chatbot |
| AI costs grow with use | Every request costed; caching cut a run by 80%; budgets that stop come in Phase 5 |
| Wrong answers | Checked in code; every agent measured before release |
| Nobody pays what we hoped | The 20 emails and ten conversations first; a pilot price first; services carry the bills |
| Xero or Sage builds it in | Sell the work between systems, outside their product |
| The framework comes before the agents that earn money | The framework's children are small and measured (a builder, docs, an example, the side-by-side); the demand check (F62) runs meanwhile, and its replies decide how long the framework goes first |
| One person | Ten clients is the first ceiling; checks, budgets and audit keep support under four hours a client; services capped at two days a week; no phase hurried for a sale |
| A data breach or a POPIA complaint | No hosting for a client before Phase 9's tenants and Phase 7's audit |
| The pace | One commit a step, reviewed; a phase is done only when its write-up is written and Louis has read it |

## What we are looking for

To be filled in by Louis: the ask (an amount, a partnership or a pilot business), what it pays for, and how to reach him.

## How we work through it

The repo's rules ([the development guide](src/docs/CLAUDE.md)): one step at a time, test first, each step a commit
Louis reviews; a feature holds about ten steps, bigger work is a parent with children; every paid run waits for his
go; every phase ends with a learning write-up. The TODO says which row comes next.

---
[Docs index](src/docs/README.md) · Related: [TODO](TODO.md) · [Work log](src/docs/work-log.md) · [Plans](src/docs/plans/README.md)
