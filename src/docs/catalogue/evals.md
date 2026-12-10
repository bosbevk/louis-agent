# Evals

> **Reference.** How the framework proves an agent does what it should: eval files, the facts checked in code, the
> judge, runs, replay and the pages an admin reads them on. Each feature, how far it is built, and where it lives.
> **Elsewhere:** how evals work inside in [LouisAgent.Evals](../projects/LouisAgent.Evals.md); the rule in
> [ADR 0134](../adr/0134-an-eval-is-one-file-of-conversations.md); the routes in
> [Hosts and the API](hosts-and-api.md).

![Evals: an eval file of conversations is played over the sessions API, each turn checked by facts in code and criteria a judge marks, and the run kept as one file a person reads and flips](diagrams/evals.svg)

An eval is how you know a change to a prompt, a tool or a model made the agent better and not worse. You write the
conversations a real visitor would have, and for each turn you say what must be true. A run plays those
conversations against the real agent, through the same sessions API a website uses, and marks every turn. Facts are
checked in code, so they cost nothing and never disagree with themselves. Criteria are things only a reader can
judge, so a second model marks them, and a person can flip a mark they disagree with.

The tables follow a run: the file you write, how a turn is checked, how a run goes and is kept, and the pages you
read it on. A path is under `src/evals/LouisAgent.Evals/` unless it names another project.

## The eval file

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| One file of conversations | `{name}.eval.json` beside the identity it proves: the agent it asks, its conversations, each conversation's turns, and each turn's facts and criteria | Built | `Files/EvalFile.cs`, `Conversation.cs`, `Turn.cs` |
| A page to read | A turn can carry the page the visitor reads, fetched from the site's `/v1/site/page` or given in the file, so the agent gets what production's agent gets | Built | `Files/Pages/GivenPage.cs`, `Sessions/PageClient.cs` |
| Read strictly | An unknown field or a wrong kind stops the read and names where | Built | `Files/Json/` |
| A schema for the editor | `eval.schema.json` gives an editor completion and checks while you type | Built | `eval.schema.json` |
| The host's evals | A host names its eval files; a wrong one stops it as it starts | Built | `Files/EvalCatalog.cs`, `src/hosts/LouisAgent.Api.Evals/EvalsStartup.cs` |
| Kept beside the agent | The guide, the framework Orbi, the coding agent (two files) and the triage team each have theirs | Built | `src/site/LouisAgent.Identities.*/agents/`, `demos/louis-agent/identity/` |

## How a turn is checked

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Facts in code | Eight kinds: `no-error` (the turn didn't fail), `has-words` (it answered in words), `used` and `not-used` (a tool was or wasn't called), `under` (it finished within a time), `never-says` (a phrase never appears), `routed-to` (it asked a named agent) and `continued` (it went back to an agent it asked before) | Built | `Files/FactKind.cs`, `Grading/Facts.cs` |
| Criteria a judge marks | A criterion in plain words is put to a judge model, which answers pass or fail with its reason, in a typed answer | Built | `Grading/Judge.cs`, `JudgeAnswer.cs` |
| The judge's cost | The judge's requests are tagged `grading` and counted in the run, never in a turn | Built | `Grading/`, the engine's `Usage/Records/UsagePurpose.cs` |
| A judge that can't judge | A judge that gives no answer, a wrong one, or fails is reported as the judge's trouble, never turned into "not met" | Built | `Grading/JudgeFailedException.cs` |
| A person's flip | A person flips a judge's mark at the mark's own address, and can take the flip back; the run keeps both the judge's mark and the flip | Built | `src/hosts/LouisAgent.Api.Evals/Conversations/` |
| The judge sees pages | The judge reads the page the agent read | Planned (F64) | |

## Runs

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Played over the sessions API | A run opens real chats on a host and sends each turn, as a website would | Built | `Sessions/SessionClient.cs`, `Runs/ConversationPlayer.cs` |
| Live or replayed | A live run asks the real model; a replay plays back a recorded run's model and web, so it costs nothing | Built | `Runs/EvalRunner.cs`, `Runs/JudgeReplay.cs` |
| One repeat or three | Each conversation is played once, or three times to see how steady the agent is | Built | `src/evals/LouisAgent.Evals.Contracts/Api/StartRunRequest.cs` |
| Everything kept | Each turn's answer, tool calls and results, time, errors, usage and cost, every mark, and the run's totals | Built | `src/evals/LouisAgent.Evals.Contracts/Runs/` |
| One file a run | A run is one JSON file named by its start time and eval (`20261123-043012-guide`), written whole so a reader never sees half of one | Built | `Runs/Store/RunStore.cs`, `RunId.cs` |
| One run at a time | The host runs one eval in the background after the request that started it is answered; a second start is refused, and the host waits for the run when it stops | Built | `src/hosts/LouisAgent.Api.Evals/RunDesk.cs` |
| Stopped | A run can be stopped, and keeps itself as stopped | Built | `src/hosts/LouisAgent.Api.Evals/EvalHandlers.cs` |
| Graded again | A finished run's answers graded again against the eval file as it is now, as a new run | Built | `Runs/Regrader.cs` |
| Back to a file | A conversation of a run written back as an eval file, to start a new eval from a real talk | Built | the `as-file` route |
| Likely cost | The evals list shows what a live run is likely to cost, from the last live run | Built | `src/evals/LouisAgent.Evals.Contracts/Api/EvalRow.cs` |
| Replayed in the tests | A site's tests play its eval back from recordings kept in git, on its own API in memory, and hold every fact; a change the recording doesn't hold fails, saying a live run is needed | Built | `src/tests/hosts/LouisAgent.Api.Evals.Testing/EvalReplay.cs` |
| The contracts apart | A run's records sit in `LouisAgent.Evals.Contracts`, on nothing of ours, so a browser page reads them | Built | `src/evals/LouisAgent.Evals.Contracts` |
| The evals, improved | What a comparison with the old evals found missing, in one feature | Planned (F182) | |
| An Inspect AI export | A run written as an Inspect AI log | Planned (F102) | |

## The pages

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| The evals | Every eval of the host, its last run and its likely cost, and a start button | Built | `src/web/LouisAgent.Web.Evals/Pages/EvalsPage.razor` |
| A run | Its progress while it goes, its marks, its cost, the last eight runs as bars and the criteria missed most, with how often each was flipped | Built | `src/web/LouisAgent.Web.Evals/Pages/RunPage.razor`, `Components/Changes/` |
| A conversation | Each turn's answer, tool calls, facts and criteria, with the flip on each mark | Built | `src/web/LouisAgent.Web.Evals/Pages/ConversationPage.razor` |
| An area a site names | A site adds the pages with `.Evals()` among its areas, behind the admin | Built | `src/web/LouisAgent.Web.Evals/EvalsArea.cs` |
| A published run | A run a site publishes with its own files, `evals/{eval}.json`, and its note of the commit and why it was picked, read from the web root when the host draws the page and from the site's own address in the browser, as strictly as every reader of a run | Built | `src/web/LouisAgent.Web.Evals.Public/Runs/PublishedRun.cs` |
| The check before publishing | Every field of a run read, and every key, e-mail address outside example.com, path on someone's machine and flip note handed back with where it is | Built | `src/web/LouisAgent.Web.Evals.Public/Checks/PublishedRunCheck.cs` |
| The public area | A site adds the public evals with `.PublicEvals(eval, site)` among its areas, handing in its name and what it calls the page for the titles, with no admin and none of the admin's pages | Built | `src/web/LouisAgent.Web.Evals.Public/PublicEvalsArea.cs` |
| The public Evals section | How an agent is tested, and one published run read-only, on both sites | Built: louis-agent.dev shows the guide's run at `/evals` and the framework's site the framework Orbi's, each linked in its menu | `src/site/LouisAgent.Site/LouisAgentDevAreas.cs`, `src/site/LouisAgent.Site/wwwroot/evals/`, `src/site/LouisAgent.SiteFramework/FrameworkAreas.cs`, `src/site/LouisAgent.SiteFramework/wwwroot/evals/` |

---
[Docs index](../README.md) · Related: [the catalogue](README.md), [LouisAgent.Evals](../projects/LouisAgent.Evals.md),
[LouisAgent.Web.Evals](../projects/LouisAgent.Web.Evals.md),
[LouisAgent.Web.Evals.Public](../projects/LouisAgent.Web.Evals.Public.md), [Hosts and the API](hosts-and-api.md)
