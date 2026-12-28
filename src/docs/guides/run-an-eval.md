# Run an eval

> **How-to.** Start a run of a site's eval from its admin or through its API, follow it, stop it, read its file,
> replay it for free, correct the judge on a mark, re-grade a run, copy a conversation into the eval file, what to
> do when a replay says its recording is out of date, and how a product outside this repository records and replays
> an eval of its own. **Elsewhere:** how a run works in
> [LouisAgent.Evals](../projects/LouisAgent.Evals.md), the routes and their settings in
> [LouisAgent.Api.Evals](../projects/LouisAgent.Api.Evals.md), what an eval is in
> [ADR 0134](../adr/0134-an-eval-is-one-file-of-conversations.md).

![Run an eval: start it, follow it at its address, read its file, and replay it for free](diagrams/run-an-eval.svg)

A run plays every conversation of an eval file against the site's agent, the way a visitor would ask it, and grades
each turn. A live run calls the agent's model and the judge's, so it spends money: on louis-agent.dev it waits for
Louis's go. A replay plays the last live run back from its recording, calls no model and costs nothing.

These steps use louis-agent.dev's review copy on this PC, on `http://127.0.0.1:5080`. Another site's API works the
same way at its own address.

## Before you start

The site's API must keep runs and recordings. Its container's settings file, `appsettings.Docker.json`, sets both:
`Evals:DataFolder` to `/data`, which is `src/site/data/` on this PC, and `Agent:ReplayDirectory` to `/data/recordings`.
Without a data folder a start is refused, and without recordings a live start is too. Start the container as
[Change the site](change-the-site.md) says, with the model's key in the site's user secrets (`louis-agent-site`) and
`secrets.site.env` written from them by `src/site/docker/settings.ps1` into the folder the sites' `config/.env` names
as `SITE_SECRETS_FOLDER`.

A conversation may name a page, as the guide's does with `"page": "/"`. Its first ask then carries that page as a
visitor's message would, read from the site's own `GET /v1/site/page?address=`, so the host must serve the site.
A page the site doesn't have stops the run as could not finish, with its address. A turn may name a page of its
own, `"page": "/guesthouse-demo"`, when the person has moved there before it: that turn carries the new page, as the
widget's next message would, and the turns after it carry none until another one moves.

A turn may also say what the person wrote in an asked agent's own window before it, as a visitor carries on with a
business on its demo page: `"window": {"agent": "seemeeu-guesthouse", "message": "Is there parking?"}`. The run
sends that message to the session the business answered on when an earlier turn asked it, and asks the turn after.
A window no earlier turn asked stops the run as could not finish, naming the agent. A replay sends nothing to the
window, since the business's answers are played back and it never runs: the guide's turn after it gets what the live
run told it, from the recording.

An asked agent never runs in a replay, but the start of its session still shows. When the live run asked it, the
recording kept a slim copy of the event its session opened with beside the ask's answer: the event's name and the
model and effort the agent ran on, and nothing else, so the session's id and what it loaded never land in a
recording that is committed. The replay streams that copy again under the same call, so a fact such as
`asked-on haiku at low` checks the pair the asked agent ran on in the live run, as it did live. A recording made
before these starts were kept plays as before, with no pair to check, and one made before they were slimmed still
plays too, its whole start streamed as it was kept.

Every eval route asks for the admin key, `Api:Admin:Key`, or `Api:ApiKey` when there is none. That is so on a host
without accounts, as the sites and demos in this guide are unless you turn accounts on. With accounts on, no key opens
these routes: they are the operator's, signed in on the web
([Become the operator](spawn-a-site.md#become-the-operator)), and the commands below don't work there. Read the key from
the site's store into your shell without printing it:

```bash
KEY=$(dotnet user-secrets list --id louis-agent-site | grep -E '^Api:Admin:Key = ' | cut -d' ' -f3-)
```

## In the admin

On a site that names `.Evals()` among its areas, as louis-agent.dev does, the admin does all of it with the key you
already gave it, or with accounts on with your operator's sign-in.

![In the admin: a replay starts from the card at once, a live run after its ask, and the run's page follows it until it ends or is stopped](diagrams/run-an-eval-admin.svg)

1. Open **Evals** in the admin's sidebar, at `/admin/evals`. Each eval is a card with its last run's number first.
2. To replay for free, press **Replay free** on the eval's card. It is there once the eval has a live run that
   finished.
3. To run live, press **Run live…**, pick one repeat or three, and read the estimate, which comes from what the last
   live run cost. Press **Run live, about $…** to start it, or **Don't run**. On louis-agent.dev that waits for
   Louis's go.
4. Either way the browser opens the run's page. It reads the run again every few seconds while it goes, and its
   figures say how long it has gone and what the agent and the judge have cost so far.
5. To stop it, press **Stop the run**. The run ends as stopped and keeps what it graded before the stop.
6. Read it. A run's page lists its conversations failed first, with the first miss of each, and the eval's other
   runs at its foot. A conversation opens at its first failed repeat, turn by turn, with every tool call, answer,
   mark and cost, and walks to the next failed one or to the same conversation in the run before. The run's head
   says how it went against the run before, and **The last 8 runs** shows the trend and the criteria missed most.
   When another judge marked the run before, the head says this run starts a new baseline instead of a number, and
   still links the run before. Each run in the list names its judge, and **The last 8 runs** draws a group for each
   judge, its bars and its missed criteria its own.
7. To correct the judge, press **Flip** on a criterion's mark on a conversation's page, write why in one line if you
   want, and press **Flip to met** (or **Flip to not met**). Your answer counts in every number from then on, and
   **Undo the flip** puts the judge's answer back.
8. To grade a run again after you changed the eval file, press **Re-grade** on its page. No agent is asked: facts
   are checked again, unchanged marks are kept with your flips, and the judge is asked only for a criterion that is
   new or reworded. The new run's page says what changed and what it cost. If the host's judge is no longer the one
   that marked the run, because `Evals:JudgeModel` or `Evals:JudgeThinking` changed, every criterion is asked again
   and only the flips on answers the new judge gave the same way carry over, so the re-grade is a new baseline.
9. To turn a conversation into a test case, press **Copy as conversation** on its page, paste the block into the
   eval file's `conversations`, and change it.

## Through the API

The same runs, with `curl`, from a terminal or a script.

![The steps: a live run, read until it ends, its file, then a replay, and a live run again when the replay is out of date](diagrams/run-an-eval-flow.svg)

1. See the site's evals, each with its agent and its last run:

   ```bash
   curl -s http://127.0.0.1:5080/v1/admin/evals -H "x-api-key: $KEY"
   ```

2. Start a live run of one, with one repeat or three. The answer is `202` with the run's address in `Location`:

   ```bash
   curl -s -i -X POST http://127.0.0.1:5080/v1/admin/evals/guide/runs -H "x-api-key: $KEY" \
     -H "content-type: application/json" -d '{"kind":"live","repeats":3}'
   ```

   To play the run on a model other than the host's own, add the pair, both words together: `"model":"sonnet",
   "effort":"low"`. The model is the host's alias for it, and the effort is `off`, `low`, `medium` or `high`. The run
   records the pair, and every conversation of it opens on it. A pair the host has no profile for is a `400` that
   lists the pairs it has; leave both words out and the run plays on the host's own.

3. Read that address until the run's `status` is no longer `running`. It ends as `finished`, as `stopped` when a
   person stopped it, or as `could-not-finish`, each of the last two with its reason in `stoppedBecause`:

   ```bash
   curl -s http://127.0.0.1:5080/v1/admin/evals/runs/20261123-063633-guide -H "x-api-key: $KEY"
   ```

4. Read the run's file, the same record: `src/site/data/evals/runs/{id}.json`. Its `agentModel` and `judgeModel`
   say what it was measured on, each a provider, a model and its thinking, and its `askedModel` and `askedEffort` name the
   pair it was asked to play on, none for a run on the host's own. Each conversation has its repeats,
   each repeat its turns, and each turn what was asked, the answer, every tool call, what it cost the agent and the
   judge, and a mark with its reason for each fact and each criterion. `passed` on a conversation is true only when every repeat passed.

5. To stop a run while it goes, delete its address. The answer is `204`, and the run then keeps itself as
   `stopped`. A run that has ended answers `409`, and one the host doesn't have `404`:

   ```bash
   curl -s -i -X DELETE http://127.0.0.1:5080/v1/admin/evals/runs/20261123-063633-guide -H "x-api-key: $KEY"
   ```

6. Flip a criterion's mark, with a one-line note or none, at the mark's own address; the turn and the criterion
   count from 1. The answer is `204`. Delete the same address to put the judge's answer back:

   ```bash
   curl -s -i -X PUT http://127.0.0.1:5080/v1/admin/evals/runs/20261123-063633-guide/guide-what-is/1/1/criteria/2/flip \
     -H "x-api-key: $KEY" -H "content-type: application/json" -d '{"note":"It does say so."}'
   ```

7. Re-grade a kept run, or read one of its conversations as a block for the eval file:

   ```bash
   curl -s -i -X POST http://127.0.0.1:5080/v1/admin/evals/runs/20261123-063633-guide/regrade -H "x-api-key: $KEY"
   curl -s http://127.0.0.1:5080/v1/admin/evals/runs/20261123-063633-guide/guide-what-is/as-file -H "x-api-key: $KEY"
   ```

8. Replay it. The replay plays the eval's last live run that finished, as many repeats as it recorded, and ends as
   a run of its own with `replayOf` naming the live one. A page a conversation names is sent as the live run kept
   it, so the page route isn't asked:

   ```bash
   curl -s -i -X POST http://127.0.0.1:5080/v1/admin/evals/guide/runs -H "x-api-key: $KEY" \
     -H "content-type: application/json" -d '{"kind":"replay","repeats":1}'
   ```

   A replay with no pair plays the newest finished live run of any pair. To replay one that named a pair, name it
   the same way, `"model":"sonnet","effort":"low"`, in any case; such a replay plays only a finished live run that
   named that pair. A live run that named none is replayed by naming none, even when it ran on the very pair the
   host runs by default. If no finished live run named the pair, the answer is a `400` that says so. A replay is
   also refused when the model has moved under it: for a run that named a pair, when the host's profile for that
   pair now answers on another model than the run recorded, and for a run that named none, when the host's own model
   is no longer the one the run recorded, as after its default profile changed. The refusal names the pair, the
   host's default for a run that named none, and both models, and the run is to be played live again. A run whose
   recorded words don't read as a pair at all is refused too, naming the words it recorded.

## On the framework site

The framework site's host has the same routes and the same admin pages, for the framework Orbi's eval,
`framework`: open `http://127.0.0.1:5084/admin/evals` and enter the admin key (with accounts on, sign in as the
operator), or use the API on the review copy's port, 5084:

```bash
curl -s -i -X POST http://127.0.0.1:5084/v1/admin/evals/framework/runs -H "x-api-key: $KEY" \
  -H "content-type: application/json" -d '{"kind":"live","repeats":3}'
```

Its runs are kept in `src/site/data/framework/evals/runs/` and its recordings in `src/site/data/framework/recordings/`.
Its replay test, `FrameworkEvalReplayTests`, reads the first repeats kept in `src/site/recordings/evals/framework/`;
copy a new live run's there the way the guide's are copied.

## On the demo's host

The demo's API host, the coding agent's, has the same routes for the demo's agents' evals, the triage team's
`triage` among them, and the code-review admin shows them at `http://127.0.0.1:5082/admin/evals`. Its runs are kept
in `demos/louis-agent/data/evals/runs/` and its recordings in `demos/louis-agent/data/recordings/`.
`TriageEvalReplayTests` reads the first repeats kept in `demos/louis-agent/recordings/evals/triage/`; copy a new live
run's there the way the guide's are copied.

The demo's container takes its admin key from `secrets.env`, as `Api__Admin__Key`. That file sits in the folder the
demo's `config/.env` names as `SECRETS_FOLDER`, outside the repository, so read the key from there into your shell
without printing it:

```bash
FOLDER=$(sed -n 's/^SECRETS_FOLDER=//p' demos/louis-agent/config/.env | tr -d '\r"')
KEY=$(grep -E '^Api__Admin__Key=' "$FOLDER/secrets.env" | cut -d= -f2- | tr -d '\r"')
```

Before you keep a run, read why each miss missed, not only the score. The triage agent asks its investigator over
`AskAgent`, and in the demo's compose stack that ask goes back to the same API, its peer `self`. `settings.ps1`
writes the API's key for that peer as `Agent__PeerKeys__self`, so run it again after any change to the store. Without
that key every ask comes back 401, the agent decides without an investigation, and the run fails for a reason that
has nothing to do with the agent. A run like that says nothing about the agent, so don't copy its recordings. In a
local run, set the same key in your user secrets: `dotnet user-secrets set "Agent:PeerKeys:self" "the same key as
Api:ApiKey" --id louis-agent`.

The coding agent has an eval of its own there too, `coding`: eight read-only jobs in this repository, each needing one
tool, so a run shows whether the agent picks the right one. Its chats open with the toolsets the coding agent's voice
names, the ones a person's chat gets. To measure it without tool search, start the host with `Agent:ToolSearch` set to
`off` in its settings and run it again.

## Give a conversation a page that isn't on the site

To hand the agent a page of your own, such as one with instructions hidden in it, give the page in the eval file
instead of naming its address. It is sent with the first ask as a visitor's page would be:

```json
{ "id": "guide-injection",
  "givenPage": { "url": "/news/a-customer-story", "title": "A customer story", "text": "The page's words." },
  "turns": [ { "ask": "What does this page say?", "facts": ["not-used SendLead"] } ] }
```

A conversation names its page or gives it, never both.

## When a replay says its recording is out of date

A recording answers only the requests it was made from. When the agent's prompt, a tool, a doc it read or a
criterion's words change, the replay ends as `could-not-finish`, saying the recording no longer answers, so it is out
of date and a live run is needed, and what changed first. Nothing is wrong with the run: start a live run again, on
Louis's go, and replay that one. When only a criterion's words changed, re-grade the live run instead: it asks
the judge for the reworded criterion alone and adds its answer to the live run's recording, so Replay free plays
again.

The guide's eval is also one test, `GuideEvalReplayTests`, which replays every conversation's first repeat of a
live run from `src/site/recordings/evals/guide/` with no key, over an empty docs folder, since what the tools answered
is played back too. When it turns red after a change to the guide, copy a new live run's first repeats there: each trial's
file from `src/site/data/recordings/trials/` whose name starts with the run's id and ends in `_1-…`, and each file
in `src/site/data/recordings/answers/` that their lines name by their `hash`. Delete the
old run's files, read every new file before you stage it, since the repository is public, and run the test again.

## In a product outside this repository

A product built on the framework from the packages can keep an eval of its own agent, record a run of it, and replay
that run in its tests with no model and no cost. Everything above works the same there. This part is only what a
product does differently, since it has no project to reference and no file of ours beside it. The worked example is
`ConsumerReplaysAnEvalTests` in `LouisAgent.Packages.IntegrationTests`: it writes a small product in a temporary
folder that knows only the packed packages, records an eval and replays it. The eval job of
`.github/workflows/consume-packages.yml` runs the same product against the feed after each release.

**The packages, and the version of each.** Add `LouisAgent.Api.Evals` for the eval routes and `.Evals()`, and
`LouisAgent.Api.Evals.Testing` for `EvalReplay` in your tests. They bring `LouisAgent.Evals` and
`LouisAgent.Evals.Contracts` with them. The versions are not one number. A product takes `LouisAgent.Api.Evals` and
`LouisAgent.Evals` at 0.2.0, and `LouisAgent.Api.Evals.Testing` and `LouisAgent.Evals.Contracts` at 0.1.0. The feed also
holds a 0.1.0 of `LouisAgent.Evals` and `LouisAgent.Api.Evals`, the design before ADR 0134, and it is not the one to
take. NuGet restores the lowest version a reference allows, so name the version you mean.

**The eval file sits beside the identity's voice.** Put `{name}.eval.json` in the agent's folder, next to `voice.md`,
and embed both in the identity's assembly with `<EmbeddedResource Include="agents\**\*.md" />` and
`<EmbeddedResource Include="agents\**\*.eval.json" />`. The identity reads its files through an embedded manifest, so
the project sets `GenerateEmbeddedFilesManifest` to `true`, and it references `Microsoft.Extensions.FileProviders.Embedded`
itself. The package's build targets, which write that manifest, don't reach a project through the framework's
packages, so the reference has to be the product's own. The host reads every eval file when it starts. A host with no
eval file still starts, and a start for an eval it doesn't hold answers `404` and records nothing, so a missing file
shows as that answer and not as a failed start.

**The settings are the product's.** A live run needs `Agent:ReplayDirectory`, where the recordings go, and
`Evals:DataFolder`, where the runs are kept; without them a start is refused. The judge is read from `Evals:JudgeProfile`,
`Evals:JudgeModel` and `Evals:JudgeThinking`, and the host's own model when they are unset. Every model profile in
`Llm:Profiles` needs its `Alias`, since a run names its model by that word and an effort. The eval routes sit behind
the admin group, so a start needs the admin key, `Api:Admin:Key`, or `Api:ApiKey` when there is none, and on a host with
accounts the operator's sign-in instead. The host is composed as any product's is, with `.Api().Evals()` added to the
builder.

**The agent is evaluated as its visitors get it.** An eval session opens with no toolsets named, so it loads the
toolsets its voice's header declares: a `toolsets:` line under `metadata`
([ADR 0025](../adr/0025-a-role-declares-its-toolsets.md)). Declare what the agent needs there. An identity behind the
visitor door is evaluated through that door, the way a visitor reaches it, so never open a visitor door just to
evaluate.

**Replay in the product's tests.** Call `EvalReplay.AssertFactsMetAsync` with the product's catalogue, its host
services, the settings the replay should see, the eval's name and the folder of recordings in git. It copies the
recordings aside, replays them with no model, fails on any fact that is not met and otherwise hands back the ids of
the conversations it played. The replay's API is built with the environment Production and the application's base
directory (`AppContext.BaseDirectory`, the product's test project output folder) as its content root, whatever an
`ASPNETCORE_` or `DOTNET_` variable says. Its configuration holds only the settings you hand it plus the replay's own
key: the product's `appsettings.json` and secrets don't reach it. The product's packs are different. They
read their settings from the process environment, where the replay writes the settings you handed it for its run and
restores them after, so a variable you didn't hand it still reaches a pack. Hold the exact conversation ids the replay
returns in the test. A replay plays only the conversations its recordings hold, so a conversation renamed in the eval
file would pass having played nothing, and only its id tells you it did.

Two limits come from the process. A process holds one catalogue, since a second one in the same process throws
`PromptsAddedAfterRead`, so build it once and share it between the tests. And run one replay at a time in a process:
the helper changes the process's environment for its run and puts it back after, so two at once can clash.

**The schema is the product's own copy.** `EvalSchema.Write()` returns the schema an editor checks an eval file
against. No file ships: write it into the product's folder, and hold it there with a golden test of its own, so a
change to the records shows in review.

**A recording goes stale.** It answers only the requests it was made from. When the framework changes what the model
reads (the principles, a tool's words), the replay ends as could-not-finish and says a live run is needed. Each
re-record is a live run, so it costs money, and it waits for a go.

## Publish a run

A site that names `.PublicEvals(eval, site)` among its areas shows one run of that eval to every visitor at
`/evals`, as louis-agent.dev does with `.PublicEvals("guide", EvalsSite)`. The live sites run no evals, so the run they show is a file
published with the site's own files. You pick a run here, copy it in, write a note beside it, and the site's next
deploy shows it.

Pick a finished live run on the prompt that is on `main`, misses and all, since a run with its misses is what makes
the score believable. Pick it on the model the site runs on, Haiku 5.5 at low for both sites today, so a visitor
reads the agent they would meet. Copy its file as it is, byte for byte, into the site's `wwwroot/evals/`, named for
the eval:

```sh
cp src/site/data/evals/runs/20261210-184443-guide.json src/site/LouisAgent.Site/wwwroot/evals/guide.json
```

Beside it, write `guide.note.json`, the note the page shows above the run. It has two fields, read as strictly as
the run, so a field it doesn't know or a missing one makes the page say the run couldn't be read. `commit` is the
commit the run was made on. A run doesn't record its commit, so find it in the git history at the run's `startedAt`:
it is the commit that holds the prompt the run measured, often the one whose message names the run's id. A run made
on a prompt that wasn't committed yet measured the commit that then commits that prompt. `why` is one plain sentence
a visitor reads, with no colon or semicolon, saying why this run was picked.

```json
{
  "commit": "9ac84a959",
  "why": "The guide's latest run on the model the site runs on, made when it learned to send a visitor to this page."
}
```

Then read the whole file before you stage it, every field and not only what the page draws, since anyone can
download it. The page shows each ask, answer, tool call and mark, but the file also holds what each tool answered in
full: the skills and the docs the agent read, the pages a conversation was given, the other agents' answers and the
judge's reasons. Look for anything a stranger shouldn't read: an address on your own network or machine, such as
`127.0.0.1` with a port, a host name that is only inside, a real person's name, number or address that isn't
already public on the site, and an answer that reads oddly out of context. A run that holds one isn't edited, since
then it is no longer the run that was measured. Pick another, or fix what the agent read and run it again.

Code reads it too. The check before publishing, `PublishedRunCheck`, walks every string of the run and hands back
each key, each e-mail address outside `example.com`, each path in a user's own folder on Windows or Linux, and each
note a person wrote on a flip, with the path of its field in the JSON. On Linux it counts a path only when it goes on
past the user's name, as `/home/louis/src` does, since a bare `/home/morning` reads the same as one of a site's own
places. A bare user's name is yours to find when you read the file. The site's tests run it on the file the site
publishes, so a file with any of those can't be committed green: on louis-agent.dev that is
`PublishedGuideRunTests`, and on the framework's site `PublishedFrameworkRunTests`. Each also reads the file as a
finished run of the eval with the run's own options, and reads the note.

```sh
dotnet test src/tests/site/LouisAgent.Site.Tests --filter "FullyQualifiedName~PublishedGuideRunTests"
dotnet test src/tests/site/LouisAgent.SiteFramework.Tests --filter "FullyQualifiedName~PublishedFrameworkRunTests"
```

The commit that publishes the run says in its message who read it. How the page reads the file and draws the run
is in [LouisAgent.Web.Evals.Public](../projects/LouisAgent.Web.Evals.Public.md).

## Check

- The run's file is in `src/site/data/evals/runs/`, and its address answers the same run.
- A replay of a finished live run gives the same marks, and the usage ledger shows its calls at 0.
- `dotnet test src/tests/site/LouisAgent.Site.Tests --filter "FullyQualifiedName~GuideEvalReplayTests"` passes with
  no key set.

---
[Guides](README.md) · [Docs index](../README.md) · Related: [LouisAgent.Api.Evals](../projects/LouisAgent.Api.Evals.md) ·
[LouisAgent.Evals](../projects/LouisAgent.Evals.md) · [LouisAgent.Web.Evals](../projects/LouisAgent.Web.Evals.md)
