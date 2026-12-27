# Test projects — design

> **Kind:** test projects (NUnit, with bUnit for components) · **Paths:** the framework's in `src/tests/`, grouped
> like `src/` (`engine/`, `hosts/`, `evals/`, `web/`, `site/`, `tools/`); each demo's in its own `tests/`
> (`demos/louis-agent/tests/`, `demos/starter/tests/`); each pack's in `packs/tests/`; the
> shared fakes in `src/tests/shared/LouisAgent.Testing/`, the message checks in
> `src/tests/shared/LouisAgent.Abstractions.Testing/` and, for the web apps, `src/tests/web/LouisAgent.Web.Testing/`
> (class libraries) · **Run:** `dotnet test louis-agent-solution.sln` (or each project)
> **Also shows:** `package`, `sequence`

![The framework's tests: a fake model, golden files, and the integration tests apart](diagrams/tests.svg)

## Purpose

The tests are fast, offline checks of the behaviour that matters: the tools, the skills, the engine's loop and its
guards, the configuration, the sites, and the orchestrator's parsing and checking. A unit test needs no network, no
model and no Docker. Where a test needs a model, a fake chat client plays it.

This doc first says how the tests are organised: unit and integration tests apart, golden files, what they share, and
why they run on Linux. Then it goes through the test projects, one group at a time. It ends with the folders of core's
tests, to look things up, and what isn't covered yet.

## How it works

### 1. Unit and integration tests, kept apart

A test that starts a real process, opens Mongo or SQL Server, or needs a running stack is an integration test. Its class
is marked `[Category("Integration")]`, and it lives in a project named `{name}.integration-tests`. That way a unit
project never starts a process. Today those are core's, the MongoDB audit store's, the API's, the accounts', the
orchestrator's, the starter's, the packages', and the dotnet, git and shell packs'.

CI (`.github/workflows/ci.yml`) runs on Ubuntu, on each push to a pull request. It runs the whole solution with
`--filter "Category!=Integration"`, and then with `--filter "Category=Integration"` and
`INTEGRATION_REQUIRED=1`. For those it starts two database engines beside the job: MongoDB 7.0, and DocumentDB
Local, the open-source engine behind Azure DocumentDB, at a pinned tag, waiting until its log says it is ready. The
MongoDB audit store's tests run on each, one where `AUDIT_MONGO_TEST__URL` names a server and one where
`AUDIT_DOCUMENTDB_TEST__URL` does, so a store that works on one engine and not the other fails the job.
Last it asks that each item the pull request's commits or title name has its row in the `/now` page's feed, also when a
test failed.

Two ratchets in `LouisAgent.Core.Tests/Categories/` keep this honest. `IntegrationTestsAreMarkedTests` checks that a test that
asks for the outside, or uses a process, Mongo or the runner, is marked, with no raw skip. `IntegrationPlacementTests`
checks that the mark and the project agree.

*Decided in:* F18.

![The tests: what CI runs, and the three testing libraries they share](diagrams/tests-diagrams.svg)

### 2. Golden files

Some tests compare what the code produces with a file saved beside the test, called a golden file. The test passes
when they match, and fails when they differ. When a change is meant, you write the golden again with
`LOUIS_UPDATE_GOLDEN=1`, read the diff, and commit it.

![A golden file: the snapshot is written when you ask, and otherwise the test passes when it's the same and fails when it differs](diagrams/tests-diagrams-2.svg)

### 3. What the test projects share

`src/tests/shared/LouisAgent.Testing` is a class library, not a test project. It holds the fakes and paths every test
project shares: `FakeChatClient`, `FailingStreamClient`, `StubHandler`, `ListUsageSink`, `FakePrompts`,
`FakeIdentity`, `FakePack`, `TestPaths` and more, and under `Replay/` the web's fakes, `FakeBrowser` and
`CountingSearch`. Each test project that uses them has a global using for it.

Under `Audit/` is `InMemoryAuditSink`, an audit sink that keeps its records in memory, since an engine with no sink
runs no tool. Its one shared instance, `InMemoryAuditSink.Shared`, is what a test's engine gets: `.WithAudit(…)` on a
builder, `.Audit(…)` on `AddLouisAgent`, `InMemoryAuditSink.Services` for a host built from `HostServices`, and
`ApiTestHost` by default. A test that reads the records it wrote makes its own, `new InMemoryAuditSink()`, and reads
its `Records`. The test projects that build an engine take it through a global using of `LouisAgent.Testing.Audit`.

The same folder holds the one promise every host proves about the audit record. `HostAuditContract` is a public
abstract fixture, in NUnit's abstract fixture pattern, that a host's test project derives once per route and caller:
the derived fixture supplies how to call a read and a quiet effect through that host's own front door, where its lines
land, and which principal and authority they should carry, and the contract's tests prove a read leaves one line, an
effect its start and its end, and every line the principal that caller gets. `AskingHostAuditContract` derives it for
a route whose caller can answer an approval, adding an ask's `asked` line, the answer's line naming whoever answered,
and the approved call naming its request. `HostAuditTools` is the desk they call, a pack of a read, a quiet effect and
a destructive one. Both contracts carry the category `AuditCoverage`, which their fixtures inherit, so
`dotnet test louis-agent-solution.sln --filter "Category=AuditCoverage"` runs every host's coverage, and the package
release runs exactly that before its first pack. In core's tests, `EveryHostIsCoveredTests` holds the gate: two named
lists, the hosts that run tools and those that don't with each one's reason, must equal the folders under
`src/hosts`; each host on the first list has a fixture deriving the contract, and the CLI, the ACP server and the API
each one that asks.

No test project references another test project. `ProjectReferenceTests` holds that (`NoTestProject_LeansOnCoresTests`).
`InternalsVisibleTo` gives the test projects access to the `internal` types in core and the orchestrator.

`LouisAgent.Testing` also has neutral sample names (`SampleToolset`, `SampleMode`, `SampleEval`, `SampleRole`,
`SampleIdentity`, `SampleScenario`, with `Fill` for a test's JSON), for a test that only stores, shows or parses a
name. A test that needs the real name uses its owner's enum member.

And it has `Outside`, which is how an integration test asks for the outside world. `Tool` skips a missing tool on
your own machine, but fails it where `INTEGRATION_REQUIRED` is set, which is CI. `Stack` always skips a missing
stack's address.

A folder that every host of one run shares, such as the sign-in keys', comes from `RunFolder`, under `Folders/`. No
single fixture is the last to use it, so it is deleted as the run's process ends.

Some tests read the repository itself, such as the size rule for every `CLAUDE.md` or the check that each image has
no ignore file of its own. They walk it with `RepositoryWalk`, under `Repository/`. A plain walk from the root would
also read every worktree Claude Code makes under `.claude/worktrees/`, each a whole second copy of the repository with
a `.git` file at its top, and so pass or fail for files that aren't the repository's own. So the walk leaves out
`bin`, `obj`, `node_modules` and `.git`, any folder that holds `.git` as a file or a folder (another checkout), and
every link, which it never goes through. It always reads the folder it starts from, so the tests read the same files
when they run inside a worktree as when they run in the main checkout.

The checks on message enums live in a library of their own, `src/tests/shared/LouisAgent.Abstractions.Testing`, which
references only `LouisAgent.Abstractions` and no test framework, so a product outside this repository can run them on
its own enums without taking the engine. `LouisAgent.Testing` references it, so every test project here has it too.
`MessageHoles.FindProblems` names a member whose `[Holes]` record doesn't match its template, and `FindMissing` one
whose template has holes and that names no record. `MessageTemplates.FindAbsent` names a member with no template, and
`FindMalformed` one whose template has a brace that belongs to no named hole, such as `{0}`. Each returns its problem
lines rather than asserting, and the test that calls it asserts the list is empty. Only `FindAbsent` names a member
with no template; the other three skip it, so a missing template is said once.

All four read each member from the field its enum declares for it, so every name is read, and a member's text is the
one written on it. That matters for a member that shares another's value, such as `Missing = First`: a message is
found by its value, so `Missing` would quietly say `First`'s text. `FindAbsent` names each such group in one line,
which keeps every message enum to one value a member.

`src/tests/hosts/LouisAgent.Api.Testing` is a library too. It holds the in-memory API host, `ApiTestHost`, and the
test agent every API test opens its sessions on, `TestAgent`. Both are written once, for the unit and the
integration tests alike.

*Decided in:* F18.

![The types: three shared libraries every test project uses, fakes for the model, HTTP, the shared contracts and the web, and fixtures for the web's snapshots](diagrams/tests-interface.svg)

### 4. Linux, always

The agent runs these tests on Linux, in its containers, and so does CI. So keep them platform-neutral: forward
slashes, and no paths that only work on Windows. HTTP is stubbed with handlers, so the web tests never call out. A
few tests skip themselves when an outside tool, such as git or a live network, isn't there.

### 5. Core's own tests

Core's tests mirror `LouisAgent.Core`'s folders, and each test's namespace is its folder, such as
`LouisAgent.Core.Tests.Agent.Turns`. The tools' tests aren't here: each pack has its own, in `packs/tests/`. And each
model provider has its own project, such as `LouisAgent.Core.Anthropic.Tests`. *Structure* lists the folders.

Core's tests also hold the ratchets that keep the whole repo in shape. A ratchet is a test with a list of today's
exceptions that may only shrink: a new offender fails it, and so does a listed one that's fixed and not taken off.
`FileSizeTests` holds a file to 200 lines of code, a test file to 400, and `CodeLineCountTests` pins what counts:
code only, never a summary or a blank line. `FolderSizeTests` holds a folder to six source files, a component's
markup and code-behind counting as one. `ArchitectureTests` holds core's layout: namespace = folder, dependencies one
way, and core naming no product, pack or identity. It first finds which engine project a namespace belongs to, by
the longest `RootNamespace` of `src/engine/` that starts it, so `LouisAgent.Core.Web.Abstractions` is read as a
project of its own and never as core's `Web/` folder. `ProjectReferenceTests` holds the references between
projects: a pack referencing only `LouisAgent.Abstractions`, and `LouisAgent.Core.Web.Abstractions` too when its
`WebPacks` names it; no pack referencing another pack or an identity, no framework project referencing a demo, and
no test project leaning on core's tests.

Those rules read the code the way the compiler does, not as text. Two readers in `Layout/Reading/` turn a file into a
list of what it depends on, and the rules only ask that list. `CodeFile` parses a C# file with Roslyn's syntax tree.
It finds every using, whether plain, global, an alias or static, plus the namespace, the top-level types, and every
`LouisAgent…` name written out in code with no using. A string or a comment isn't part of the tree, so a name one
only mentions never counts. A branch under `#if` is read in every build that could compile it: `CompiledBranches`
parses the file once for each combination of the symbols its `#if` and `#elif` lines name, and a file naming more
than six fails and says so. A file keeps every namespace a build could give it, a sibling block's as much as the first's, and the layout rule
checks each. A nested block namespace is read in full, as the compiler names it. `ProjectFile` reads a project file as XML: each project and
package reference and each `Using` item, whatever its quotes or the order of its attributes. It adds what the nearest
`Directory.Build.props` and `Directory.Build.targets` above the project bring in. Both hand back `Dependency`
records, which answer the rules' questions: whether a dependency `Reaches` a namespace, which core folder it is
`FolderUnder`, and, for a reference read from disk, the `File` it points at. A rule's logic takes those records, not
the disk, so a test can plant a bypass, such as a `global using` of a higher layer, and run it through the rule
itself. One limit is accepted: a type reached only through `var` has no name in the file. The project reference that
let it in is still held by the reference rules.

A handful more each guard one boundary. `SolutionLayoutTests` holds the folders on disk to what ships: `src/` holds
only the framework, and anything that names a product is under `demos/`. `SiteBoundaryTests` holds that nothing else
in `src/` references the site. `PackWebBoundaryTests` keeps a pack and its web views apart. `ChoicesProjectTests` and
`DiagramsProjectTests` keep those two projects leaves. `EngineAsksItsTypesTests`
holds the diagram engine to asking its types. `PromptFolderTests` holds that the prompts' folder is named in one place,
and `SkillsLayoutTests` that skill files follow the levels.

The docs have their ratchets in `Docs/`: the feature catalogue, the size of what Claude loads, the skill files, the
programs the guides hold, and one seam for a pack's screens. `OldWordsTests` sits there too: no file outside a few
kept places says "specialist" or "minion", and no text a model or a person reads ever does, since the levels below
a voice are a subagent and a lookup agent. It holds every file.

### 6. The API's tests

The API's tests prove the framework's API, so they run on the framework alone. No product's identity, pack or file is
in them. They sit in `src/tests/hosts/` beside the other hosts' tests, and a rule test, `TestsNameNoProductTests`,
reads each of their project files and fails on a reference to a demo or to a pack that belongs to one.

The agent they talk to is made up. `TestAgent`, in `LouisAgent.Api.Testing`, is an identity called `testagent`
with the shape a real one has: two language voices that share a routing voice, a subagent whose role adds the web
and the calculator, a reader that adds nothing of its own, and two lookup agents on a shared base. Its prompts are held in
memory, each with the header the engine reads from a real file. Its packs are fakes under the real packs' names,
`TestTools.WebPack` and `TestTools.CalculatorPack`, because nothing under `src/` may reference a real pack. The
in-memory host, `ApiTestHost`, builds the API on this agent and the tests' own fake tools.

`AgentSessionsTests` covers how a session gets its toolsets and tools: the `skills` default, an empty list, unknown
names, the depth and the lookup agent's toolsets, and sessions that share an engine but not a history. It needs no web
host, no network and no model. The sessions are built on an `AgentEngineFactory` with a chat client that throws if
it's ever called. `AskDepthTests` uses the same agent for who may ask whom: a subagent under itself, or the agent
under the subagent it asked, is refused.

*Decided in:* F5, F18, F166.1, [ADR 0076](../adr/0076-core-ships-no-agent.md).

### 7. The orchestrator's tests

`LouisAgentClientTests` parses the SSE stream: text, tool calls with their inputs and results, the stop reason,
errors, separate text blocks, and `FIX-RESULT` lines. `LouisAgentClientBodiesTests` holds what a fix session is sent
to the session wire's shared records, and `SessionTagsTests` holds the tags each fix session carries into the usage
records. `OrchestratorTests` covers the built-in workflow and the runbooks on disk, the fix prompt, replays refused
for a method with no runbook, the tools' logs on stderr, and a run that only the user's stop ends. `Comms/`, `Tools/`
and `Triage/` hold the comms log and its usage line, the service repository and state files, and the decisions.

The checks against a real git repository are in `LouisAgent.Orchestrator.IntegrationTests`: a fix's commit
verified on its branch, and a run that returns to main whatever a fix left behind. They need git, and skip without
it.

### 8. The MCP server's tests

These run the MCP SDK's real server and client, joined by two in-memory pipes, so there's no port and no process.
`InMemoryMcp.cs` sets that up; it isn't a test itself.

`Resources/FeedResourcesTests.cs` checks that each feed is listed as `feeds://{name}` with its description and
`application/json`, that it reads back as its JSON, and that an unknown URI gets the protocol's error.
`McpPrimitivesTests.cs` checks the one setup both transports use: the catalogue's feeds as resources, beside the
engine's tools.

*Decided in:* F56.

### 9. The identities', the packs' and the catalogue's tests

Each identity and each pack has its tests beside it. The coding agent's catalogue has
`LouisAgent.Coding.Catalog.Tests`, which holds the golden of every text its tools return to the model
(`ToolMessageSnapshotTests`) and runs the shared MCP check on the packs it loads, and the triage team has
`LouisAgent.Identities.Triage.Tests`.

The rules every pack keeps are held over all of them at once, in `LouisAgent.Packs.Rules.Tests`, the one test project
that references every pack in `packs/tools`. Its `EveryPack` lists one of each, and a test holds that list to the
projects in the folder, so a new pack is held as soon as it exists. Every pack stays convertible to an MCP server
(`PackConvertibilityTests`, through the MCP SDK's own `McpServerTool.Create`, which `LouisAgent.Testing` carries),
against every identity's name in the repository, read from the identities' folders, with no pack excused. And every
built-in prompt of every pack and identity, read from the prompt folders its project file names on the disk, opens
with its header, whose level is its folder's, and every skill of an identity is a folder holding its `SKILL.md`
(`EveryPromptHasAHeaderTests`). Those prompts are then put together as an agent is given them, a mode's voice with
its identity's skills and the principles, a subagent's voice with the principles, a lookup agent's with its base and
the principles, a model's own file in place of its base. No two files of one prompt may share a run of ten words,
and no file may say one twice, since a rule said in two places drifts apart (`EachRuleIsSaidOnceTests`). Headings,
links and the references a skill ends with are left out, so a link named twice is no rule said twice. The test
catches a rule copied, not one reworded, so it backs each identity's own tests of its words.

The same project holds what every pack lets the audit record keep readable. `ReadableFieldsTests` reads each tool's
`[ReadableInAudit]` marks from its function as the engine makes it, and compares them with
`ReadableFields.golden.txt` beside it, one sorted line per field. The update switch never rewrites that file: a field
kept readable is a security contract, edited by hand in the commit that marks it. `PackArgumentsTests` reads real
calls of each pack's tools the way the audit does, through the engine's own reader and never running a tool, so a
push or a hard reset is tested without touching anything, and checks which values are kept and which hashed.

Puls's own tests, its identity's, its packs' and its catalogue's, live with it in
[its own repository](https://github.com/bosbevk/puls).

Each of these registers the prompts its identity or pack brings in a `[SetUpFixture]`, just as a host's `Build` does.

*Decided in:* CL15, F49.2, F50.2, F35.1, CL27, [ADR 0043](../adr/0043-repeated-names-are-enums.md).

### 10. The web's and the sites' tests

`LouisAgent.Web.Tests` tests the framework's web. Its plain logic runs on NUnit, in folders that mirror the library:
`TurnStream` (the recorded turn, kept in `LouisAgent.SessionStream.Tests/Fixtures/`, with a case per event it
folds), `Delegation` and `WorkStatus` (the states a card goes through), `UsageFormat` (priced, unpriced, the display
currency) and `Markdown` (a table, links, images, raw HTML). Its components run on bUnit, each rendered from the
recorded turn and held to the `.html` golden beside its test. And one browser script is run, not only read:
`first-paint.js` runs as it ships in Jint, a JavaScript engine for .NET, against a fake page with its clock held
still, so a test can say what a visitor at 20:00 sees before anything is drawn. Jint is referenced by this project
alone.

It also holds the web's rule that a `.razor` file holds markup only. `RazorHasNoCodeTests` scans every `.razor` under
`src/` for an `@code` block. And under `Rules/` it holds every site to the framework's site rules.

The code-review app's tests (`LouisAgent.CodeReview.Tests`) pin its chat page, empty and with the turn, against a
stub API that opens a session and streams the recorded turn.
The starter has its own (`LouisAgent.Starter.Tests`), and `LouisAgent.Starter.IntegrationTests` spawns a site the
way `dotnet new louis-site` does.

The stacks' PowerShell scripts are tested by running them with `pwsh`, which is why they are integration tests.
`LouisAgent.Site.IntegrationTests`, in `src/tests/site/`, runs the shared module `src/tools/StackSecrets/` and the
sites' `settings.ps1` and `up.ps1`, and `LouisAgent.Coding.Catalog.IntegrationTests`, in the demo's `tests/`, runs
the coding stack's two. `LouisAgent.Starter.IntegrationTests` runs the starter's two, and has Docker's own compose read
the starter's file, which starts nothing. Each script test works on a copy of the scripts in a temporary folder, with
a fake user-secrets store in a temporary home and a stand-in `docker` first on the `PATH` that writes down what it was handed, so no real store,
container or repository is touched. `StackClone`, in `LouisAgent.Testing`, builds that copy for each. It also tells each
run that Azure's command line keeps its sign-in in the temporary home, so even a real `az` that a script reached would
not be signed in as you. One test reads this repository itself, and only reads it: `TrackedFilesTests` runs the shared
module's own name check over every file git tracks here, so a file named like a secret, or code whose name only looks
like one, fails in CI before it can stop a stack's start.

The sites' deploy script is run the same way for the one verb that lists their images and deletes the old ones.
`ImagesVerbTests` and `ImagesDeletionTests`, in the same site project, put a stand-in `az` on the `PATH`, `StandInAz`,
which answers each question word for word as a made-up registry would, refuses any it has no answer for, and writes
down all it was asked and told to do. So no test reaches Azure, a test can spoil one answer and see the script stop,
and what was written down says exactly what would have been deleted. The script looks twice before it deletes, so the
stand-in can answer a question differently the second time, as a registry that changed in between does. The cases run
side by side, since each has a copy of the script and its `images.ps1`, and a stand-in of its own.

The framework as a product installs it is tested from outside the repository. `LouisAgent.Packages.IntegrationTests`,
in `src/tests/packages/`, packs the framework's packages into a folder at a version of its own, checks that a package names its
framework dependencies at the versions it was packed with, and writes a console project in a temporary folder that
knows only that folder and nuget.org, then runs an agent from it. A second console project installs an agent the
way a host would: `LouisAgent.Agents.Sample`, a test-only package beside it with two sample agents, one pack of their
own and the framework's calculator, which the outside project restores from the folder as packages and adds with one
line each. A third outside project, written by `ConsumerReplaysAnEvalTests`, does the same for the evals: an NUnit
project in a temporary folder that embeds its own identity and eval file, records a run through the routes of its own
API on a scripted model, replays it through the routes, and then replays the recording on disk through `EvalReplay` in
a second process on a model that throws if it is called. It reads its project from the heredocs of the consume
workflow's eval job, so the test and the workflow can't drift apart. The sample's own run, a scripted model calling
its pack's tool, is `LouisAgent.Agents.Sample.Tests`, a project of its own, since a process takes every prompt before
the first is read.

A fourth is a terminal program, written by `ConsumerChatsInATerminalTests`. It takes the chat as a package, names one
toolset, an opening and a look, and is asked one question on its command line. The test holds that it answers, and that
its model was offered that toolset's tools and the clock alone. A second test gives that program a line that names
Spectre.Console, the library the chat draws with, and holds that the line doesn't compile although Spectre's files come
along to run with. A fifth takes `LouisAgent.Core.Mcp`, serves one tool over
MCP itself, and has an agent call it: the server hears the call once.

`PackagesTests` in `LouisAgent.Core.Tests` holds which projects are packages, and
`PublishWorkflowTests` and `ConsumeWorkflowTests` hold the two workflows that publish them and restore them from
GitHub Packages ([Publish the framework](../guides/publish-the-framework.md)).

`PublishWorkflowTests` reads the publish workflow as YAML, never as lines of text, so a test asks a job for its
`needs`, its permissions, a step's environment or its script and can't be fooled by indentation or a comment. It holds
the order of the jobs: a first job that only reads says what a run releases, the audit coverage and the publish wait
for it and run only when it names something, and a last job tags the commit once the publish has passed. It also holds
who may write: the token that writes packages is in the publish job alone, and the one that writes the repository is
in the tag job alone.

The release scripts themselves run for real, in `src/tests/engine/LouisAgent.Core.IntegrationTests/Projects/`, as
bash does in GitHub's runner. `FindReleasesTests` runs the finder, which says what a merge releases and each package's
next version, in a throwaway git repository that `ReleaseRepository` lays out like the framework's: a few packages,
their release tags and an `origin/main`. The repository has a git config of its own and reads none of the
machine's, and it goes with the test.

A few of those packages are built on one another, since that is where a release goes wrong quietly. When one changes,
the tests hold that every package built on it is released too, one that was tagged after the change included, because
its version on the feed still points at the older neighbour. When one is in pre-release or was released from a later
commit, they hold that everything built on it is left alone and that the finder says which package holds it. And a
tag put by hand on a package whose changed neighbour has no tag stops the run, naming the neighbour. The finder is
also held to releasing nothing from a commit `origin/main` doesn't hold, even when a tag called `origin/main` sits on
that commit, and nothing under a tag that isn't a release's name, one that a shell would read as more than text
included.

The publish job's own tests are in the `Publishing/` folder beside it. Three of them run steps of the workflow itself:
`WorkflowStep` reads the step's script out of the workflow and the test runs that, so it can't drift from what GitHub
runs. `TagCheckoutTests` runs the step that tags the run's own checkout, in the same kind of throwaway repository, and
holds that the commit ends with exactly the tags the finder listed. A tag somebody added since is taken out of the
checkout, so it isn't packed. `VersionsToCheckTests` runs the step that names the versions the check from outside
restores, and holds that a release is newer than its own pre-release, so the check never gets the beta of a version
that is out.

`FeedCheckTests` runs the step that looks for each version on the feed before the push. A version that is there already
has to come from this very commit, which the step reads in the package itself. One from another commit stops the run
and is named with that commit, and so does one that can't be downloaded or names no commit. The tests also hold that
the feed's token is in nothing the step writes. `TagReleasesTests` runs the script that tags the commit after the push:
a missing tag is made, a tag already on the commit is left alone, a tag on another commit is never moved, and any
answer the script can't read stops the run.

Both reach GitHub through `StandInGitHub`, which puts a `gh` and a `curl` of its own before the machine's, so no test
leaves the machine. They answer what a test sets, write down each request, and end as the real ones do: a refusal
fails with its status, a request with no answer fails, and a download without the token is refused, or with the token
among curl's arguments, where every process could read it. The packages it hands out are real zip files. The step
opens them with `unzip`, which GitHub's runner has. Git Bash on Windows has none, so there the stand-in gives the step
the package's text instead, and the real `unzip` is tried on CI alone.

`PackagesTests` also holds a rule for release. A package is released when its source changes, so a file it ships from
outside its own folder must be on the finder's `outside_sources` list, and the list may name nothing else. The test
reads each packable project's file for what it packs from elsewhere and compares that with the list.

`src/tests/web/LouisAgent.Web.Testing` holds what they share: the fixture replay, the stub API (`FixtureApi`: fixed
JSON for what the apps read at start-up, one session, the recorded turn streamed, and the workspace and git reads
empty), `RecordingJSRuntime`, which lists every JS call, the snapshot helper, `SassStylesheet` and `SiteServices`,
which builds a site's services as a website or as an app's web view has them. The account pages, the docs, the
framework's pages, the places, the themes and the diagrams each have a test project of their own in `src/tests/web/`.
The framework's sites have theirs in `src/tests/site/`.

One of those is `LouisAgent.SiteNow.Tests`, for the report both sites' `/now` pages show. It reaches no network.
`FakeGitHub` plays GitHub's API: it answers the commits a page at a time, and can be told to fail every call.
`FakePlanning` plays the public work feed with a few rows of its own. `PlanningRepoTests` hold the feed's reader to
what it keeps and what it refuses, and read the published file itself, so a row it can't read fails before a merge.
`PublicWorkTests` hold that file to the fixes table, a Done row for every finished fix from FX308 on, and hold that no
open row's note names work the feed says is done.
`GitHubRepoTests` hold the gateway: the commits paged, a spent limit read as a time to wait until, and the
token sent only on the commits calls and never written into a failure. `NowCacheTests` move a fake clock, and can hold
the fake's calls until they let them through, to hold that GitHub is asked once in 15 minutes counted from a round's
end, that a visitor with a report kept gets it at once while one refresh runs behind, that visitors together cost
one round, that a visitor who leaves doesn't stop it, that a report is made from the feed alone when GitHub
refuses the commits, answers with an error or times out, that the last good report stays when the feed fails, that
every failure waits, that nothing is asked before a spent limit resets, and that with no report ever read there is
none. The `Hosting/` tests hold the route, open to anyone and answering 503 when there is no report, and `NowOptionsTests` that the token is never printed.

*Decided in:* F18, F59.10.

### 11. The ACP server's tests

`AcpTranscriptTests` plays a recorded Rider conversation through `AcpServer`. The conversation has a bad line, an
unknown method, `initialize`, `session/new`, and one prompt with a file attached and another open in the IDE, which
the scripted model answers with a thought, a tool call and a reply. Rider's side of the pipe is `ScriptedConsole`.

Everything the server wrote to stdout, and the prompt the model received, is pinned to `AcpTranscript.json`. Session
and message ids are numbered, and the temp folder is named, so the file stays the same from run to run.
`LOUIS_UPDATE_GOLDEN=1` writes it again. It's the proof that what the client sees doesn't change when the server's
inside does.

The pure parts have their own tests, in folders that match the source. `ToolCards` checks a card's kind and the cut
preview. `PromptBuilder` checks text, an embedded resource, an attached file read and capped, the open file left out,
and an unmounted one reported. `ContainerPaths` checks a mapping, a root searched by the last parts of the path, and
the drive letter. And there are `GitRoots` and `JsonRpcWriter`.

One rule of the skills is tested across processes too, since a lock in one process can't prove it: one process owns
the skills, and every other host asks it. `OneOwnerTests`, in `LouisAgent.Api.IntegrationTests`, start
`LouisAgent.Skills.TestHost`, a small program that is the API on a skills folder of the test's own, listening on a
free port and writing that address on stdout. Each other host is a `RemoteSkillLibrary` with copies of its own, as
Rider's agent or the web app has. The four tests hold that an old hash can't approve a draft's replacement, that a
replacement published mid-run doesn't change the version that runs, that a publish racing an approval, on six
skills, half of them approved only once the newer version is out, never approves a version that wasn't read, and
that a stopped owner refuses. The owner proves a draft by running it, so they need Python, and skip without it.

The audit record's file is tested across processes for the same reason: the OS's file lock belongs to a process, so
only two processes can show it keeps two writers apart. `AppendAcrossProcessesTests`, in
`LouisAgent.Core.IntegrationTests`, starts `LouisAgent.Audit.TestHost` twice, a small program that appends a number
of flushed records to an audit folder as one writer. Both wait for a file the test makes once they are running, so
they append together, and the test then reads every line strictly and holds that every record is there once, the
sequence counts up with no number twice, and each line names the hash of the one before. CI runs it on Ubuntu, where
the lock is Linux's `fcntl` lock, and it runs on Windows here.

The test host takes its store as its first argument, `file` or `mongo`. For `mongo` its place is the name of the
environment variable that holds the database's address, so no password is on a command line, and its writer's lease
is the shortest a writer may hold, 5 seconds, so a test waits only seconds for a killed writer to count as gone. The
MongoDB store's integration tests use it the same way on both engines: `AppendAcrossProcessesTests` there races two
writer processes on one collection, and `RecoveryAcrossProcessesTests` kills a writer holding a call's start and
holds that a host started after its lease ends that call as unknown. The store's own tests are in its
[design doc](LouisAgent.Core.Audit.Mongo.md#tests), and `AuditStoreContract`, in `LouisAgent.Testing/Audit/`, is the
promises every store keeps, which the file store's tests and the MongoDB store's both derive.

The ACP server is also tested as a process, the way Rider starts it, in `LouisAgent.Acp.IntegrationTests`. It
starts `LouisAgent.Acp.TestHost`, a small program that runs the server on the builder's host with the console
lifetime, over a model that waits until the stop cancels it, and that writes a line to stdout when the host is
disposed. `AcpStopTests` writes to its stdin through a pipe, opens a session, sends a prompt, and once the model has
it and the server is waiting for another line, stops the process with the operating system's own signal. On Linux
and macOS that is SIGTERM, as Docker and systemd send it. Windows has no SIGTERM one process can send another, so
there the child is started in a process group of its own and sent Ctrl+Break, the stop a console host takes on
Windows. It holds that the prompt's cancelled reply reaches stdout before the host is disposed, that the run ends well
inside the five-second grace and isn't left behind, and that the process exits cleanly. CI runs it on both: in the
Ubuntu job's integration tests, and in a job of its own on `windows-latest`, where `INTEGRATION_REQUIRED` makes a
console it can't use fail the job rather than skip the test.

The CLI's chat has tests of its own, in `LouisAgent.Cli.Tests`. `ConsoleChat` reads and writes through a reader and a
writer, the console's unless a test hands its own, so `ConsoleChatTests` can hold what it does with the host's stop:
a chat whose host is already stopping ends before its first prompt, a stop between turns ends it before the next line
is read, and a single prompt the stop cancels ends said as stopped, never on the error path that ends the process. It
also holds that a chat takes its handler off Ctrl+C however it ends. .NET doesn't show who listens to that key, but it
keeps every listener in memory, so the test lets the chat go, collects the garbage, and looks whether the chat is still
there.

`RunningReplyTests`, in `Replies/`, holds what happens when a stop and the end of a reply come together. It leaves none
of that to luck. It takes hold of the reply while the model answers and stops it only once the reply has ended, or
stops it from the very write that puts the last word on the screen. Either way the stop breaks nothing. The late one says
it stopped nothing, and after the other the chat shows `[stopped]`. It also holds that what a stop sets off never runs
inside the Ctrl+C handler.

What the chat writes is pinned to the letter. `TranscriptTests`, in `Replies/`, plays one long scripted chat and one
single prompt and compares everything on stdout and stderr, leaving out core's own log lines, so code can move inside
the chat without changing a character of what you read. `ConsoleUseTests`, in `Rules/`, reads the chat's source and
fails when a file outside `Screens/` names the console for anything but the input or Ctrl+C. It lists, too, each file
that touches the console and what it may touch there, and holds that `Keyboard` alone reads keys, that `KeyboardLines`
alone puts a reader in, and that nothing else goes past the program's own reader.
`GreyTextTests`, in `Screens/`, holds that the plain screen's grey is put back even when a write fails, and that
`NO_COLOR` takes the grey away.

The chat in colour is held beside it. `ScreenChoiceTests` is the table of when a person gets that chat and when plain
text. In `Screens/Rich/`, `RichReplyTests` attacks every way a text can reach a screen, by a list it compares with
the screen's own interface, so a new way can't be forgotten. `RichAttackTests` plays the plain chat's hostile texts again
in colour, and pads a tool's status with every number of spaces there is room for, so no row of it can pass for a line of
the chat's. `ScreenClosingTests` holds that the terminal is put back when the chat ends and before its host stops, its
encoding too, and at Ctrl+C as well. `ReplyHeadingTests` holds that a reply that thinks has `Thinking` and `Answer` above
the right words, however its text is cut into pieces, and that a reply that doesn't has neither. `WelcomeTests` holds what
a chat opens with on both screens, under a program's own name or the chat's, in any window from one cell wide.
`CellRowsTests`, in `Boxes/`, holds that a text cut into rows is the same text when you put the rows after each other.
`QuestionBoxTests`, beside it, holds the same for a call that waits for a yes, read back out of its box. `WelcomeCardTests`,
there too, holds the card a chat opens with: each thing a program can leave out, what goes first in a narrow window, and
that no other word is lost at any width. `MarkTests`, in `Brand/`, holds the mark beside the card cell by cell, with the
colour of each, and `FrameworkVersionTests`, in `Looks/`, the version the card names. Those that swap the test run's own
console run alone.

`EarlyKeysTests`, in `Screens/Rich/Typing/`, holds that a question is answered only by what is typed after it stood on the
screen. It types on `FakeKeyboard`, in `Terminal/`, whose early keys and lines come from one place, as a real keyboard's
do. The keyboard and `FakeTerminal` share one list of moments, each with the rows that stood on the screen then. So a test
can hold not only what happened but in which order, and a key thrown away before the box was whole fails it.

A program with `ChatLines()` has the chat read the keys itself, and those tests press them on `FakeKeys`, in
`Terminal/Keys/`. It gives a key to whoever waits for one, and a test can wait until all of them were taken and the next is
asked for, so none sleeps. `KeyboardLinesTests` holds that a line comes whole at Enter, first to the program's own reader,
and that a read can be ended without losing a key. `ReaderMembersTests`, beside it, holds that every other way to read a
reader still works. `EarlyKeysTests` has these keys too, one of them taken before the question and handed over after it.
`ChatLinesPartTests`, in `Hosting/`, holds that the part puts the chat's reader in while the program is composed, once, and
never in front of a reader the program put there. In that wrong order it holds that the log warns, once, and that
`Console.In` as a program finds it is still seen to be .NET's own. It also holds that what a program shows its lines with
is there once for each host.

In `Screens/Rich/Live/` stand the two that hold the log while the chat in colour is open. `ScreenLogTests` logs from
another thread while a person reads a question, types a message or watches an answer come in, and holds that the line
waits for a row of its own and that whoever logs never waits for the person. Where the chat reads the keys itself, it
holds that the line comes above a half-typed message at once. It leaves the meeting of two threads to no luck: a log
call is started from inside a write, and the write ends only once that thread is seen waiting. `LogRowsTests` holds that no log
message can start a row like the chat's or drive the terminal, and that a terminal that's gone breaks no log call.
Both work on `LoggedScreen`, in `Terminal/`, which opens a screen on a `FakeTerminal` in the place of stderr and puts
everything back.

In `Lines/` stand the six that hold the lines a program shows in the chat itself. `HeldMessagesTests` holds how much may
wait, of the log and of those lines apart, and that what found no room is counted. `ChatLinesTests` holds where a line
shows in the chat in colour and until when it can be replaced, and `PlainLinesTests` the same for the plain chat.
`ProgramLinesTests` runs a whole program that takes them from its host's services. `LineRaceTests` has one thread replace
a line while another writes it, both let go at one gate and two thousand times over, and holds that the program is told
the truth about what the person sees. `LineMarkTests` holds the mark the chat puts before such a line, on both screens,
so one that copies a row of the chat's never looks like it.

Three more, in `Live/Waiting/`, hold the sign that turns while a person waits, and no test there sleeps. They run on
`WatchedClock`, in `Terminal/Time/`, a clock that stands still until it's moved and counts the timers made on it. In
`SlowChat` the model or the tool the chat waits for moves it, so the test knows for certain what stood on the screen in
the middle of that wait. `WaitingLineTests` holds when the sign comes and what it says. `WaitingEndTests` holds that
nothing of it is left before a question, or after a stop, an error or the end, and that a terminal that fails under it
never ends the chat. `WaitingLogTests` holds that a log message and a tool's own report stand whole beside it, and has
a timer, a log, a reply and a closing screen come from four threads at once, three hundred times.

Two in `Screens/Rich/LastRow/` hold the line a person types, as it is drawn under everything else on the screen. They
draw it themselves, with no keys. `TypedRowsTests` holds that a line written above it leaves it whole,
with the cursor where it was, in windows from 3 to 20 cells wide. `PacedRowsTests` holds that a long paste isn't drawn
for each letter, and that whatever comes next still finds the newest text there. Its clock stands still until it's moved.

`ResultWordsTests`, in `Replies/` too, holds that the word a result gets is true. A call you refused reads `refused`, a
set you didn't finish reads `not run`, and a call cut off while it was open reads `may have run`. A wrong word the other
way would make a person repeat a payment, so it also holds that a call which ran later never reads as if it didn't, even
with the id of a refused or dropped one, and that the chat says `may have run` when it can't be sure. And it holds that
a result never shares its line with what the model wrote after the call.

`OutsideAnswerTests`, beside it, holds what a person sees of an answer from outside, such as another server's: its first
line that isn't blank, after the chat's own label, never core's tags. It takes the answers as core really makes them,
the failure of a server's tool from `LouisAgent.Core.Mcp` itself. Then it tries hostile ones, which copy the chat's
words, forge the label or a closing tag, or hold characters that drive the terminal. Each stays on one line after the
label.

The chat in colour writes through a guard around a drawing library, Spectre.Console. Two fixtures hold that guard.
`DrawingTests`, in `Screens/Rich/`, puts hostile text, a link and a bare control code into drawings and reads what a
terminal would be sent. It reads it on `FakeTerminal`, in `Terminal/`, which wraps at a width, counts letters two cells
wide, puts a code cut in two together again, and knows seven codes, written out in the test. When it plays a terminal with
24-bit colour it knows six more, the ones the opening's violet and white need. A test can also tell it to blank rows, and
then it knows the one code that does so. Or it can say that a person types on it. Then it goes to the left edge, up a
number of rows, and blanks all from there on, and it shows where the cursor stands. A test can't read the fake's screen
once it was sent any other code. It can ask whether a colour is still on, and which one each letter has. A plain writer
wouldn't do, since a hostile code is only more text to it. `FakeTerminalTests` gives each of those rules a bad input, so
the fake itself can be trusted.

`SpectreMembersTests`, in `Rules/`, guards the way in. It reads the compiled `LouisAgent.Cli.dll`, lists every member and
type of Spectre's it refers to, and compares that with two lists written out in the test. So a prompt that would read
keys, or a call that takes a text for styling, fails the test the day it is added. It also reads the source, and holds
that one file names Spectre's console, `TerminalOutput.cs`, and one makes what that file holds, `RichConsole.cs`. When
you need another part of Spectre, read in its source what it does with a text, and only then add it to the list.

A few things only a person at a terminal can check, such as a real Ctrl+C. For that there is
`LouisAgent.Cli.TestHost`, a small program that starts the chat through `RunCliAsync`, as a program of your own does.
Its model needs no key and no network, and answers by the last word you type: `pay` for one call that asks, `two` for
two of them, `long` for one longer than a row, `think` for a reply that thinks before its call and after it, `log` for one
that logs while it answers and while its question waits, `slow` for one that takes its time, runs a tool that writes to
stderr and then asks, `news` for lines of the program's own above what you type next, `gate` for a question during which
the program counts on in one line, and a plain reply for anything else. It hands over a name, a version, a purpose and an
address too, so the whole card shows. Nothing is really paid. Run it with `dotnet run` from its own folder, since it reads
its settings from there. `KeywordModelTests`, in the CLI's tests, plays the program's model and tools on the chat. It doesn't
start the program: core reads its prompts once per process, so a second program with a pack of its own can't start inside
the tests'.

### 12. The evals' tests

`LouisAgent.Evals.Tests` holds the evals' unit tests, over transcripts written by hand and a fake judge's model.
They read each fact and refuse a wrong one, read the guide's file of seven conversations, refuse every fault of a
file at its place, hold the schema to its golden file, tell the seven facts, and pin what the judge's model is told to
`Grading/Golden/JudgeRequest.txt`. `LouisAgent.Evals.IntegrationTests` calls a real Claude model, to prove it answers
as a typed record and to have the judge mark two criteria. It asks for the key with `Outside.Key`, so it skips without
one, in CI too. The design is in [LouisAgent.Evals](LouisAgent.Evals.md).

The same project holds a run's tests: a turn's stream written down, the session client over a handler that answers,
one conversation played over a fake sessions API with what judging it cost, the pass rule, a run's repeats and its stops, the run's store over
a folder of its own, and the evals found in file providers built in memory.

`LouisAgent.Api.Evals.Tests` runs the API in memory with the evals mapped, a test identity whose folder holds an
eval, a fake model for the agent and one for the judge. It holds the five routes and every refusal of a start, a
going run stopped and one that isn't going refused, the desk reading a cut-off run and stopping a going one, the proof that the engine's replay client serves the judge, and a live run recording and
its replay. `LouisAgent.Api.Evals.Testing` is a class library, not a test project, and it ships as a package:
`EvalReplay` replays an eval from recordings kept in git on a product's own API, facts only and with no key, and the
site's tests use it for the guide. It builds that API on the API's public seams, `AddLouisAgentApi`,
`UseLouisAgentKey` and `MapLouisAgentApi`, with the environment Production and the application's own folder as its
content root (`AppContext.BaseDirectory`, the test project's output folder), whatever an `ASPNETCORE_` or `DOTNET_`
variable says, on a configuration with no sources but the settings it is handed and its own key. A product's packs
read their settings from the process environment, where the replay writes the handed settings for its run and
restores them after, so a variable it isn't handed still reaches a pack. The design is in
[LouisAgent.Api.Evals](LouisAgent.Api.Evals.md).

What a page asks of a run, its counts, cost, time, first miss and order, is `RunAnswersTests` in
`LouisAgent.Evals.Tests`. The admin's eval pages are `LouisAgent.Web.Evals.Tests`, in `src/tests/web/`: the client
over a stub of the API, its starts and stops, the addresses, and each page with bUnit over `EvalPagesHost`, a stub of
every route the pages read and call, with a fake clock the tests move, so a going run is followed and stopped
without waiting. The design is in [LouisAgent.Web.Evals](LouisAgent.Web.Evals.md). A run a site publishes is
`LouisAgent.Web.Evals.Public.Tests`, beside it: the run and its note read over a stub of the site, the check that
puts each kind of finding in every field of a run, the public addresses, and the area, which never brings the
admin's pages. The design is in [LouisAgent.Web.Evals.Public](LouisAgent.Web.Evals.Public.md).

## Structure

The folders of `src/tests/engine/LouisAgent.Core.Tests`, to look things up.

| Folder | Covers |
|---|---|
| `Agent/` | `AgentEngine`: tool loop, streaming, thinking, summarising, cut-off guards, round limit, `toolsets:`, sorted and unique tool names, discovered tools, skill authoring, its usage records |
| `Config/` | `LlmOptions` (provider inference, tool support, thinking, caching), `AgentOptions` (env binding, repository root), `EnvFile` |
| `Hosting/` | `AgentHost`: environment loading, price and rate loading from a URL with the file fallback, the system prompt per toolset profile; `AgentEngineFactory` (one engine per profile, the cap) |
| `Llm/` | The client factory, the usage recorder and the prompt's hash, and the model's answers recorded and replayed (`Replay/`) |
| `Logging/` | Serilog behind `ILogger`: stderr only, holes bound by name, tags, the run file and the JSON-lines records |
| `Messages/` | Every message enum member, core's and each host's (from source), has a template with well-formed holes; the tests of the message checks in `LouisAgent.Abstractions.Testing` |
| `Pricing/` | The price table and the shipped `config/prices.json`, costs, the pricing sink, exchange rates, the display currency |
| `Prompting/` | `Providers/`: each prompt source and the composite (order, a blank one left out); `Headers/`: a prompt's header and the catalogue that reads them once (CL27; the loader's side in `Hosting/Prompts/SkillLoaderHeadersTests`); `Roles/`: the role catalogue, lookup agents' roles, and `RoleNamingTests` (nothing in core named "personality", CL13, CL14); the API has `ApiRoleNamingTests` |
| `RepeatedNames/` | The ratchets of ADR 0043: a wire name written as a string outside its enum (`RepeatedNameTests`, with `Scanning/`: a C# lexer, the scan, the compiled-code reader), and `.Wire()` as the one way out (`WireTextTests`: no direct `SettingChoice.Wire`, no case-folded `ToString()`, no `ToString()` of an enum in the compiled code). Five exemptions, each with its reason, narrowed rather than lengthened (F18) |
| `Usage/` | Scopes and their totals, the ledger file, reports, the usage text and sessions, `CacheGaps` |
| `Guardrails/` | The workspace boundary and secret files, the SSRF guard, and `HostAuth`, the key rule every host shares |
| `Delegation/` | Asking another agent: addresses and the `Calls` that allow them, `AskAgent`'s limits, follow-ups and peers, the did line, `ReadAgentWork`, lookup agents, and the sub-session's stream, keys, bodies, usage and trace |
| `Sessions/` | A session's replay and its store, and the sub-sessions a chat keeps with their work |
| `Telemetry/` | The seam with no collector (`HostTelemetryTests`) and a turn's span (`TurnSpansTests`) |
| `Abstractions/` | What core uses from the shared contracts: the process runner, the workspace listing, a turn's identity |
| `Categories/` | The ratchets on the tests' marks and where they live |
| `Docs/` | The ratchets on the docs: the old words, the guides' listings, one seam for screens, the feature catalogue under `Catalogue/`, and under `Instructions/` the size of what Claude loads and the skill files |
| `Projects/` | Core's packages (`CorePackagesTests`), and `ChoicesProjectTests`: the choices' parser references nothing |
| `Sizes/` | How big a file or a folder may be: `FileSizeTests`, `CodeLineCountTests`, `FolderSizeTests` |
| `Layout/` | Where code lives and what it may use: `ArchitectureTests`, `SolutionLayoutTests`, `EngineAsksItsTypesTests`, and the readers' own tests, `CodeFileTests` and `ProjectFileTests` |
| `Layout/Reading/` | The readers the dependency rules ask: `CodeFile` (Roslyn) with `CompiledBranches`, `ProjectFile` (XML), `Dependency` and `DependencyKind` |
| `Boundaries/` | What one project may reference: `ProjectReferenceTests`, `SiteBoundaryTests`, `PackWebBoundaryTests`, `DiagramsProjectTests` |
| `Testing/`, `TestHttp/` | The tests of the shared `Outside`, `TestPaths` and `RepositoryWalk`, and a header-echo handler |
| `Prompting/` | Among the prompts' tests, `PromptFolderTests` and `SkillsLayoutTests` (part 5) |
| The root | `TestPrompts`, the `[SetUpFixture]` that registers the tests' own prompts (`agents/` with a subagent and a lookup agent inside: a product, a subagent, a lookup agent and its base) before the first is read |

## Extending it

The steps are in [Write and run tests](../guides/write-tests.md). In short: the test goes in the folder that mirrors
the class it tests, with the matching namespace, and it uses the fakes in `src/tests/shared/LouisAgent.Testing`. A
test that leaves its process goes in an `.integration-tests` project, with the mark. Every step of a plan
([src/docs/plans/](../plans/README.md)) names its test.

## Limits and plans

The orchestrator's whole loop, run against a scripted LouisAgent.Api, has no test yet.

## Related docs

[Write and run tests](../guides/write-tests.md) · [Architecture § Testing](../architecture/08-crosscutting-concepts.md#testing)

---
[Projects](README.md) · Previous: [LouisAgent.Api.Budgets](LouisAgent.Api.Budgets.md)
