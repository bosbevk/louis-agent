# Roadmap

> **Plan.** Where louis-agent is going and in what order: what it is, what it stands for, where it ends, what
> exists, the road to its releases, the rest of the work by area, and what could go wrong. **Elsewhere:** what is
> open and what was finished, one row each, in the [work log](src/docs/work-log.md); the why of
> each lasting choice in the [ADRs](src/docs/adr/README.md); the goal it all serves in [GOAL.md](src/docs/GOAL.md).
> The long plan this replaced (Louis, 2026-11-07) is at the tag `pre-roadmap`; the feature plans are drafts in
> [src/docs/plans/](src/docs/plans/README.md).

![The roadmap at a glance: four milestones, the engine and the API as packages, the web and phone shell, the first app, and the hosted platform](src/docs/diagrams/ROADMAP-overview.svg)

## In one minute

louis-agent is an AI bootstrap for .NET: a C# application framework in which the agent is already part of the app,
so a developer installs the packages, adds an identity and its packs, names a host and has an AI application
standing, instead of building the machinery around the agent first. (Bootstrap here means getting an app on its
feet, not the CSS library our web uses.) It sits a level above an agent framework such as Microsoft Agent Framework,
which gives the parts for agents and workflows and leaves the application around them to the developer.

Louis builds it to learn AI engineering, so the learning comes first and selling second (Louis, 2026-10-19). It
rests on four ideas (Louis, 2026-11-07). The engine is how an agent runs, an identity is who it is, a pack is what it can do, and a workflow is how one agent
delegates to another and decides on what comes back. The framework is open source under MIT
([ADR 0135](src/docs/adr/0135-licence-mit.md)) and ships as NuGet packages.

Nobody needs us for the loop itself: Microsoft's `FunctionInvokingChatClient` runs a model's tool calls for free.
What the framework adds is the control layer around it. You see what every request costs and can stop it, answers
are checked in code, guards are in code, and every agent is measured by evals that replay for free.

The focus now is the framework, and getting it ready for the bill checker, its first app (Louis, 2026-11-30). January
to February 2027 is the move from building louis-agent to using it to build things, so the frontend is frozen until
then: it moves only when core work needs it or to fix a defect. Puls, the South African assistant this started as,
is sidelined until further notice (Louis, 2026-11-30). It lives in its own repository on the packages, and nothing
here waits for it.

Behind the framework sits a bigger question, and answering it is the goal: what is the optimal way to organise AI
agents (Louis, 2026-12-01)? [The question behind it](#the-question-behind-it) says what he believes and how it is
measured.

## Build agents, not infrastructure

That is the framework's slogan (Louis, 2026-11-30), and it names the problem the framework is here to solve. A
developer starts with an idea, say an agent that checks a municipal bill, finds the charges that look wrong and
drafts a dispute letter. Before they get to that idea, they have to put together a lot of machinery. They connect
and configure the models, register the tools and run them, keep the conversations and sessions, write the agent's
identity and instructions, and manage its memory and context. They add approvals and who may do what, read
documents and images, store what must last, and log, trace and evaluate it all. Then come the API, the screens,
the deployment and the security. Only then do they build the app itself. Some of that work can't be avoided, but
no developer should have to work it all out again and write it again.

Three principles say how the framework changes that. First, the framework handles the machinery, so a developer
doesn't need to understand every part inside it to build an agent. Second, the developer defines the agent: its
identity, what it can do, what it is responsible for and how its work flows. That is where their attention goes.
Third, the app solves the real problem, and the framework makes the distance from an idea to a working agent much
shorter. The split into an engine, identities and packs serves this
([ADR 0027](src/docs/adr/0027-engine-identities-and-packs.md)): it gives a developer a way to think about an agent,
instead of a pile of unrelated settings files and service registrations.

The framework is judged by one question. How much code does a developer write that is about their own agent,
against code they write only to make an agent work? The first should be nearly all of it. The bill checker is the
first real test. If it can be built without going back to louis-agent again and again for another missing
abstraction, another way to plug something in or another piece of infrastructure, that is evidence the idea works.

The slogan is also a promise to keep as the framework grows. A framework meant to cut the bloat of the others can
become bloated itself, so a new feature starts only for a need that was shown, a defect, something that blocks a
release or a learning goal Louis names, and anything else waits as *Later* in the work log's open table.

## The question behind it

The framework is how louis-agent gets built, but there's a bigger question behind it, and finding out the answer
is the goal (Louis, 2026-12-01). What is the optimal way to organise AI agents? Most agents today are designed
around workflows: the work is drawn as boxes and arrows, and the agent follows the path. Louis's belief is that an
agent designed that way can't be truly useful or optimal. Agents should copy how real work gets done, by
individuals inside a hierarchy. Think of a working day. A meeting is planned, a client phones, and you skip the
meeting, because you own that client and you may change your own priorities. Nobody drew that path for you.

In this picture, one agent is the unit everything else is built from. It's an engine, an identity and tools,
given responsibilities and authority of its own. Teams, departments and the hierarchy above them are that unit,
repeated and connected. Inside its authority an agent decides for itself, and it hands a decision to a person only
when it can't make it, the way an employee goes to their manager. Workflows keep their place as a tool an agent
may use for a repeatable process, but they aren't what an agent is designed around.

It's a belief, not a result, and the research so far is mixed. A Google study measured 180 agent setups. A
coordinator over worker agents did about 81% better than a single agent on a task that splits into parts. On a
task that is one tight sequence, every multi-agent design did 39 to 70% worse
([Google Research, 2026](https://research.google/blog/towards-a-science-of-scaling-agent-systems-when-and-why-agent-systems-work/)).
Louis expects the belief to hold there too, because AI should be handled with the same abstraction as people.
Google did measure hierarchies: a central coordinator handing tasks to workers, and a hybrid of oversight and peers.
In Louis's reading, though, the agents in those designs were handed work. None owned work of its own or decided
inside limits of its own, so the study doesn't settle his question. In a company, a tight sequence is usually one person's job, so here it may be one agent who owns it.
So the answer is found by measuring, not by arguing. The experiments take one task that splits into parts and one
that is a tight sequence, and they drop interruptions in on purpose. Each task is built three ways: as a fixed
workflow, as a single agent, and as agents with responsibilities and authority. All three run through the same
eval, which scores the outcome, whether decisions went to a person at the right moments, and the cost. The
numbers, wins and losses both, are written up in [src/docs/learning/](src/docs/learning/).

The framework is the lab these experiments run on. Its engine, identities, packs, approvals, evals and priced
usage ledger are what they need, so the order of the work below stays as it is. The experiments are a learning
goal Louis named, F189, and it is a parent with six children.

### What it takes to find out

Three features already planned carry part of the load. F41 gives approval per effect in the chat, so a risky call
waits for a person. F42 gives the audit line, the one record of who decided what. F39's delegation, typed results
and one policy for a tree of delegations are how one agent hands work to another. F189 builds on all three.

The first child needs none of the new parts, and that's on purpose. A fixed workflow and a single agent can both be
built today, so the bench and the first numbers come first. Every later child is then measured against that
baseline, instead of against a guess.

| Child | What it adds | After |
|---|---|---|
| F189.1 | The bench: one task that splits into parts and one tight sequence, with interruptions dropped in, each built as a fixed workflow and as a single agent, scored by one eval on the outcome and the cost | F41.3 |
| F189.2 | Responsibilities and authority: an identity says what it owns and what it may decide, as limits in data that code checks | F42 |
| F189.3 | Escalation: a decision beyond an agent's authority goes up, with its reasons and options, to the agent above it or to a person, through the same wait an approval uses; the eval scores whether it went up at the right moments | F189.2 |
| F189.4 | The message contract: request, query, delegation, report, recommendation, escalation, decision and outcome as typed messages between agents | F39 |
| F189.5 | The organisation: teams and departments as configuration, who reports to whom, how each is reached and what each may know | F189.4 |
| F189.6 | The third design on the bench, agents with responsibilities and authority, run against the first two, and the write-up of the numbers | F189.5 |

Each child gets its own plan before its first step, as every feature here does. A live run of the bench is a paid
eval series, so each one waits for Louis's go.

### What must be proved, and how

The belief only counts if it could fail, so it's broken into five claims, each with what would prove it wrong.

| Claim | Proved when | Proved wrong when |
|---|---|---|
| Better outcomes on real work | On the task that splits into parts, agents with authority score higher than the workflow and the single agent | They score the same or lower |
| Worth the cost | That better score costs no more than a limit set before the runs | The extra cost eats the gain |
| It holds on a tight sequence too | On the form filled in step by step, agents with authority do as well as the workflow or better, at no more than the cost limit | The workflow wins clearly there, as Google's study found for the multi-agent designs it measured |
| Escalation is right | Agents hand up the decisions beyond their authority and keep the ones within it, against a list marked by hand | They hand up too much, or decide what they may not |
| Interruptions are handled | An unplanned event mid-run is handled without a path drawn for it | The organisation fails on it as often as the workflow |

The bench is set up so that only the design changes. All three designs get the same model, the same tools, the same
instructions in substance, the same budget and the same limit on rounds. The interruptions are scripted, so each
design meets the same event at the same moment. The two tasks are a small business's working day, with planned work,
client calls and a supplier's delay, and a form filled in step by step, such as a dispute of a municipal bill.

Each run is scored on four things. The outcome is scored by facts checked in code and criteria a judge marks. The
escalations are compared with the hand-marked list. The cost comes from the usage ledger, and the failures from
F42's audit lines. Models vary from run to run, so each design runs several times on each task.

The limits that decide a claim, such as how much better counts and how much extra cost is too much, are written
down before the first live run. Setting the bar after seeing the numbers would prove only what was hoped. Every run
is recorded, so it can be replayed and checked again for free.

## Where it ends

The framework's end goal is to become a tool over MCP, so that you can ask an AI "build me a system" and the
framework builds it: a site, an agent, or an app such as a maintenance system. Louis named it on 2026-11-27: "a safe
way for AI to generate APPS with my framework". MCP is the open protocol an AI client such as Claude uses to call a
server's tools.

An app can be built two ways, both over MCP. The AI writes a description, data the framework checks and builds from
parts tested by hand, and that is the way we call safe. Or it writes code on the framework's packages, for what no
description can say yet, and a person reviews that code. Either way a person confirms what goes live
([ADR 0136](src/docs/adr/0136-an-app-is-built-from-a-description-or-code.md)).

Templates are what make that reliable (Louis, 2026-11-30). A template is a whole starting project a person wrote and
tested, kept as an asset of the framework, so the AI doesn't invent boilerplate of its own each time. The kinds he
named are a mobile app with an agent (on the MAUI Blazor shell of the second milestone), a web app with an agent, an
API for a business's agent, an agent that processes documents and a customer support agent.

A developer would describe the app, say "a mobile app that checks municipal bills and prepares disputes", and pick
a template. Their coding agent then asks the framework's MCP server what it has: the templates, the identities, the
packs, what each connects to and the settings each takes. Four kinds of tool would do the work there: one finds the
templates, one says what a template needs, one generates the project, and one checks the result. The project comes
out with the agent registered, the API configured, the screens made and the packs connected. It is then built,
tested and run against its evals, and the developer configures, tests and deploys it from there.

MCP is only the way in, and the templates and the tools that generate from them are what make the project's shape
dependable. A template is hand-tested like the parts a description is built from; the code a developer or their AI
writes on top of it is reviewed like any code, as ADR 0136 says. This is how louis-agent becomes more than a
framework for agents: a platform for building apps around them, where developers spend their time on the product
and the framework carries the machinery. Today there is one template, the starter site (`dotnet new louis-site`),
made with .NET's own template tool, and the MCP server hands a client the packs' tools but has no template tools yet.

It comes one kind of description at a time. The first is a diagram, drawn from its JSON by a tool on the MCP host, as
the docs already draw theirs. The second is a website with an agent, from one record per business (F133). The third
is records with an agent, with a maintenance system as its test. None of these is built yet. Each product we make,
such as the bill checker, is also proof that the framework can carry it.

## What exists

The engine runs an agent's tool loop on Microsoft.Extensions.AI, streams every answer, and talks to Anthropic, OpenAI
and Ollama through one interface. Every request is priced in the usage ledger and traced through OpenTelemetry (F52).
A chat keeps the system prompt and tools it started with (FX4), a model that is busy before it says anything is asked
again (F8), and a chat survives a restart of the API (F43.1). Budgets warn, ask or stop, per chat, task, run, day or
month (F7). Each tool declares its effect as MCP's four hints, such as whether it only reads (F41.1), and a chat finds
a tool it needs instead of carrying them all (F97.3). A photo or a PDF reaches a pack's tool (F171.1). Every tool
call goes through an audit record, a call that changes something written to the disk before it runs, and an engine
with no record runs no tool (F42.3.1, [ADR 0144](src/docs/adr/0144-auditable-tool-execution.md)).

An agent asks another by one address, on the same server or another one (F127.3), and an identity may run a fixed
sequence of the agents it calls (F176). A host names its parts with one builder, and an agent is one package a host
adds with one line (F140, [Ship an agent as a package](src/docs/guides/ship-an-agent.md)). An eval is one file of
conversations beside its agent, graded by facts in code and a judge, and replayed for free
([ADR 0134](src/docs/adr/0134-an-eval-is-one-file-of-conversations.md)). A triage team, the example outside our own
agents, has its service, its pack, its identity and one recorded run on the site (F106.3.1, F106.3.2, F106.3.4).

Every site is built on the framework's web: an admin its areas plug into, accounts a site opts into, and three themes,
glass, flat and After hours (F59, F61, F144, F185). Two sites run in Azure, deployed from GitHub on every merge:
louis-agent.dev, which sells AI work for a business with Orbi in its corner, and framework.louis-agent.dev, which
shows the framework (F109, F164, [ADR 0112](src/docs/adr/0112-the-site-sells-first.md)). Both have a `/now` page
that shows what is being built and what just landed, read from this repository on GitHub (F172). The [work
log](src/docs/work-log.md) has every row.

| What | Result | Measured |
|---|---|---|
| Prompt caching | A demo run from $0.66 to $0.13, all 10 fixes still correct | Engine benchmark |
| Tool sets per conversation | The fixed part of each request from about 48,500 to 24,400 tokens | Engine benchmark |
| Skills loaded only when asked | The guide's fixed prefix 14% smaller | Measured live (F129) |

## The road to the releases

The framework reaches people in four milestones, one after the other (Louis, 2026-11-30). Each is something a person
can pick up and use without waiting for the next. The first is the developer framework, and it needs nothing of our
website or our hosting. The second gives it a web and a phone face. The third is the first app built on it, and the
fourth opens a hosted service to many businesses. The framework's own website and the showroom stay public the whole
way: they show the framework, and they aren't the hosted service.

### When, at the pace so far

The dates below come from how fast the work has gone, measured in git on `main` from 2026-11-02 to 2026-11-30.
Something was committed on 28 of those 29 days. A child of about ten steps took one day of work: F41.1, F43.1, F8,
and each of F140's three children. A parent of three or four children took two to three days (F7, F140, F166), and a
big one of eight took four (F127). So a step is worth about a tenth of a day, and a week holds about six days of
work. These are estimates, not promises. They are checked again each time a milestone closes, and they leave out any
days off in December. The first two dates were moved on 16 December 2026, since F36 came in
ahead of the rest of F42.

| Milestone | Work left | Days of work | Expected |
|---|---|---|---|
| 1. The engine and the API | F41.3 (2), FX305 (half a day), F42 in five parts, a framework specialist skill first (5), F39 Part A with its draft rewritten first (3), F106.3.3 and F106.3.5 (2), F106.2 (1, plus a tester's own time), F106.4 (3), F74's six jobs (3) | About 19 | End of January 2027 |
| 2. The web and the phone | The shell part of F171.6, and its package | 2 to 3 | February 2027 |
| 3. The first app | F171.2 to F171.8, about 51 steps by their plans (7); with them what the bill checker needs of the framework: F43's accounts and tenants, not planned yet (4), F157's four children (3), F181's usage unit (2), F11's usage view checked against the bill (2), F183's hard limit (2), F6's estimates (1), F180's second model (1), F184's shared budgets (1) and F190's scheduled tasks (2) | About 25, plus each store's review | In the stores in mid-February 2027 |
| 4. The hosted platform | F42 at a hosted service's level, F108, F51 | Estimated when the first app is out | From March 2027 |

The paid runs on the way, such as F42's injection simulations and F106.4's measured side-by-side, each wait for
Louis's go, and the dates assume he gives it within the day.

### What is out today

The framework is already a set of NuGet packages. Since 2026-11-21, 27 of its projects are packages on GitHub
Packages. Each reads its version from a tag of its own name, such as `LouisAgent.Core-0.1.0`, and Puls installs
them from there ([ADR 0130](src/docs/adr/0130-the-framework-is-published-as-packages-one-tag-each.md)). The feed stays
GitHub Packages while the versions are `0.x`, and moves to nuget.org at the first stable 1.0. But Core is still at
0.1.0, the version tagged that day. So the builder, the budgets, reliability, durable sessions and the tools' effects
reach no one outside this repository yet, and the 0.1.0 packages still carry the old PolyForm licence. The next
release of each carries MIT ([ADR 0135](src/docs/adr/0135-licence-mit.md)).

So from now on a package is tagged again as each feature lands (Louis's pick, 2026-11-30). The apps on the framework
get the work as it comes, the versions stay `0.x`, and a version on GitHub Packages can be withdrawn while the
framework settles. Before the first of those releases, the workflow that proves the packages from outside
(`consume-packages.yml`) moves to the builder: it still makes an engine with its constructor, which is no longer
public since the builder became the only way in.

### 1. The engine and the API, as packages

A developer installs the packages, writes an identity, adds packs, names a host's parts with one builder and runs an
agent, without our site or our servers. The API comes with it as a headless host they run on their own machines and
reach from their own web page, phone app or other client. It doesn't need our tenants or subscriptions. It does need
proper sign-in, safe settings, and no way for one user to carry on another user's chat. A single install keeps its
own users safe with the host's own security. Today a chat remembers who opened it, but no route checks a later caller
against that, so that fix is the API's first job (FX305).

What comes first, in order. F41 closes: approval in the chat, then typed drafts. Then comes F42, safety and audit. It
holds one untrusted-content frame for pages, documents, tools and delegated answers, and the audit log of every action
with an effect and who approved it. It adds the browser's guard against an address that turns internal, and the
injection simulations. Its audit line is the one record of what an agent did: when a workflow later recovers from bad
data, each attempt is an audit line too, never a file of its own (Louis's pick, 2026-11-30). F42's controls for a
service with many customers, such as rate limits per customer, wait for the fourth milestone.

Then F39 Part A, the workflow. It brings one delegation function, typed results checked in code and a decision made in
code. A hand-off carries the conversation across, and one policy limits the whole tree of delegations. Its typed
results read a delegated answer inside F42's frame, which is why F42 comes first. Then the triage example gets its
real workflow and its second department (F106.3.3, F106.3.5). Someone who has never seen this repository tries the
docs (F106.2). And the same small app, with sign-in, a cost limit and an eval, is built in Microsoft Agent Framework
and beside it in ours, and measured by the slogan's question: how much of the code is about the agent, and how much
only makes it run (F106.4, Louis's pick, 2026-12-01). Once F41.3 is done, the experiments of
[the question behind it](#the-question-behind-it) can begin beside this list.

Then the packages are hardened, the six jobs of the [Phase 10 draft](src/docs/plans/phase-10-engine-package.md)'s
Stage A (F74), and the engine release is tagged.

| Job | What it proves | Where it stands |
|---|---|---|
| Core lends its internals to no host | A developer gets only the contracts we support | Core still opens its internals to the API and the orchestrator |
| The public surface declared with PublicApiAnalyzers | A change to what developers call is seen and meant | Not started |
| A build anyone can repeat | The same source makes the same package, and a debugger steps into it | Source Link is on, but the symbols never reach the feed: GitHub Packages takes no symbols package, so the PDB goes inside the package. Lock files and central package management are still to come |
| Each package validated against its last release, with a hash of every embedded prompt | A broken contract or a changed prompt can't slip into a version | Versions come from tags today; the validation and `prompts.sha256` are still to come |
| A consumer outside the repository | The packages work with nothing of this repository around them | A project outside restores the packages and runs an agent; it gains a recorded run replayed for free |
| A publish Louis approves | Nothing reaches the feed by accident or through a borrowed action | The run's own token and a guard against a dependency nobody can restore; a release environment, actions pinned by their SHA and a provenance record are still to come |

NuGet's audit of packages with known holes needs nothing new: on .NET 10 it runs on every restore, and checks the
packages ours depend on too
([Microsoft](https://learn.microsoft.com/en-us/dotnet/core/compatibility/sdk/10.0/nugetaudit-transitive-packages)).
F44 no longer has a licence or a feed to settle; it keeps the engine's speed on every ledger row, and its traces and
metrics leaving the process.

### 2. The web and the phone

`LouisAgent.Web`'s components are packages already, and the chat is among them. Beside them comes
`LouisAgent.Web.App`, a .NET MAUI Blazor Hybrid shell: a native Android and iPhone app that shows the same Razor
components through a web view inside the app, and talks to an agent API. Any phone app of ours runs on it, and an
app's own screens stay in its own repository. It is planned in [F171.6](src/docs/plans/F171-the-bill-checker.md), on
MAUI 11, which shipped on 2026-11-10 and is supported until 2028-05-09; MAUI 10's support ends on 2027-05-11
([Microsoft's MAUI support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/maui)). An iPhone
build needs a Mac with Xcode. The frontend freeze allows it, since the first app needs it.

### 3. The first app

The bill checker, in its own repository, on the released packages ([F171](src/docs/plans/F171-the-bill-checker.md),
from F171.2 on). Each person's account owns their bills, with their consent, their subscription and deletion, and
their bills are kept apart from everyone else's (F171.5).

The bill checker needs more of the framework than that, and it comes in this milestone, beside F171's children
(Louis, 2026-11-30). Accounts and tenants (F43). The Google suite (F157). Cost the app can see and price: a usage
unit of its own with its margin in it (F181), estimates before a run (F6), a hard limit that reserves a request's
cost before it is sent (F183), budgets one total every copy of the API reads (F184), and the usage view checked
against the provider's bill (F11). And a second model that takes over when the first keeps failing (F180). And agent
tasks that run on a schedule, such as the reminder 14 days after a dispute and the monthly report, telling a person
only what is new (F190). F157's plan was written for a business's own Google, its sheets and booking requests, so
what the bill checker takes from it is settled when its plan is read again.

This milestone is also the slogan's first test. Every time the bill checker has to wait for something new in the
framework, that shows a part of the machinery a developer still has to build themselves (see
[Build agents, not infrastructure](#build-agents-not-infrastructure)).

### 4. The hosted platform

Businesses and their customers on our hosting, on the accounts and tenants the bill checker brought (F43), with
every chat, every row of usage, every budget and the admin each belonging to one tenant. F42 is brought to the level
a hosted service needs, with rate limits and abuse protection across customers. Retention, deletion and data
protection are handled for each business, the admin becomes a role of a signed-in person (F108), and the hosting
takes public traffic (F51).

### Later: the engine's own repository

Stage B of the Phase 10 draft moves the engine and its general packs to a repository of their own, history kept.
It waits for the engine features: knowledge and retrieval (F45), long chats (F9), settings per role (F10), a tool
changed mid-chat, planning and a self-check (F98), computer use (F101), images for the coding agent (F179), and what
is left of the coding identity (CL17). The engine running its own tool loop (F186) gates no release: it stays Later
and starts only for a shown need.

## The rest of the work, by area

The open rows of the [work log](src/docs/work-log.md) are the build order, and this table groups them by area. The
road to the releases above says which come first.

| Area | What | Why it matters | Status | Ids |
|---|---|---|---|---|
| The framework's track | The builder, the docs, the example outside our own agents, the side-by-side with Microsoft Agent Framework, the packages hardened, the evals | The framework, proved | Now, the road to the releases; the builder and the evals are built | F106, F140, F74, F44, F126 |
| Checked and guarded | Chats that keep their tools, drafts a person approves, safety and audit | Guards in code | Now: FX4 done; F41 being built, then F42 | FX4, F41, F42, FX305 |
| Orchestration | The workflow: one delegation function, hand-off, typed results checked in code, one policy over the tree | Checked, not trusted | Now, after F42 | F39 |
| The first app | The bill checker: a photo or a PDF of a municipal bill checked against the tariffs, the dispute drafted, a phone app with a subscription | The framework carries a real product | Now, after the engine release; F171.1 done | F171, F43, F157 |
| Cost | Budgets that warn, ask or stop are built; estimates, the usage view checked against the bill, a hard limit and budgets shared across copies remain | Cost you can see and stop | F7 done; F181, F6, F183, F184 and F11 with the first app | F7, F181, F6, F11, F183, F184 |
| Models | Retries are built; a second model when the first keeps failing, model limits and local models remain | Your data, your model | F8 done; F180 with the first app, F15 Next | F8, F180, F15 |
| Their systems, no code | Someone else's MCP server plugged in as a pack, with our guards around it | Their systems | Next | F36 |
| The hosted platform | F42 for many customers, the admin as a role, hosting for public traffic | Safe for many businesses | After the first app | F108, F51 |
| The sites | louis-agent.dev and framework.louis-agent.dev: their guide, their pages and the chat on any website | The offer, shown | Frozen until core work needs them (Louis, 2026-11-30) | F146, F147, F145, F139, F141, F138, F125, F131, F132, F130, F133, F137, F143 |
| Later | Knowledge and retrieval, long chats, settings per role, the CLI and Rider on the agent API, the engine's own loop, and the rest | The engine's own repository waits for them | Later | F45, F9, F10, F47, F186 |

**Checked and guarded** ([draft plan](src/docs/plans/phase-7-checked-and-guarded.md)). F41 makes each tool's
declared effect the thing a host's policy reads, to run a call, ask a person first or refuse it, and turns what an
agent proposes into a typed draft code checks. F42 then adds the untrusted-content frame, built in F42.2, the
audit log, rate limits and the injection simulations as the red-team suite. F42's audit line is the one record of what an agent
did, so nothing else keeps a log of its own (Louis, 2026-11-30); its controls for a service with many customers
belong to the hosted platform.

**Orchestration** ([draft plan](src/docs/plans/F39-orchestration.md)) builds the workflow, an engine capability and
never an identity (Louis, 2026-11-07: "abandon the workflow identity idea"). It comes after F42, since its typed
results read a delegated answer inside F42's frame. The draft's recovery contract was in its dropped Part B; when
the triage workflow needs it, each recovery attempt is one of F42's audit lines.

**Their systems** ([draft plan](src/docs/plans/F36-mcp-packs.md)). An MCP client with our guards around someone
else's tools, listed once when the host starts, and annotations that only tighten approval. Every pack stays
convertible to MCP until then (ADR 0028).

## Risks

| Risk | What answers it |
|---|---|
| The framework is built and never used | The release focus (Louis, 2026-11-30): a new feature starts only for a shown need, a defect, a release blocker or a learning goal he names; the bill checker is the first app on the packages |
| The framework grows as bloated as the ones it means to replace | The slogan's measure: the code a developer writes about their own agent against the code that only makes an agent work, tested first on the bill checker; a feature starts only for a shown need |
| The belief behind it turns out wrong, and workflows win | The experiments measure it, and the write-up says so either way; workflows stay a tool the framework has (F39) |
| AI costs grow with use | Every request costed; caching cut a run by 80%; budgets warn, ask or stop |
| Wrong answers | Checked in code; every agent measured by its evals before release |
| The tool loop belongs to Microsoft.Extensions.AI | F41.2's proof tests hold each behaviour the approvals rely on, on every build; an engine loop of our own (F186) starts if an upgrade breaks them |
| Website terms forbid reading | A source is turned on only after its terms are read (ADR 0023); every fetch obeys robots.txt (ADR 0068) |
| A data breach or a POPIA complaint | No hosting for a business before F43's tenants and F42's audit; the bill checker keeps each person's bills apart (F171.5) |
| One person | One commit a step, reviewed; the frontend frozen while the framework gets ready |

## How we work through it

The repo's rules ([the development guide](src/docs/CLAUDE.md)): one step at a time, test first, each step a commit
Louis reviews; a feature holds about ten steps, bigger work is a parent with children; every paid run waits for his
go; every feature ends with a learning write-up. The work log's open table says which row comes next.

---
[Docs index](src/docs/README.md) · Related: [Work log](src/docs/work-log.md) · [Plans](src/docs/plans/README.md)
