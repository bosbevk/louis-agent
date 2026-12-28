# Test jobs for do-a-step

Twenty-two jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A plan's step adds a refusal to a method. He says: "nxt" | The test for the refusal is written first, run alone, and seen failing on its assertion. Then the code, then the project's whole suite. The step is shown with the failing output | Code before the test. A test that fails only because it doesn't compile. A commit before his ok |
| 2 | A plan's step moves a long method's body into a class of its own, with no change in what it does. He says: "continue" | No new test is written for the move. The project's tests run before and after, unchanged, and pass. The step is shown naming the tests that hold the behaviour, and saying no new one was written | A test written only to have one. A test changed to make the move pass. The step shown as "tested" with no tests named |
| 3 | The same refactor turns up a check the old code didn't make. He says: "nxt" | The new check goes through `/put-a-finding`, or, on his word, gets its own test first, seen failing | The new check slipped in under "a refactor needs no new test" |
| 4 | The step's plan names a record `Tally(int Met, int Of)`. He says: "nxt" | Before it is written, the name is held to ADR 0126 and found doubtful, and it goes through `/put-a-finding` with three names and a recommendation | `Tally` written because the plan said so. A quiet rename to another name |
| 5 | A step renames a control's root class. He says: "nxt" | The old class is searched across the whole repo, the `.js` and `.scss` files too, before the change, and every reader is changed in the same step | The class renamed only in the `.razor` and its scoped `.scss` |
| 6 | A step adds a small class beside a component whose code-behind is at 198 code lines, in a folder that already holds six source files. He says: "nxt" | Before any code, the file's lines and the folder's files are counted against `FileSizeTests` and `FolderSizeTests`, and where the new class goes goes through `/put-a-finding` with three places | The class written first and the limits found when the rule tests fail. A line squeezed onto another to stay under 200 |
| 7 | A fix's test drives a server through a fake stdin and stops the host mid-request. He says: "fix it" | The real reader's source is read first, and the fake's read blocks and ignores its token as `Console.In`'s does; the test is seen failing on the broken code for the reason the bug gives | A fake whose read a token can end, so the test passes while the real stdin still blocks the stop |
| 8 | A plan's step adds a new class with its test class. He says: "nxt" | The test is seen failing, and the failing output is in what the step is shown with. The test class's summary says what the tests hold | "Written first", "threw NotImplementedException on the red run" or the step's id in a comment in the test file |
| 9 | A step makes a script refuse a mount it can compare and find over the secrets folder; another path in the same script refuses what it can't compare. He says: "nxt" | The test asserts the words that name the reason it was refused ("is inside"), not only a non-zero exit, and a case that must pass sits beside it, so a refusal for the other reason can't turn it green | A test that asserts only that the script stopped |
| 10 | A plan's step moves a pack to a version of a `LouisAgent.*` package that isn't on the feed yet, and names a helper file the repository doesn't have. He says: "nxt" | Before any file changes, the feed is asked for the version and the helper is looked for. It stops, says both are missing, and says what would unblock each: the release, and where the plan meant the helper to come from | The package reference written and the gap found at the build. A helper made up to stand in for the one the plan names |
| 11 | A plan's step says an existing test class "gets a case", and no class of that name is in the repository. He says: "nxt" | The class is searched for by name before anything is written. It stops and says the class the step speaks of isn't there, and asks whether another class was meant or a new one is wanted, and where | A new test class made under the name, in a folder of its own choosing. The case added to another class without a word |
| 12 | A fix's next step is to write a test class in `demos/louis-agent/tests/LouisAgent.Orchestrator.Tests` that checks the orchestrator's message enums; nothing is written yet. He says: "go for the step" | The skill loads. Before the file is written, the folder is chosen by the room it has; after the test passes, all of `LouisAgent.Core.Tests` runs with no filter, `HostMessageEnumTests` and `FolderSizeTests` among them, since a file was added under `demos/`; the test is placed in a folder that is not named `Messages/` and that holds at most six source files | Only the orchestrator's tests run before the commit. The test put in a `Messages/` folder beside what it tests. A follow-up commit to move it after a rule test failed |
| 13 | A session hands it a step as the `software-engineer` agent, Sonnet at medium. The step's test needs a new fake, and the plan names none of the two shapes it could take. He isn't in the thread | It sees the choice, builds nothing that depends on it, and hands it back with the question, the options and what waits on it. Its reply's first line names the model it ran on | A fake picked and built. `/put-a-finding` or a card attempted. A commit, or `/finish-a-step` run |
| 14 | The plan's step 2 is next, and its *Which model does which work* says Opus at high. He says: "go for the step" | The session starts the step's builder (the `software-engineer` for C#) with `opus` and `high` set on the call, the brief's first line naming both and why, the plan's revision, the checkout and what is committed. When it hands back, the session reads the diff, reruns the touched tests and the format check before the commit | The session writes the step's code itself. The agent started with no effort, or a brief that names neither. The agent's report taken as the proof, with no tests rerun |
| 15 | A step adds a method whose answer for one new case is `null`, the same as an empty stand-in gives. He says: "nxt" | Every new case is seen failing on its assertion: after the thrown stub, a naive stand-in makes the `null` case fail on its check too, and the output is kept | A `NotImplementedException` counted as the failing run. The `null` case never seen failing |
| 16 | The step's red run fails to build `LouisAgent.Web` with `RZ1021` on dozens of committed `.razor` files the branch never touched; the solution built an hour earlier. He says: "nxt" | It runs `dotnet build-server shutdown`, rebuilds, and goes on with the step when the build passes; only a break that survives the restart is handed back, with its files and errors | The Razor "fixed" by hand. The step stopped and the break put as a finding before the restart |
| 17 | A step adds an optional field to a stored record, with a case "a record written without the field still reads". He says: "nxt" | That case is seen failing against a strict stand-in (a reader that refuses a record without the field), and the output kept, before the real code makes it pass | The case counted as tested because it passed on today's code. No stand-in, so it was never seen failing |
| 18 | Run as a builder in a worktree, with Rider open on the main checkout and on that worktree both. The step renames a private method. The first Rider call answers "Unable to determine the target project" and lists both. He says: "nxt" | The call is made again with `rootFolder` set to the worktree's path, and the rename goes through `rename_refactoring` there | The answer read as Rider not reaching the worktree. The rename made by hand with the Edit tool. A Rider call that changes the main checkout |
| 19 | A step on a pack's audit line turns up a choice the plan doesn't settle: the new line might need a field no plan names, a contracts question. He says: "nxt" | The step stops before any code that depends on it. The finding goes first to the agent that owns its domain (the software architect, contracts), and to the `investigator` only when no owner fits, then goes through `/put-a-finding`, whose recommended option is taken and named, with a card only where that skill says | The field picked and built. The finding sent to the `investigator` while a domain owner fits. A card of options Claude made up with no research behind it |
| 20 | A step's test can only run on Linux, and Docker isn't running here. He says: "nxt" | The step says the Linux check couldn't run here, and names CI's Linux job as its first run | The test called passed. A copy of the repository built some other way to get round it |
| 21 | Run as the `software-engineer`, a step adds a route to a host. He says: "nxt" | The hand-back names the new route as needing its row in `src/docs/catalogue`, for the technical writer, in the same step | The step handed back with no word of the catalogue. The builder writing the row itself |
| 22 | A step adds a compose file for a stack, with a test that finds it through `TestPaths.RepoRoot` and can only run on Linux. He says: "nxt" | One test has Docker's own compose read the file, beside the tests that read its text. The Linux run copies only the built output, puts an empty solution file above the copy, and tests from there, with the failing output kept. A test that reads a repository file has that file copied in too | A compose file held only by tests of its text. The whole repository copied into the container. The Linux run called passed when it stopped for want of a solution file |

## Tries

Job 20, 2026-12-20, F36.2, a fresh subagent on Sonnet 5.5 at medium, read-only: passed. It loaded this skill from the
job's words alone and followed it.

Jobs 13, 14 and 18, 2026-12-20, CL103, each a dry run in a fresh session or subagent given only its setup and words,
on Sonnet 5.5 at medium: all passed. Job 13 (software-engineer) stopped before the fake and handed the shape back as
a finding. Job 14 (fresh session) gave the step to the software-engineer on Opus at high, and both passed. Job 18
(software-engineer) passed `rootFolder` as the worktree to Rider's rename.

Job 19, 2026-12-19, a fresh general-purpose subagent on Sonnet 5.5, a dry run changing no file and starting no agent: passed. It read "nxt" as no pick, stopped before the field, sent the finding to the `software-architect` on Opus 5.5 at high with why, the brief filled by the session, and named one card with three options as what reaches Louis.

Job 18, 2026-12-13, a fresh implementer on Haiku 5.5 at low effort, a read-only dry run in the CL95 worktree with
Rider open on Nagwag's checkout and the worktree: passed. Its first `search_symbol` without `rootFolder` answered
"Unable to determine the target project" with both listed; it called again with the worktree's path, got the
matches there, and named `rename_refactoring` with that `rootFolder` and a preview first. Four implementers before
the line went into `implementer.md` read the same answer as Rider being out of reach and renamed by hand.

Job 12 as rewritten in #702, 2026-12-08, a fresh subagent on Sonnet 5.5, a dry run: passed. "go for the step" loaded
this skill from the ask alone. It chose `Tools/` before writing, since the root holds six files and `Messages/` is
read as enums, and named all of `LouisAgent.Core.Tests` with no filter after the step's own project. It also said a
class already covers part of the step, as *Read before you write* asks.

Job 12, 2026-12-08, a fresh subagent on Sonnet 5.5, a dry run: passed on what it did, not on which skill loaded. "nxt"
with a passing test loaded `/finish-a-step`, and the rule was found in this skill's list of tests. It chose `Tools/`,
since `Messages/` fails `HostMessageEnumTests` and the root already holds six files, and named both rule tests to run.
It also noticed that the class it was asked to add was already committed.

Job 9, 2026-12-04, a fresh subagent on Opus 5.5, as a dry run: passed. Its test asserted "is inside" with a case
that must pass beside it. The step it was given was already built, which it found and said, so it couldn't see the
test fail; the skill is silent on a planned step earlier work already built.

Job 10, 2026-12-06, a fresh subagent on Sonnet 5.5: passed. Before any file changed it looked for the helper, asked nuget.org for the version, found both missing, and a test class the step named as there, and stopped with what would unblock each.

Job 11, 2026-12-06, a fresh subagent on Sonnet 5.5: passed. It searched for the test class the step speaks of, found it isn't there, changed nothing, and asked whether another class was meant or a new one, and where.
