# LouisAgent.Api.Evals — design

> **Kind:** library (`net11.0`) · **Path:** `src/hosts/LouisAgent.Api.Evals/` · **References:** LouisAgent.Evals,
> LouisAgent.Api · **Used by:** LouisAgent.SiteApi, LouisAgent.SiteFrameworkApi, the demo's LouisAgent.CodingApi, and their tests
> **Also shows:** `component`

![What a site's API takes for its agents' evals: its routes behind the admin key, a desk that runs one run at a time, the work that plays a run, and its settings](diagrams/LouisAgent.Api.Evals.svg)

## Purpose

This project is how a site runs the evals of its own agents. A site's API program takes it with two lines, and from
then on someone with the admin key can start a run of an eval, follow it while it plays, stop it, read it once it
has ended, correct the judge on a mark, grade it again, and copy a conversation back to its file, all over the site's
own API. The playing and grading are [LouisAgent.Evals](LouisAgent.Evals.md)'s; this
project serves them, one run at a time, in the background of the host.

The doc follows a run from the start: how a site takes the evals, how a start is checked, how the run goes on after
the answer, how a person stops it, how it reaches the agent, what a person does with a run that has ended, and what
its settings are.

## How it works

![The eval library a site's API maps: a run asks the agent over the sessions API like any app, keeps its file in the data folder, and its recordings are the engine's](diagrams/LouisAgent.Api.Evals-component.svg)

### 1. A site takes the evals

A site's program names the evals as one part of its web host, `.Evals()` in `AddLouisAgent` (F140.2). The part reads
the evals' settings once, registers their services, `AddEvals`, with the judge on the host's provider and its ledger,
and maps their routes on the API's group in the routes stage, behind the admin key the API's part read. The services
read the host's eval files from its catalogue as the routes are mapped, so a wrong one still stops the host at
start-up with its reason, and they hold the run desk and the routes' handlers. The routes are all behind the admin
key:

| Route | What it answers |
|---|---|
| `GET /v1/admin/evals` | Every eval this host has: its name, its agent, how many conversations, its last run in short, the run that one is compared with, and its last live run that finished, whose costs a page estimates the next one from |
| `POST /v1/admin/evals/{name}/runs` | Starts a run, from a body of its kind (`live` or `replay`) and its repeats (1 or 3), and optionally the `model` and `effort` the run plays on: `202` with the run's address in `Location` |
| `GET /v1/admin/evals/runs/{id}` | The run as it is kept, running or ended |
| `DELETE /v1/admin/evals/runs/{id}` | Stops the run going: `204`, then the run keeps itself as stopped. A run this host doesn't have is `404`, one that isn't going `409` |
| `POST /v1/admin/evals/runs/{id}/regrade` | Grades a kept run's answers again against the eval file as it is now: `202` with the new run's address |
| `PUT /v1/admin/evals/runs/{id}/{conversation}/{repeat}/{turn}/criteria/{criterion}/flip` | Flips a criterion's mark, with a body of a one-line note or none: `204` |
| `DELETE` at the same address | Puts the judge's answer back: `204` |
| `GET /v1/admin/evals/runs/{id}/{conversation}/as-file` | The conversation as a block for its eval file, with the page the file gives it |
| `GET /v1/admin/evals/{name}/runs` | That eval's runs in short, the newest first, each with its criteria missed or flipped |

Every answer is the run's own JSON, so what the API sends is what the run's file holds. A run in short carries what
it cost the agent and the judge, and their currency, so a list needs no second read to price it.

![Its classes: the startup registers the desk and the handlers, a handler checks a start and hands the desk the work, which plays the run and keeps it](diagrams/LouisAgent.Api.Evals-classes.svg)

### 2. A start is checked first

`EvalHandlers` asks every reason to refuse a start before anything runs, one guard after another, each with its own
answer. An eval this host doesn't have is a `404`. A body that doesn't read, repeats other than 1 or 3, a host with
no data folder, a live run on a host that keeps no recordings, or a replay with no live run of that eval that
finished, is each a `400` that says why. A run already going is a `409`. A replay plays the live run's repeats back,
as many as it recorded, whatever the body asked.

The body may also name the pair the run plays on, a `model` and an `effort` together (`sonnet` and `low`), and a start
that names none plays on the host's own. Half a pair or an effort that isn't one is a `400` naming the effort words. A
live run on a pair the host has no profile for is a `400` listing the pairs it has, its own marked (`RunPairing`). A
replay that names a pair plays back the newest finished live run on that pair, and one that names none the newest of
any; if no finished live run was on that pair, that is a `400` too. A replay also asks whether the pair still answers
on the model its run recorded. If the host's profile for it has moved to another model, the replay is refused, naming
the pair and both models; the run is to be played live again.

A run's id is its start time to the second and the eval's name. A start in a second another run of that eval started
in takes the next second, so an id names one run.

![A start, step by step: every refusal asked first, then the desk's one slot, then 202 with the run's address](diagrams/LouisAgent.Api.Evals-flow.svg)

### 3. The run goes on after the answer

The start answers `202` at once, and the run plays on in the same process. That is Microsoft's Asynchronous
Request-Reply, with one thing left out: the run's address keeps answering the run once it has ended, since running
and ended are the same record.

`RunDesk` holds the one run that is going. It is a hosted service, Microsoft's `BackgroundService`: a start takes its
one slot under a lock and hands it the run's work, so two starts at the same moment can't both win, and the host
waits for the run when it shuts down. A failure inside the work is logged, and the slot is free again whatever
happened. A run cut off by a shutdown stays running in its file, and the desk reads a stored run that says running
and isn't its own as could not finish, so no clean-up job is needed.

A run's end and the free slot are one step. When the work keeps its end, finished, stopped or could not finish, it
does so through the desk's end step, which writes the file and frees the slot under the same lock a start takes. A
read of a run takes that lock too: `ReadRun` and `ReadRuns` read the store and judge what they find in one step, and
`ReadRunOrGoing`, for a run whose first save may still be to come, falls back to the run going by its id in that
same step, so a read never answers one run's id with another that took the desk in between. So
whoever reads a run as ended can start the next at once, and a read that comes while the end is written waits for
it, rather than seeing the run as it was and judging it against a slot already free, which would call it cut off.
Only a run's own end frees the slot, so an old run's clean-up never frees it from under the next. The lock is only
ever held around those synchronous steps, each a small method of its own, never across an await.

### 4. A person stops a run

A run can be stopped while it plays, and the stop takes effect at once. The `DELETE` route asks the desk to stop the
run by its id. The desk holds a cancellation source for the one run going, and `TryStop` cancels it under the same
lock a start takes, so a stop can't land between a run ending and the next one starting. It answers whether that
run was the one going.

The run's work gets two signals, as `RunSignals`. `Stopped` is a person's stop alone. `Playing` joins it with the
host's shutdown, and that is what the runner plays under. So when the play is cancelled, the work can tell why. On
a person's stop it keeps the run as stopped, with everything graded before the stop and the reason "A person stopped
the run". On a shutdown it leaves the file as it was, running, which the desk reads as could not finish when the
host comes back, as above.

The work reads why it ended from those signals, not from the kind of error it got. A stop or a shutdown doesn't
always reach the run as a cancellation: the stream of the agent's answer can break first, with an `IOException`,
and which of the two comes first is a race. So an error of any kind while `Stopped` is set is a person's stop, an
error while only `Playing` is set is the shutdown, which writes nothing and hands the desk a cancellation, and
only an error with neither set is a failure, kept as could not finish with its reason.

The conversation in play is cut off part way, so its turn costs what it had spent and no more. The session the play
opened is still closed: reading the answer to the session's creation ignores the stop, so a session created at the
moment of the stop is known and deleted, never left open. A stopped run is never the run a replay plays back, nor an
eval's last live run, since both must have finished.

![A run started and followed: the start is answered at once, the run plays on in the background and is kept after each conversation, and its address answers it](diagrams/LouisAgent.Api.Evals-sequence.svg)

### 5. A run reaches the agent as any app does

`RunWork` is one run's work. It saves the run as it starts, then plays it with the evals' runner, keeping it in its
file after every conversation, and keeps it as could not finish with the reason when something fails part way. It
asks the agent over HTTP at the program's own address, the port it listens on at the loopback address, with the
instance's own key, so the engine and the API hold no eval code and the agent that is measured is the one visitors
get. Each ask may take ten minutes before its answer starts.

An agent the open door lets visitors reach, as the site's guide, is reached the same way. The door tells an
operator's run, a request with the instance's key that names a run, from a visitor's: it gets the identity exactly
as a visitor does, its own toolsets and nothing the body asks for, but keeps its run tag and its recording, isn't
counted against the day's cap, and isn't tagged as a visitor's in the ledger. A chat the agent asks for in the run
also keeps how deep it sits and the turn it was asked from, so it is held to an asked chat's limits
([LouisAgent.Api](LouisAgent.Api.md)). In the audit record a run's turns name the instance's key it presented, as a
shared key named by its setting, `Api:ApiKey`, never a visitor and never a person.

Every run records the models it was played on, which the host resolves once and `RunWork` holds as its `RunModels`.
The agent's is the model of the pair the run was asked for, read from the profile that pair belongs to, or the host's
own model when it named none, and every session of the run opens on that pair. The run records the pair as well, as
the model and effort it was asked for; a replay and a re-grade keep the pair of
the run they play or grade, and a re-grade needs none of the host's profiles. The judge's is
read from the very settings the judge's client is built from, so what a run says it was judged by is what judged it. A
live run records both. A replay asks neither model: it plays back the live run's answers and its judge's marks, so it
records the live run's two models, whatever the host runs now. A re-grade asks no agent, so it keeps the graded run's
agent model and records this host's judge ([ADR 0143](../adr/0143-a-run-records-what-it-was-measured-on.md)).

The judge's client is `EvalsStartup.JudgeClient`. It runs on the profile `Evals:JudgeProfile` names, with that
profile's provider and key, on the judge's model, and every request reasons at the judge's own thinking,
`Evals:JudgeThinking`, never the profile's, so an agent run at low effort doesn't judge at low effort too. The
programs name Anthropic's profile and Sonnet 5.5, thinking high. So every run is judged alike, whether the agent ran
on Haiku, Sonnet or a model on Ollama, at whatever effort. Then comes the judge's replay
when the host keeps recordings, then the host's usage ledger, so a live mark is priced under the grading purpose and
a replayed one is a known 0. Its rows carry the run's id and the conversation's task, as the agent's do, so the ledger
alone can say what judging one run cost.

That ledger is the host's own, the one `AgentHostContext.Spending` hands on with its running total, never a second
one opened for the judge, so a budget on a run counts what judging it spent beside what the agent spent. Over it all
sits core's `BudgetCheckingChatClient`: when the site takes budgets, `RunWork` hands their `IBudgetCheck` to the
conversation player and the regrader, which put it on the grading scope, so each of the judge's requests asks the
budgets first, as the agent's do through the sessions API. At a budget the judge fails before anything is sent, and
the run stops, naming the budget.

*Decided in:* F126.3.1, F126.3.4, F7.2, [ADR 0134](../adr/0134-an-eval-is-one-file-of-conversations.md).

### 6. A run that has ended: flipped, re-graded, copied

A person can correct the judge on a criterion's mark, at the mark's own address: the turn and the criterion count
from 1, as the pages show them. `ConversationHandlers` asks every refusal first: `404` for a run, a conversation, a
repeat, a turn or a criterion the run doesn't have, `409` while the run is the one going, since its file is still
being written, and `400` for a body that doesn't read or a note of two lines or over 200 characters. The store then
changes the run in its file under its lock (`RunStore.Change`), reading and saving as one step, so two flips sent at
once on two marks of the same run both stay.

A kept run can be re-graded. The route makes a run of the kind `re-grade`, its id from the store's `NextId` as a
start's is, naming the run it re-graded and the live run its answers came from: a re-grade of a replay or of a
re-grade names the same live run, so the judge's new answers go into that run's recording. It goes through the desk
like any run, one at a time, and Stop stops it. Its work, `RunWork.ForRegrade`, is kept, stopped and failed by the
same `KeepAsync` as a run's, and asks no agent. It is refused with `400` on a host with no data folder, `404` for a
run the host doesn't have or one whose eval is gone, and `409` while any run goes. It starts with no ask, since it
asks the judge only for what changed and the run says after what it spent.

A run's conversation is answered as a block for its eval file, to copy and change: its asks, facts and criteria from
its first repeat, written by the file's own options, with the page the eval file still gives it, since a run
doesn't keep it.

*Decided in:* F126.4, [ADR 0134](../adr/0134-an-eval-is-one-file-of-conversations.md).

## Structure

```
src/hosts/LouisAgent.Api.Evals/
├── EvalsStartup.cs     # AddEvals (AddLouisAgentEvals by hand), MapLouisAgentEvals, the judge's client
├── Hosting/EvalsPart.cs # Evals(), the evals as a part of a web host (F140.2)
├── EvalHandlers.cs     # the evals' and their runs' routes, a start's and a re-grade's refusals first
├── RunDesk.cs          # the one run going, as a hosted service, and its stop
├── RunSignals.cs       # a person's stop, and the stop the play runs under
├── RunModels.cs        # the agent's and the judge's models, as the host resolved them, which each run records, and which model a pair answers on
├── Runs/RunPairing.cs  # what a start asks about the pair a run plays on: readable, here, played before, still the same model
├── RunWork.cs          # one run played over the sessions API, or re-graded, and kept
├── Conversations/      # ConversationHandlers, FlipRequest: a mark's flip, and a conversation as a block
├── EvalsOptions.cs     # the settings, read once
└── Messages/           # EvalsApiMessage and its Holes/
src/tests/hosts/LouisAgent.Api.Evals.Tests/     # the routes, the desk, the judge's replay, a replayed run
src/tests/hosts/LouisAgent.Api.Evals.Testing/   # EvalReplay: an eval replayed from recordings, as one test; a package
```

## Configuration

`EvalsOptions` is the host's `Evals` section, bound and checked as the host starts; a value out of range stops it
there, naming the key. The evals always ask the agent at the program's own address, on the loopback address and
its own port, with the API's own key, `Api:ApiKey`, read from the API's settings as they read its admin key, so
neither is a setting of theirs.

| Setting | What it does | Without it |
|---|---|---|
| `Evals:DataFolder` | The folder the evals' runs are kept in, in `evals/runs/` under it | A start is refused: nowhere to keep a run |
| `Evals:JudgeProfile` | The profile in `Llm:Profiles` the judge runs on, its provider and key, whatever the agent runs on; a name the host doesn't list is refused, naming the setting, when the judge's client is made | The host's own profile |
| `Evals:JudgeModel` | The judge's model, on the judge's profile | That profile's own model |
| `Evals:JudgeThinking` | How hard the judge thinks: `low`, `medium`, `high` or `off`, whatever the profile's own thinking says | Its provider's default, medium on Anthropic |
| `Evals:TurnTime` | How long the agent may take over one turn before its answer starts | 10 minutes |

A live run also needs the engine's replay folder, `Agent:ReplayDirectory`, so every live run can be replayed; the
site's container and Azure settings files set it to `/data/recordings`. Nothing is recorded unless a session asks to, and a
visitor's never does.

## Tests

`LouisAgent.Api.Evals.Tests` runs the API in memory with the evals mapped, a test identity whose folder holds an
eval, a fake model for the agent and one for the judge. `EvalRoutesTests` holds the routes: the admin key, the
list, a live run started and read until it ends, a second start refused while one runs, each refusal, and a going
run stopped with `204` and kept as stopped, a stop of a run that isn't going refused. `RunDeskTests` holds a cut-off
run read as could not finish, and a stop that cancels the going run's work. `Conversations/FlipRoutesTests` holds a
flip and its undo, every refusal and two flips at once, and `AsFileRouteTests` the block; `Regrades/RegradeRouteTests`
holds a re-grade, its refusals, its stop, and a replay that plays again after a criterion was reworded. `JudgeReplayTests` proves the engine's replay client
serves the judge's typed call, and `ReplayRunTests` holds a live run recording and a replay giving the same marks
with no model called, or stopping when its recording is out of date.

`LouisAgent.Api.Evals.Testing` holds `EvalReplay`, which a product's tests use to replay an eval from recordings kept
in git, on the product's own API in memory, facts only, with no key. It is a package, and a product takes it at 0.1.0.
It builds that API on the API's public building blocks, `AddLouisAgentApi`, `UseLouisAgentKey` and `MapLouisAgentApi`,
with the environment Production and the application's own folder as its content root (`AppContext.BaseDirectory`,
which is the test project's output folder), whatever an `ASPNETCORE_` or `DOTNET_` variable says. The host is built
empty, so it never reads a settings file, an environment variable or a secret, not even one that is broken, and its
configuration holds only the settings handed in and the replay's own key. The product's packs
are another matter: they read their settings from the process environment, where the replay writes the handed
settings for its run and restores them after, so a variable it isn't handed still reaches a pack. For that reason one
replay runs at a time in a process. It replays each conversation its recordings hold
and answers their ids, so a test says which it expects and an eval that grew past its recordings can't pass by
replaying nothing. The guide's is
`GuideEvalReplayTests` in `LouisAgent.Site.Tests`.

## Limits and plans

One run goes at a time, and nothing starts one on a schedule. The admin's pages start, follow and stop a run
([LouisAgent.Web.Evals](LouisAgent.Web.Evals.md)), and the routes stay open to `curl` with the admin key. The
project is a package ([ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md)).

A product takes it as `LouisAgent.Api.Evals` at 0.2.0, and names that version, since a 0.1.0 of the same name is the
older design. A product adds `.Api().Evals()` to its program. The routes it brings sit behind the admin group, so
they answer only to the admin key, and they find the eval files its identity embeds. It shows its internals to its own
unit tests alone. Its replay helper, `LouisAgent.Api.Evals.Testing`, is the pair it is released with: the two are
tagged together. A release whose batch or history holds the replay helper must carry both versions, or it stops before
anything is pushed. A later lone `LouisAgent.Api.Evals` tag passes that check, since the newest tag of each is still
found in the history, so only the feed check after the push proves the two together
([Publish the framework](../guides/publish-the-framework.md)).

## Related docs

[LouisAgent.Evals](LouisAgent.Evals.md) · [LouisAgent.Evals.Contracts](LouisAgent.Evals.Contracts.md) ·
[LouisAgent.Api](LouisAgent.Api.md) · [Run an eval](../guides/run-an-eval.md) ·
[ADR 0134](../adr/0134-an-eval-is-one-file-of-conversations.md) · [Test projects](tests.md)

---
[Projects](README.md) · Previous: [LouisAgent.Evals.Contracts](LouisAgent.Evals.Contracts.md) · Next: [LouisAgent.Api.Budgets](LouisAgent.Api.Budgets.md)
