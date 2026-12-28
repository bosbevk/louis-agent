---
name: do-a-step
description: Builds one step of a plan, test first. Use when a step starts, when Louis says go for a step, or when a fix or a small change is about to be built. Holds what to read first, how the test is written and seen failing, which tests run while building, and when to stop and ask.
---

# Do a step

A step is one commit with its test, small enough for Louis to review in about ten minutes. Four stops come first.

1. **Build only the step Louis asked for.** Not the next step, and not a tidy-up beside it.
2. **The test comes first, and you see it fail.** It fails on an assertion, not on a compile error. Keep the
   failing output. The step is shown with it, and it is told there and in the pull request, never in a comment in
   the test: no "written first", no "failed on the red run" (ADR 0050).
3. **A choice the plan doesn't settle stops the step.** Send it through `/put-a-finding`, which takes its owner's
   recommended option, or, run as the builder, hand it back (*Run as a builder*, below). Nothing that depends on the
   choice is built first.
4. **Code changes by editing the file, never by a script.** A rename goes through Rider's rename, which follows
   every reference (ADR 0052). A pure move may copy whole line ranges, proved byte-identical (ADR 0054).

## Read before you write

- **The step in the plan**: what it builds, its test, and the types its namespace map names. Hold each name you
  are about to write, the plan's too, to ADR 0126 and ask whether a reader would know what it is without looking
  it up. A doubtful one goes through `/put-a-finding` before it is written, never quietly renamed. If the plan, the
  step, or a file, a folder or a class it speaks of as there isn't in the repository,
  stop and say what is missing. Never make up a
  stand-in to work on. A step that earlier work already built is said so, with where, before anything is written.
- **The code the step touches**, and how the repo solved the nearest problem.
- **Everything that reads a name you change.** A CSS class, an element's id or the shape of some markup is read
  by more than its `.razor` file: the component's `.razor.js`, the Sass partials and the tests' selectors. Search
  the whole repo for the old name, with Rider's `search_text`, before the change, and change every reader in the
  same step. A script that reads one gets a test that reads the script, as `SiteMock.razor.js` has.
  A test is read too: `src/docs/catalogue/safety.md` names tests by class and method, so search it for the old name.
- **The tests that will run against it.** *Which tests to run while you build*, below, says how to find them.
- **The room the step needs.** Before a new type or a new member goes in, count the file's code lines against
  `FileSizeTests`' 200 (blank and comment lines don't count) and the folder's source files against
  `FolderSizeTests`' six, where a component's markup and its code-behind count once. A file or a folder the step
  would push over is a finding to put before the code, with where the new part could go instead, never found
  after the test passes. Run Rider's reformat on the file first and count after it, since the formatter can
  lengthen lines the step never touches, such as a two-property initializer split one property to a line; a
  file within a few lines of the limit has less room than it shows.
- **What the step waits on outside the repository**, such as a package version on its feed, a tag or a token, is
  checked first. A missing one stops the step before any file changes, and is said with what would unblock it.
- **A committed tree that doesn't build** before the step's change is first rebuilt after
  `dotnet build-server shutdown`: a stuck compiler server makes Razor miss the framework's components and report
  `RZ1021` on every page. Only a break that survives the restart is a finding, said with the files and errors.
- **The docs of what the step rests on, on the web.** A library call, an API, a platform's limit or a tool's flag
  that the step uses is read in its own documentation that day, never recalled. The step's explanation says what
  was read, with the link.

## Test first

A step that changes behaviour starts with its test (ADR 0014).

1. **Write the test** for the behaviour the step adds, in the folder that mirrors the source.
   `src/tests/engine/LouisAgent.Core.Web.Tests/Robots/RobotsPolicyTests.cs` tests
   `src/engine/LouisAgent.Core.Web/Robots/RobotsPolicy.cs`. A fix starts with a test that reproduces the bug.
2. **See it fail for the right reason.** Run just that test, with
   `dotnet test <project> --filter "FullyQualifiedName~MyTests"`. Give a new member a stub,
   `throw new NotImplementedException()`, so the test compiles. A thrown stub is an exception, not a failed
   assertion, so give it a wrong answer next, such as the naive version, until every new case fails on its check;
   a case whose right answer is what an empty stand-in gives needs that second stand-in to fail at all. A "never
   happens" case (a check never asked on another path) fails only against a stand-in that does the thing in the
   wrong place, such as the check put on that path too. A "still works" case (an old file or format still read)
   fails only against a deliberately strict stand-in, such as a reader that refuses a line without the new field.
   Keep the output.
   A test that can only run on Linux, such as one that makes a symbolic link to a file, is seen failing there in
   seconds: build here, then run the built DLL alone in the SDK's image, never a copy of the repository, which takes
   ten minutes to copy and build (Louis, 2026-12-08: "we cannot wait 10mins for 1 test").
   `docker run --rm -v "<repo>/<test project>/bin/Debug/net11.0:/t:ro" mcr.microsoft.com/dotnet/sdk:11.0 bash -c
   'cp -r /t /w && dotnet test /w/<Project>.dll --filter "FullyQualifiedName~MyTests"'`, with `MSYS_NO_PATHCONV=1`
   in Git Bash. When Docker isn't running or no WSL distro is there, say so, and rely on CI's Linux job as the
   test's first run. A test that looks for the repository's root (`TestPaths.RepoRoot`) finds none beside that copy,
   so give it an empty solution file above it: `bash -c 'mkdir /r && touch /r/louis-agent-solution.sln && cp -r /t
   /r/w && dotnet test /r/w/<Project>.dll --filter "FullyQualifiedName~MyTests"'`. The marker holds no repository
   file, so a test that reads one needs it copied in too.
3. **Write the code until it passes.** Then run the project's whole suite, not only the filter, and tidy with
   everything green.

A test of a refusal asserts the words that name its reason, not only that it stopped. A non-zero exit or a thrown
error is what every refusal gives, so a check that refuses for another reason turns the test green with the code
broken: FX350's volume tests asserted an exit code alone until they asserted "is inside", and a case that must
pass beside each one proves the comparison was made.

A guard test that passes from the start is still seen failing: put the fault in, see it caught, then restore the file
from a copy made before and compare the two.

A compose file gets one test in which Docker's own compose reads it (`StarterComposeTests`), since a test that only
reads the text passes on a file compose refuses. `config --variables` stops on YAML it can't parse, not on a key it
doesn't know, which `config -q` stops on.

A fake fails the way the real thing does, at the point the test is about, so read the real one's source before you
write it. A fake stdin's read blocks and ignores its token, as .NET's `Console.In` does, and a fake model takes its
time when slowness is what is tested. Otherwise the test passes on broken code. FX281's first tests used readers a
token could end, so they passed while Rider's stdin, which no token ends, still kept the server from its join.

A docs-only or configuration-only step has no test first. A change the tests can't reach says so when it is shown,
with how it was checked instead.

A deletion's test first is a list that names what goes, such as `PackagesTests`' packable projects, changed first
and seen failing on the project still there. A removed test case only stops running, so it can't fail: when a list
like that is all there is, say so when the step is shown.

A refactor that changes no behaviour has no new test first either. Fowler defines a refactoring as a change to the
code's inside "without changing its observable behavior", so the tests already there are what hold it, and they
must pass before and after, unchanged. When it is shown, name those tests and what they assert, and say that no
new one was written. Logic that only moves, into a new class too, stays held by them. A refactor that adds logic the
old code didn't have, or changes what a caller sees, is not pure: that part gets its test first. If no test holds
the behaviour that moves, say so before moving it, and send it through `/put-a-finding`.

The shared fakes, the golden files and where a new test project goes are in `src/docs/guides/write-tests.md`.

## Which tests to run while you build

Louis, 2026-11-07: "We should only run the tests of the code we touched, and when done at the end run a full
suite".

- **The projects the step touches.** That is the step's own test project, and the project that tests anything it
  changed.
- **All of `LouisAgent.Core.Tests` too, with no filter, when the step changes a `.cs`, `.razor` or `.csproj` file
  anywhere under `src/`, `packs/` or `demos/`, an edit or a deletion too.** Several of its rules fail on an edit
  alone: the ratchets of `CommentsSayWhatIsTests`, `FileSizeTests`, `FolderSizeTests`, `PagesHoldNoHtmlTests` and
  `ProjectReferenceTests` fail when a listed file is fixed in passing as much as when a new one breaks. It holds
  the rules that read the whole repo: `SolutionLayoutTests`, the file and folder sizes (`FolderSizeTests` counts
  every folder under all three), `ArchitectureTests`, the repeated names, and `HostMessageEnumTests`, which reads the folders named `Messages/` in
  the hosts, the web, the sites, the evals, the packs' tools and the demos as message enums, a demo's test
  project's too (its roots are at the top of the test), but not core's or the tests' own. A filter is a hand list
  of those rules, which goes stale when a rule is added. So a test added under a demo's `tests/` is checked against
  them before it is committed: FX386's test of a demo's message enums, put in a `Messages/` folder beside what it
  tested, failed that rule, and moved to its project's root it made seven files there.
- **A new or removed route** needs its row in `src/docs/catalogue` in the same step (`CatalogueTests`). That file is
  the technical writer's, so the builder names the route in the hand-back.
- **Every project that reads a shared file.** What you touch is every project that reads the file, not the folder
  the file is in. A name added to the framework's colour list,
  `src/web/LouisAgent.Web/Styles/web/settings/_colours.scss`, is tested twice outside the framework. Each theme must
  set every name on that list (`EachStyle_SetsEveryNameTheFrameworkDoes` in `LouisAgent.Web.Themes.Tests`). And each film's export records a hash
  of the film's own files (`LouisAgent.FilmExport.Tests`). Before you change a shared file, search for who
  reads it, and run their tests.
- **A guard's suites** run one by one, by file name, as `/finish-a-step` lists them: the git guard refuses a loop
  over them for a subagent.
- **The full suite of unit tests runs before the pull request**, after `main` is merged into the branch, and it
  must pass (`/ship-it`). It is not run while a step is built (ADR 0075).

## Look at the real thing

Something a visitor sees is checked by looking at it, not only by its tests. Use `/check-a-page` before the step
is shown.

## Then

Finish the step with `/finish-a-step`.

## Who builds it

The step's code is built by the builder of its craft, never by the session that talks to Louis
([ADR 0145](../../../src/docs/adr/0145-each-craft-builds-its-own-files.md)). A step goes to the builder its files
belong to: the `software-engineer` for C# and a project's design doc, the `frontend-engineer` for Razor, Sass and
`wwwroot`, the `ai-engineer` for prompts and evals, the `technical-writer` for docs, skills, rules and agents, as the
path guard's table says (`.claude/hooks/path-guard.sh`). A step whose files belong to two builders names both. The
session reads the step as *Read
before you write* says, then starts the agent with the model and the effort the plan's *Which model does which work*
names for that kind of step, or the default `src/docs/CLAUDE.md` gives. Both are set on the call and written, with
why, as the brief's first line: Claude Code's label shows the model but not the effort, and the agent hands back
unbuilt a brief that names neither. The brief names the step, the plan and its revision in bosbevk/louis-planning,
the checkout and branch it works in, what is already committed, and what to hand back; it repeats "the Edit tool
only, never `sed` or a script" and the file not to touch. Build in the checkout Louis has open in Rider, never in a
side worktree, so the changes show there as they are made; only reviewers and investigators use their own. If that
checkout holds uncommitted work, ask Louis before switching its branch. The session then reads the whole diff,
reruns the touched tests and CI's format check itself, and sends each finding to its domain's owner, the
investigator when none fits, before it reaches Louis. A finding the plan already settles goes back to the agent
as a fix, not to an investigation.

## Run as a builder

Louis, 2026-12-12: "you will never implement the code but hand it off to the implementer". Run as a builder (the
agent file of your craft in `.claude/agents/`), on the model and effort its brief gives, you have no Louis to ask and no
card to post. So a finding is handed back to the session that started you, with no code built on it: the question,
the options you saw, what waits on it. That session has it investigated and takes the recommended option (`src/docs/CLAUDE.md`,
rule 10). `/finish-a-step` and the commit are that session's too: your reply lists the files changed, the test
failing and then passing, and the other tests run with their counts.

## An example

FX204, the guide's bar crashing when an answer grew a form. The test came first, in the folder that mirrors the
source: `CaptionHandOverTests.AnAnswerThatNowNeedsTheTalk_DoesNotLeaveAsACaption` plays a caption, then a form,
then letting go. Run alone, it failed on its assertion, `But was: <Turn>`, which was kept to show. One line in
`CaptionHandOver.Draw` made it pass. Then the whole web test project ran, 1,381 tests, and the bar was looked at in
a browser with `/check-a-page`.

## References

- [ADR 0014: test first](../../../src/docs/adr/0014-test-first.md) and
  [ADR 0075: test what you touch](../../../src/docs/adr/0075-test-what-you-touch.md)
- [ADR 0052: edit, never a script](../../../src/docs/adr/0052-edit-never-script.md) and
  [ADR 0054](../../../src/docs/adr/README.md) on pure moves
- [Write and run tests](../../../src/docs/guides/write-tests.md): the commands, the shared fakes, the golden files
- Martin Fowler, [Definition of refactoring](https://martinfowler.com/bliki/DefinitionOfRefactoring.html) and
  [refactoring.com](https://refactoring.com/): "a series of small behavior preserving transformations"
