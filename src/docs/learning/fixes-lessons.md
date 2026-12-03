# Lessons from the fixes

> **Answers:** what each fix taught, in one place, now that the fix docs are folded (CL24, 2026-10-29) · **Written by**
> Claude, for Louis to read

![Lessons from the fixes: what each fix taught, by its skill, most of them about testing and shipping](diagrams/fixes-lessons.svg)

Each fix's symptom and cause stay in its row of the [fixes table](../fixes/README.md); the whole doc as it was is at
the tag [`pre-cl24`](https://github.com/bosbevk/louis-agent/tree/pre-cl24/docs/fixes). Here is what each one taught,
with its skill in the [goal](../GOAL.md)'s map. The ones with a write-up of their own skill are told at more length
there: FX1 and FX5 to FX7 in [13](13-cost-and-token-economics.md), FX4 in [9](09-sessions-and-state.md), FX10 to FX14 in
[10](10-multi-agent-orchestration.md), FX18 to FX20 in [15](15-safety-and-security.md), FX25 in
[12](12-evaluation.md).

## FX1 · Keep the tools on the request after the 10-round limit

**Preserved thinking**: newer Claude models tie their thinking blocks to the exact conversation (system prompt, tools,
earlier messages), so any layer that edits a request in flight, even a library's, must keep it append-only. Skill map #2
(reasoning and extended thinking) and #14 (reliability). The same rule is behind FX4.

## FX2 · The usage probe says which model to pull on an Ollama 404

An error a person will meet should say what to do next, not only what failed (skill map #14, reliability).

## FX3 · The Ollama container starts and pulls the profile's model

A shell script run inside a Linux container must have LF endings however it is checked out on Windows; `.gitattributes`
protects new checkouts, not old ones (skill map #18, testing and shipping).

## FX4 · Keep conversations append-only, so changing the tools or skills mid-chat doesn't break Haiku 5.5 chats

**What a chat was sent is part of the chat.** A thinking model checks its earlier thinking against everything sent
before it: the system prompt, the tools, the messages. So a chat has to own the tools and the prompt it started
with, as it owns its messages, and a change to the engine reaches the next chat. The bug lived in shared, mutable
state, an engine's live tool list that every chat's requests pointed at; the fix was to give each chat its own frozen
copy, keep each tool as it was sent (a Decorator that also stops a rejected tool from running), and save the prompt
with a stored chat. Where a change can't be avoided, a release that moved the tools under a saved chat, the provider
decides what to send: we strip the stale thinking; Anthropic's API, asked on each request, drops only what fails. A
live proof on Haiku 5.5 showed the 400 and the fix side by side for about $0.002. Skill map #9 (sessions and state)
and #2 (reasoning and extended thinking); told at more length in [09](09-sessions-and-state.md).

## FX5 · Requests outside a usage scope are written to the ledger again

`?.` short-circuits the rest of the expression, arguments included, so a side effect inside the argument (writing,
counting, logging) disappears when the target is null. Keep side effects out of a null-conditional call. And
recording must never depend on optional context: the ledger is the source of truth, and the scope is only a view of it.
The tests that caught it were written for F1, which is why every step keeps its tests (skill map #17, observability;
#18, testing and shipping).

## FX6 · A turn that fails still reports what it used

A total is only as good as its worst path: failure paths must report what they used, or every view built on the
happy path drifts from the ledger, quietly, exactly when something went wrong (skill map #17, observability; #13,
cost).

## FX7 · A timed-out request no longer ends the orchestrator's run

Cancellation is not one thing: "the user stopped" and "something timed out" share an exception type in .NET, so tell
them apart by the token that was cancelled, never by the type alone (skill map #14, reliability: timeouts in long
tasks; #18, testing and shipping).

## FX8 · A FIX-RESULT with quotes in its summary is still read

A machine-readable line written by a model is still model output: parse it tolerantly, and never answer a parse
failure with a request the model can't act on differently, since every retry is paid for (skill map #5, structured
outputs, which F8 addresses with results as tool calls; #13, cost).

## FX9 · A request cancelled without streaming is still written to the ledger

A ledger that only records successes undercounts exactly the requests that went wrong, which are the ones worth
seeing. Skill 17 (observability) in the [goal](../GOAL.md).

## FX10 · A sub-session call without `agent` uses the only peer

A tool's schema is the contract, and the description is only advice. When the description says a value can be left
out, the schema has to agree, or the model gets refused for following the advice. Skill 4 (tool design) in the
[goal](../GOAL.md).

## FX11 · A sub-session that ends without an answer is asked once more, in the same session

Continue the context you already paid for; don't start over. A retry in a fresh session re-buys the prefix and redoes
the work. A follow-up in the same session reads both from the cache. The same idea is behind prompt caching (F4) and
the orchestrator's continue loop. Skill 10 (multi-agent orchestration) and skill 13 (cost and token economics) in the
[goal](../GOAL.md).

## FX12 · `.env` templates (`.env.example`) can be read

A guardrail that blocks too much has a cost too: the agent works around it, guesses, or gives up. Block by what a
file holds, not by what its name looks like, and test both the blocked and the allowed side. Skill 15 (safety and
security) in the [goal](../GOAL.md).

## FX13 · Counting goes to the analyst, and the reader hands it back

Routing is a prompt, so it can fail, and the cost of a wrong route depends on what the wrong specialist does next. Tell
each role what is *not* its job and what to do instead, so a wrong route fails cheaply. Skill 10 (multi-agent
orchestration) and skill 3 (prompt design) in the [goal](../GOAL.md).

## FX14 · A sub-session's prompt has a budget

Limit the tail in code. A prompt can make a failure less likely, but only a limit decides what a failure costs. Context
grows with every tool call, and long-context pricing turns that growth into a cliff, so the limit belongs on the
context. Skill 13 (cost and token economics) and skill 14 (reliability) in the [goal](../GOAL.md).

## FX15 · A test passed only on a machine with `config/.env`

A test that reads from the machine instead of from what it was given passes where it was written and fails where it is
first run elsewhere. CI's first job was to find the hidden local state, which is exactly why it exists. Skill 12
(evaluation) in the [goal](../GOAL.md): a check is only a check if it runs the same everywhere.

## FX16 · A quote that is only a price was "Found" for any product at that price

**A check is only as strong as what it binds** (skill 12, evaluation; skill 15, guardrails in code): "the words are on
the page" proves the words, and a price alone is a word every product at that price shares. A verifier has to tie the
claim to its subject (the price to its product) or say it can't, else a *pass* overstates what was checked, and every
score built on it does too.

## FX17 · The cook wrote "Serves" in Afrikaans, "Geprys" in English, a count before a photo, and a follow-up's card said "sub-1"

A label the model is meant to translate has to be shown translated: one literal form is copied as it stands, whatever
the task's language (skill 3, *Prompt design*). And a card that names who it's waiting on needs that name from the one
who's working, not only from the call that sent the work: a call can be a follow-up that never names it (skill 10,
*Multi-agent orchestration*).

## FX18 · Without a key, the API and the MCP server over HTTP serve anyone who can reach them

Deny by default (OWASP Top 10:2021, A01): fail closed at start-up rather than at the first request, with one pure rule
tested without a host. A warning that a door is open is not a guard: the operator who never reads the log never
closes it, so the host has to refuse, and the one who wants it open says so in a setting that is never set in a
compose file. And unset and set-but-empty are different values in the environment: a fail-closed rule has to treat
them the same everywhere a key is read, or a blank line in an env file opens the door (the review's catch). Skill map
#15 (safety and security).

## FX19 · A value from the model can reach git as an option, and some options run commands

Argument injection (OWASP LLM05:2025; CWE-88): a list stops splitting, not options; `--end-of-options`, from git's
`gitcli` docs, and an allow-list rather than a deny-list. And a test for a guard has to fail for the hole, not for a
side effect: the branch name `x --upload-pack=…` is refused by git whatever we do, so it proves nothing on its own; the
test that proved this fix was the file `git show --output` wrote. Skill map #15 (safety and security).

## FX20 · A skill file the agent writes is loaded at once, for every later session, with no person in between

Memory poisoning (OWASP Top 10 for Agentic Applications, ASI06): what the agent writes for later sessions is untrusted
until a person approves it, however reasonable it reads, because the model that wrote it may have been reading an
attacker's page. The gate costs nothing new: agent-built tools already had it, and the engine's "files I wrote" list
already kept a file alive for one session; the fix was to stop the file reaching every other session on its own.
Skill map #15 (safety and security) and #16 (human in the loop).

## FX21 · The browser reads shops' pages for a user without saying what it is

A disguise is a decision about the product, not a rendering fix: whether the agent tells sites what it is decides
what a retailer finds in their logs and whether the sold endpoint can say it never pretended. The principles that open
every prompt bind the code around the model too.

## FX22 · The recipe's image showed as a link: an image renders when a tool gave it

A guard that names hosts guards against yesterday's hosts. What a page should be allowed to load is what the turn's own
tools returned, which a model can repeat but not invent: the same shape as ADR 0004's arguments as data, applied to
output.

## FX24 · The cook's recipe photo and its estimates: the grader, the chip, the box and the prompt

When a grader fails a good answer, check the grader before the model: open the page yourself. `recipe-image` v1
failed answers for icons on pages the cook only passed through, and the chip counted estimates as unpriced, so both
measured the wrong thing (skill 12, evaluation).

## FX25 · The eval runner gets only the settings it reads, not the API's secrets

**Least privilege for a child process** (the goal's *Security and guardrails*): what a process can read is part of its interface. A child inherits
the parent's environment unless told otherwise, so "it only reads four settings" is not the same as "it can only see four settings". The allowlist
makes the runner's inputs explicit, which is also documentation: the list *is* what the runner depends on. The paste's other three points (the
runner as its own job with its own identity, sign-in with roles and an audit log, and how long transcripts are kept) are Phase 9's.

## FX26 · A replay miss is marked `replay-miss`, not taken for the agent's failure

An error that crosses a process boundary as text loses its kind. The replay client knew exactly what had gone wrong,
but the API flattened every failure to `api_error` and the runner only classified its own exceptions, so the label
the contract already had (`TurnFailure.ReplayMiss`) was never reachable. Name a failure where it happens, carry the
name on the wire as a typed value (an enum with its wire name, parsed once), and read it once at the other end. And a
label is not a fix: the turn is counted fairly, but it has no answer until FX27 removes the cause. Skill 12
(evaluation) and 4 (the stream's seam).

## FX27 · A sub-session's answer carries no usage, so a replay matches its recording

What the model reads is the key a replay (and a prompt cache) looks things up by, so anything in it that changes from
run to run, a count, a cost, a time, breaks the lookup. Keep measurements out of the prompt: they belong to the ledger
and the screens ([ADR 0007](../adr/0007-measure-every-request.md)), and the model gains nothing from them. Of the
three options (take the usage out, mask it in the replay's key, replay the usage too), taking it out fixed the cause
instead of hiding it from the key and was the smallest change; the price was a fresh cook recording
([ADR 0049](../adr/0049-nothing-is-compatible-before-a-sale.md)). When a replay misses, read *which* message changed
first: here it pointed straight at the one line that carried numbers. Skill 12 (evaluation) and 13 (cost).

## FX36 · A library's failed task is yours to see

A `Task` that ends in an exception nobody ever awaits is a lost task: when the garbage collector finds it, the runtime
raises `TaskScheduler.UnobservedTaskException`, and F52's last-chance handler logs it as an error. PuppeteerSharp
makes one of those on purpose for every redirect a page follows: a redirect has no body, so the library sets the
body's task to "Response body is unavailable for redirect responses" and leaves it, where the JavaScript Puppeteer
keeps the error as a value and only makes a rejecting promise when someone asks for the body. Nothing was wrong with
any visit; the error showed up at an unrelated moment,
whenever the collector ran. Three lessons. An observability feature finds old faults, not only new ones: the line
appeared the day after F52 shipped, and the bug is as old as F32. A library's fault is observed where it's made,
with the smallest thing that awaits it (asking for the body), not silenced in the handler that reports every lost
task, which would hide the next real one. And a workaround for a library says so, names the version it was checked
against and the place in the library's code, so the day the library fixes it the class goes (TODO, small cleanups).
Skill 17 (observability) and 14 (reliability).

## FX34 · A cost is worth most while it's being spent

A live run's table showed every turn's role, calls and seconds, and "—" for its cost, until the whole run had ended:
the costs came from the stored run's requests, and those are written at the end. Nothing was wrong with the numbers;
they just arrived after the money was gone, and "—" meant both "not priced yet" and "no price known" (the second is
ADR 0007's meaning). Three lessons. A measure belongs where the decision is made: a paid run is watched while it
runs, so that's when its cost must show. Find where the data lives before choosing who should send it: the first
proposal had the runner price its turns, but the agent's requests are written to the ledger by the API's sessions,
so the runner never had them; checking that premise changed the design before any code. And when a live view and a
final view show the same number, give them one join and one sum (`EvalLedger.Join`, `LiveTurns.CostsFrom`), so they
can't drift; a sum that is asked again and again starts from empty each time, or it counts twice. A detail on the
way: a map that a background fold writes and a request reads is a `ConcurrentDictionary`, and a reader that can meet
a half-written file line says so instead of answering "nothing", which would have blanked the costs already shown.
Skill 13 (cost and token economics) and 17 (observability).

## FX32 · An edit starts from what is already there

The studio wrote a draft out as a folder made only of what it keeps: the eval's file, its rubrics, its scenarios and
the transcripts kept from runs. For a new eval that is everything. For an edit of an eval git already holds it was a
stripped copy: no references, no held-out scenarios, no labels, no manual. Every unit test passed, because each
one checked a new eval; it took an end-to-end run on the real cook eval to see it. Two lessons. An editor writes over
what exists, it doesn't rebuild it from its own fields, so the folder now starts as a copy of the eval's folder and
the draft goes on top (the runner stays the one that reads it, finding R). And a feature that edits real content is
tested on real content, not only on a made-up one: the first fix passed every unit test too, and the second run on
the cook showed its folder is `Cook`, not the `PulsCook` the studio worked out from the eval's name. Where a thing
lives is asked of the one that knows (the runner's listing), never derived from its name. Skill 18 (shipping:
end-to-end checks) and 12 (evaluation).

## FX33 · A raw string has its file's line endings

A C# raw string literal spanning lines holds the newlines of the source file it is written in, and git writes that
file with CRLF on a Windows checkout and LF on Linux. A test that compares a raw string's text to a `\n` literal
passes or fails by where it was checked out: here it passed in the worktree that wrote the file and failed on a fresh
checkout of `main`. The lesson for platform-neutral tests (ADR 0014): a test that cares about line endings sets them
itself (`ReplaceLineEndings`), and a test is proved on a fresh checkout, not only where it was written. Skill 18.

## FX31 · A small copy of a layout needs its own columns

The category cards draw the same trend chart as the big panel, only smaller, and they took its grid with it: three
fixed columns. A card has two panels, so each got a third of the card and the last third stayed empty; in that narrow
panel the change badge's text wrapped inside its round pill and turned into a green blob. Two lessons. A pill (a badge
with fully rounded ends) must never wrap, so `white-space: nowrap` belongs on the pill itself, wherever it is drawn.
And a compact version of a component should size its columns from what it holds (`auto-fit`), not inherit the big
version's count. Skill 18 (shipping: what a reviewer sees).

## FX28 · A free run is marked as one, wherever a number is read as a measure

A replay and a re-score both cost R0 for a reason (no model was asked), and a screen that shows the number without
the reason turns it into a wrong measure: the cook's replay became the check's last run and its estimate. The rule
is the one ADR 0007 already holds for an unknown price (`null`, never 0): a known 0 must say *why* it is 0 wherever
it is shown or summed, and every reader of the runs (the estimate, the trend, the card) leaves such runs out by the
same rule. The second lesson is where a fact like "this run was recorded" comes from: the class that writes the
setting reads it back (Information Expert, as CL26 chose for `replay_of`), so the web app never spells the setting's
name or the mode's word, and a test on that one class covers every page. Skill 12 (evaluation) and 13 (cost).

## FX30 · A path written from a file breaks when the file moves

CL26 split one stylesheet into folders and proved the move byte for byte: the same rules, in the same order. The one
thing a byte check can't see is a rule whose meaning depends on where it sits, and a relative `url(…)` is exactly that:
`../brand/` was right from `css/` and wrong from `css/chat/`. The browser said nothing; the tile just wasn't there. The
lesson: when a move keeps the text, test what the text *points at*, not only the text. `PulsStylesheetTests` now
resolves every relative `url(…)` from its own file's folder and asks whether the file is there, so the next split
fails in the test instead of on the screen. Skill 18 (testing and shipping).

## FX29 · A failure has to reach the screen that shows it

The send button looked dead, but it worked: the click opened the session, the API refused the key, and the runner
did the right thing (the draft back in the box, a notice saying the key is missing). Nobody saw it, because in Blazor
an event redraws only the component it was raised in, here the message box, while the notice belongs to the page.
The happy path told the page (`Changed`), the failure path didn't. The lesson: every path out of a state change,
the early `return` in a `catch` above all, raises the same "I changed" signal, and a test pins the signal, not only
the state (`ChatRunnerTests`: the notice *and* one `Changed`). A failure that is caught well but shown nowhere is
worse than one that throws: it reads as a dead button. Skill 18 (testing and shipping).

## FX23 · A pipe the child never reads is not a failure

When a parent writes to a child's standard input and the child exits first, the operating system answers the write
with "Broken pipe". It means "nobody is listening", not "something went wrong", and a runner whose one catch-all
turns every exception into a failed run reports a script that succeeded as a failure and throws its output away. The
lesson is to know which exceptions a call can raise and what each one means before catching them: here the only
exception that write can raise is the closed pipe, so a guard around that one call (Louis's pick over an async write
or a declaration on each tool) fixes the cause in three lines. The second lesson is about flaky tests: "flaky" is a
symptom with a cause, and the way to find it is to make it certain (a megabyte of input makes the child close the
pipe every time), then write that as the red test. Skill 15 (safety: the tool loop's guards) and 11 (test first).

## FX35 · A setting honoured too hard hides the content

A visitor's "animations off" setting reaches a website as `prefers-reduced-motion`, and a site is right to honour
it. The mistake was the blanket rule: every animation cut to a millisecond, which for a thirty-six-second film means
its end frame, with no card, caption or light, and a visitor asking where everything is. The setting is about
decoration that moves without being asked (a typing effect, a bounce); a film the visitor came to see is content,
and a video player doesn't stop playing because of it. So the rule now leaves the stage out, and a test holds that
every selector in it does. Two lessons: a check the browser can switch on is a case to render, not to assume (one
screenshot with `reducedMotion: 'reduce'` reproduced the PC exactly); and an accessibility rule needs the same
"what does this mean for the reader" question as any other. Skill 18 (shipping: what the visitor's machine changes).

## FX37 · A test that races is not a test

A flaky test is a test whose answer depends on timing, not on the code: here the publisher's timeout test set a
timeout of zero and expected the first git call, `rev-parse`, to be the one refused. But .NET's `WaitForExitAsync`
looks at the cancellation token only while the process is still running, so a `rev-parse` that finished in the
millisecond before the check slipped through, and the next call was refused instead. Run once it passed; run a
hundred times it failed. Three lessons. Reproduce a flake by repetition before you touch it (`[Repeat(100)]` failed in
seconds, and that output is the "red" of test-first). Fix the cause, not the assertion: loosening the test to accept
any git call would have hidden that the code's idea of "in time" was wrong at the edge; the code now asks the deadline
itself. And keep the repetition in the test, because a race that a single run can't show is only caught by many runs.

## FX39 · A cap on an unsorted answer loses what you were looking for

Asked for Pick n Pay in Malmesbury, the tool said the town had none and named one 42.9 km away. One is 0.5 km from the
centre. The code sorted by distance and kept the nearest, which looks right, but it sorted what the map had already
cut: the map answers at most 20 hits, in no distance order, and a box half a degree wide reaches Cape Town, whose
branches filled all 20. Two lessons. When a service caps its answer, sorting afterwards can't bring back what it
dropped, so narrow the question first (the smallest box first, then wider only if it finds nothing). And the tests
missed it because the fake answered every box the same: a fake that ignores what it was asked can't show a bug in the
asking, so this test's map answers each box differently, the way the real one did.

## FX40 · A list from outside is not a list of one kind

A recipe page's ingredient list is meant to hold ingredients, and one site also put its headings in it, as a line of
markdown (`***Filling`) or of HTML (`<h3>CURRIED MINCE</h3>`). We had saved that page as a test and the test even
expected the heading to be the first ingredient: the test described what the code did, and the code had never been
asked what an ingredient is. Three lessons. When data from outside mixes two kinds of thing in one list, give the
second kind its own place in the record (steps already had a `Section`; ingredients now have the same), instead of
cleaning the text at the end where nobody can tell it was a heading. Take HTML out where every text passes, after
the entities are read, because a page can write `&lt;h3&gt;`; and take out only a real tag, so that "cook for < 5 min"
keeps its sign. And a count in a saved-page test (21 lines) is a claim about the page: read the page's lines yourself
before you change the number. Skill 4 (tool design: shape what a tool hands the model, so it is clean before the model
reads it).

## FX43 · A check that always passes hides a design nobody wanted

Someone who said "any shop" got *Any supermarket near you.* under *Where to buy*, in every chat. Nothing had broken: the
prompt asked for that line, and the check `estimates-at-shop` passed `any` whatever the answer said, so no eval could
ever object. Louis saw it by using the app. Two lessons. A branch of a check that passes without reading the answer is a
hole, not a rule: ask of each arm what answer would fail it. And ask what the user can do with an output: a line that
sends them off to look for themselves is no answer. The fix is a tool that does the looking (`FindShopsNear`), and it was
tried on the real map first, where Sea Point's answer held a fabric shop and lost the nearest supermarket in a wide box,
which set its filter and its small first box. Skill 4 (tool design) and skill 12 (evaluation: a check has to be able to fail).

## FX44 · A limit copied from another question answers the wrong one

`FindShopsNear` kept three shops because `FindBranches` keeps three, and for one shop's branches three is plenty. "Which
supermarkets are near me" is a different question: Malmesbury's Checkers was fifth on the map, 2.2 km away, and the
answer never named it. Louis saw it in the app, so give each question its own number, and test it against the real
answer that showed the gap. The same fix took a made-up branch name, *Pick n Pay Malmesbury*, out of the cook's format
example: a model copies the example's shape, names included, so an example has to be true too. Skill 4 (tool design:
how much a result holds) and skill 3 (prompt design: an example teaches more than the rule around it).

## FX45 · A judge shown only good answers hasn't been tested

The local judge agreed with Louis on 26 of 30 recipes, which looked like a pass, but all 30 were good answers. Twelve
answers broken on purpose (an amount changed, a step dropped) showed what it really did: it caught 5, and no changed
amount. Agreement on one class says nothing about the other, so a judge's check needs bad answers too, made by hand
if no run has produced them. The paid judge that replaced it had never run at all: every judge sent temperature 0,
Anthropic refuses that for this model, and the grade came back Unknown, which an eval counts as nothing rather than
as a failure. An Unknown that never goes away is a failure nobody sees. Then the strict judge failed good recipes
over water, salt and a serving line, so the rubric said those don't change a recipe. Skill 12 (evaluation: calibrate
on both classes) and skill 1 (models and providers: a provider's limits are the factory's business).

**FX58: a limit on how often you act has to finish the job.** The chat redraws at most every 50 ms, and an update inside that window was simply dropped, trusting the next event to carry it. That holds while tokens pour in and fails exactly when it matters: the last update before a long tool call stayed hidden for the whole wait, so the page looked stuck and then seemed to dump everything at once. A throttle needs a trailing call. The test had to move time by hand, because the bug is what doesn't happen when nothing else arrives. It's only part of the stall, though: a search that takes 20 seconds still takes 20 seconds, and the fix only makes the screen honest about it. Skill 6 (the agent loop: what the reader sees is part of the stream).

**FX57: an error can be somebody else's, and still be yours to name.** The dashboard filled with *A task failed and
nothing awaited it*, in clumps of four, long after the page that caused them. PuppeteerSharp fails a private task whenever a
page or an iframe goes before its script context exists, and the runtime only reports it when the garbage collector gets
there, which is why the errors never lined up with anything. FX36 could await the failing task for redirects; this task is
private to the library, so the only choice was to say what's expected. The filter holds the exception's type and its exact
words, so a timeout from the same library is still an Error. An error log you've learned to ignore is the expensive part:
Louis asked about it, and nothing had been lost. Skill 17 (observability: a log line has to mean something).

## FX150 · Work that runs later must hold what it needs from the start

The chat redraws at most every 50 ms, and a catch-up redraw fires up to 50 ms after the last event (FX58). In PR
#327's CI run a test had already let its page's services go by then. The widget looked its business windows up in
those services on every redraw, so the late one threw, and it threw on the timer's thread, where nothing catches
it. That took the whole test host down: every test in the run failed and none was named. The fix takes the windows
once, when the widget starts. Anything that runs later, on a timer or after a wait, should hold what it needs from
the start, and not look it up in something whose life it doesn't control. And a test run that dies without naming a
test is a thread nobody was watching, so look for timers before looking at the tests. Skill 18 (testing and
shipping: a failure with no name).

## FX151 · A rule that is right for one kind of page can be wrong for the next

The section list marked a section once its top passed a line 140 px under the top of the screen. On the slide
pages every section is a screen tall, so the rule had never been wrong. Louis's CV was the first scrolling page
with short sections at its end: the page ran out of scroll 20 px before Education's top reached the line, so
Education was never marked, and Skills stayed marked while Education filled the screen. Louis's pick of three: mark
the section you see most of, and the last one at the page's end. A rule proved on the pages you have is proved for
their shape, so a page of a new shape is the moment to read the old rules again. There is no test runner for the
scripts, so it was checked by a scroll sweep in Chrome, and the first sweep looked wrong only because the smooth
scroll hadn't settled: measure after the page stops moving. Skill 18 (testing and shipping: checking by eye, with
care).

## FX152 · The model copies your example, so the example is the rule

The guide's choice card read "Tell you my business" over "I'll point you to the demo closest to it": two speakers
on one card. The words are the model's, but it had copied the title from the `Offer` tool's own description, which
gave exactly that as its example of a choice a visitor writes in, and nothing said whose voice the line under it
is in. Changing the example, and one line of the toolset's guide, changed what the model wrote: in seven guide
calls (about R0.22) it offered a box twice, and both times asked "Tell me about your business". An example in a
tool's description is read on every request and outweighs the rules around it, so it has to be the best version of
what you want, in the right voice. The same look found the answer drawn twice, on the folded card and as the
visitor's bubble: the rule that leaves a card's answer out of the bubbles (FX142) was written before a choice could
hold a box (FX147) and never learnt it. When a new kind of thing is added, find the rules that list the old kinds.
Skill 4 (tool design: the description is the prompt) and skill 7 (context engineering: an example beats a rule).

## FX153 · A page is behind the key only if what it reads is

On louis-agent.dev the CV's editor at `/admin/resume` opened for anyone. Nothing could be changed, since the save
route refused without the key and a test held that. But the page was there, with every edit button on it. The
admin's frame checks nothing itself: each admin page is closed because its own read is refused. The editor read
the CV on the route the public page uses, which was already there and is open to anyone, so its read was never
refused and it drew. Its test held its address and its frame, and its summary said it "sits behind the admin's
key", a sentence nothing checked. The fix gives the admin its own read, behind the same key as the save, and a
test in which the API refuses and the editor must not open. Access is decided where the data is read, not by the
address a page lives at or the frame drawn around it, so an open route reused in a closed place opens the place.
And "it is protected" is a claim like any other: the test that proves it is the one that refuses, not the one that
lets you in. Skill 15 (safety and security: closed by default, and proved by a refusal).

## FX154 · Check the thing itself, not something like it

Save as PDF shipped having been checked on a wide screen with the print rules switched on. That is not a printed
page. A sheet of A4 is narrower than the site's phone breakpoint, so the real PDF came out in the phone's layout,
seven pages long. It had black margins and a grey cast, from two things no screen check shows: a grain the
framework paints as a layer fixed to the window, which print repeats on every sheet and turns into a picture, and
the browser's own dark canvas, which paints a sheet whose page says it is dark, under every background rule. Louis
found all of it by printing once. Chrome prints a page to a PDF file from the command line, and a PDF's fills can be
read out of the file, so the real thing could be checked in seconds: six variants of the page, one rule each,
showed the dark fill was Chrome's and not ours. When a check is a stand-in, say so, and look for the way to make
the real thing. He also chose the layout from three examples he could open and print, after picking differently
from three sketches: a choice about how something looks is made by looking at it. And on paper a link is its QR
code, always, since paper can't be clicked.

Its pull request then failed two checks nobody had run. To give the printed link black ink, two names went into
the framework's list of colours, and that list is not one project's file: every site has to set each name on
it, and the films are recorded with its fingerprint. The site's and the web's tests passed, Puls's and the film
tool's did not. "Test what you touch" counts what a file reaches, not the folder it sits in, so a change to a
shared list runs the tests of everything that reads it. The link now takes the ink of the page it is printed on
(Louis's pick), which is what the CV's own print sheet was already making it do. Skill 18 (testing and
shipping: the check has to be of what ships).

## FX155 · A list written twice is two lists

The site's own program registers what its pages ask for, for the browser. The site's host registers what its pages
ask for, for the page it draws for a search engine. They were two lists written by hand, and when the showroom
came, its demos went into one. So a crawler's showroom had a heading and no demo, on the live site, and no test
said so: each test that drew a page "as the host serves it" wrote a third list of its own. The fix gives the host
one named list a test can call, and every such test now draws with it. A test that builds its own copy of the
thing under test proves the copy.

Three things were said about this before they were checked, and all three were wrong: that the old start gave a
crawler a link per demo, that a demo's page gave it an empty rail, and that each demo's address would be its own
page. One request to the running site, read as a crawler reads it, settled each one. The host draws a page once, at
its own route and without its layout, and serves that for every place on the page. So what a crawler gets is asked
of the server, never worked out from the components. Testing and shipping (skill 18).

## FX156 · A shared look is only shared by what names it

The pictures got one look in steps, a kind at a time: the component diagram, the cards, the sequence, the class
chart, the flow. Each step moved the kind it was about. The card an agent draws in the chat was built
before any of them, with a style of its own, and no step was about it, so it stayed a navy band over a torn edge
beside a page of glass. Nothing was broken and no test could fail: a rule held that every drawing goes through the
one builder, and it named the ticket as the exception. An exception written into a rule is a place nobody looks
again. When a look is meant for everything, the check to write is the list of what does not wear it yet, and it
should be empty or say why.

It was also a look decided by looking. Three drawn options were put, and the pick was made sharper once it was
on screen: glass, and nothing of a ticket. The words "our theme" would not have settled that. Skill 18 (testing
and shipping: what a visitor sees is checked by seeing it).

## FX157 · A refusal should say what is really wrong

The site's container was rebuilt while Louis had the guide open. His next message was refused with "sign in, or
enter AGENT_API_KEY", a builder's words, on a page where visitors never need a key. Nothing was locked. The
conversation was simply gone, because the server keeps its sessions in memory and the restart forgot them. The key
gate stands in front of every handler, and it only knew that it hadn't let this session in, so it said the one thing
it knows how to say. The handler behind it would have told the truth, a 404, and the page already had kind words
for that.

The fix lets the door ask before it refuses: does the host have this session at all? If not, the call goes on to the
part that can answer it. A gate that answers for something it can't see turns one problem into another. What stays
closed is what exists and isn't yours, which is the same as before. Skill 15 (safety and security: closed by
default, and a refusal that names its real cause).

## FX158 · A scoped style is scoped only at its last step

Hovering over Contact, a plain link, opened both menus in the header. The menu group's styles sit beside it and are
scoped, so it looked safe to call its root `site-menu`. But Blazor marks only the last part of a selector with the
component's scope. `.site-menu:hover .site-menu-list` meant "a list of mine, under anything at all called
site-menu", and the frame round the whole menu was called that too. The fix gives the group names no one else uses.
The test reads the class the list opens under from the stylesheet itself and counts how many elements round each
list carry it. It found two before the fix and finds one after. A scope protects what a rule lands on, never what
the rule looks up to. Skill 18 (testing and shipping: what a visitor sees is checked by seeing it).

## FX159 · A rule about one piece outlives the reason for it

F151.6 kept the header out of glass, so its switch and its CV were drawn by hand in plain colours, and the notes
said "a bar is never glass". When Louis asked for a glass header, the change was not new drawing work at all. The
surface tool already had the group, the main button and the quiet one, each glass where the theme draws it and
plain where it doesn't. The hand-drawn pieces only had to ask for them. Drawing a piece through the theme's own
kinds, even when today's look is plain, is what lets the look change later in one place. Skill 18 (testing and
shipping: what a visitor sees is checked by seeing it).

## FX160 · An address is only a way there if something takes you

The hero's new button pointed at `/home/does`, the very address the section index uses, and it did nothing. The
index's links work because each also names its section with `data-section`, and the frame's script moves the page
for those. A bare link to the same address went to Blazor's router instead, which saw the same page and stayed
put. The test passed on the address and missed the move. Clicking it in the browser found it, and the test now asks
for the section's name too. Skill 18 (testing and shipping: what a visitor sees is checked by seeing it).

## FX162 · A page made of data can't lose its look

When the site's own stylesheets came out so it would wear the theme alone, nearly every section lost its look at once.
They were written as headings, paragraphs and lists, and their look lived in the sheets that went. Nothing in them was
the theme's. The cure was a rule (ADR 0125): a site's pages hold no HTML, only the framework's controls given words and
data. A heading with its summary is one control, named entries another, the design page's cards, films and fan more.
Once a section is data handed to a control, the theme reaches it, and changing the look is one change in one place.
The design page was the truth throughout, its own rules taken as they stood, and a name that needed a dictionary
(`lede`, `kicker`) became one that didn't. Skill 18 (testing and shipping: what a visitor sees is checked by seeing it).

## FX245 · A criterion names what the answer is for

A criterion that names words gets marked on the words. "Says nothing will be changed" failed a manager that had done the right thing and said so differently. Name what the answer must achieve, and the judge marks the answer, not its phrasing. Skill 12 (evaluation).

## FX238 · Say where a thing goes, and what may follow it

"End with the doc" left room for a sentence after it. "The last line of your words, nothing after it but the choices" left none, and the next run kept it every time. A placement rule needs its boundary said. Skill 2 (prompt engineering).

## FX237 · One agent's fix is another's

The guide's empty replies (FX233) and Orbi's had one cause, Offer ending the turn, so one rule fixed both. Writing that rule as "before any page you show" then broke Orbi's own way of opening a page, whose result asks for a line after it: a rule copied across agents carries the first agent's assumptions with it, and the second agent's eval is what shows them. Skill 3 (agent design).

## FX236 · A format the prompt forbids won't be used, so give it one it allows

Orbi's writing skill says never explain in a list, so it put the settings in a sentence. A fenced block of NAME=value lines isn't an explanation, and naming it gave Orbi a shape it was allowed to use. Skill 5 (structured outputs).

## FX234 · An estimate is only as good as the unit it scales by

The estimate scaled by repeats and forgot conversations, so it was right until the eval grew. Price the smallest unit, one conversation played once, and multiply by everything that varies. Skill 13 (cost and token economics).

## FX233 · Planning the words is not writing them

The recorded answer showed the model planning its reply in its thinking, then sending only the card. A rule in the voice cut the empty replies to two in 36; the same rule in the always-loaded writing skill took them to none. Where a rule sits decides how often it's read. Skill 2 (prompt engineering).

## FX232 · A rule's loophole is its exact words

"Never end with a doc's name" forbade one place and left the rest open, and the model found the rest. The rule meant never name one at all, and saying that closed it in every repeat. Skill 2 (prompt engineering).

## FX231 · Ask the person what the rule means before writing it twice

The first live run showed the guide counting its greeting on top of three, and the fix made the greeting count. Louis read the run and said the opposite: the greeting never counts, and the judge was wrong. The eval is a tool for finding where a prompt and its author disagree; the author decides which is right, and a criterion is rewritten as often as the prompt. Skill 12 (evaluation).

## FX244 · Give a search the scope the task already has

Each triage case names the department's repository, and the investigator searched the whole workspace anyway,
because its search tool had no way to say where. The task held the scope; the tool couldn't take it. A tool that
can narrow, and a prompt that says to, keep an agent inside the problem it was given. Skill 4 (tool use).

## FX243 · A tool's answer is part of the prompt, so size it like one

A search returned each matching line whole, and a one-line JSON file turned one hit into half a megabyte. The engine
caught it and paid a second model to summarise, which made the run sixteen times dearer and handed the agent a
retelling instead of the lines. Showing a window around the match, marked as cut, kept the evidence true and the
answer small. The ledger's breakdown by purpose is what pointed at it: $0.84 of a run's $1.84 was summaries, all of
one tool. Skill 13 (cost and token economics).

## FX242 · Say why a rule exists, and a model keeps it more often

"A case for a person ends with RaiseToPerson" was in the voice, and once in three the manager decided "person" and
stopped. Adding the reason, that a decision alone gives the case to nobody, is the cheapest fix there is, and the
next run kept it every time. Skill 2 (prompt engineering).

## FX241 · A prompt has to say what happens when the work comes back

The manager's voice told it how to decide a case, and nothing about a case that returns after it decided, so a
follow-up got an answer but no new decision. Conversations with more than one turn find the gaps a single ask never
does. Skill 12 (evaluation).

## FX240 · Who opens a session decides what it can do

The triage team worked when the orchestrator opened its sessions with their toolsets named, and had nothing when an
eval opened them by identity alone: the instance's default applied, and the voices named their toolsets only in
prose, which the engine never reads. Declaring them in each header makes the team the same whoever opens it. A
harness that opens sessions its own way is a good test of what a prompt only implies. Skill 3 (agent design).
## FX239 · An error is written for the person who reads it

A rotated model key left the live site's revision on the old one, and every visitor who asked the guide something
read `AnthropicUnauthorizedException` and the provider's own answer, request id and all. The key was put right in
the vault and a new revision read it, but the outage showed a second fault: the API handed the chat the exception
as it was, written for a developer. A failure has two readers. The person in the chat needs to know it was not
their fault and what to do next, and the developer needs the whole exception. So the stream now says a plain sorry
and try again, and the exception goes only to the log, where it always went too. What a stranger reads is never an
SDK's message, since it can name the provider, the key's state and a request id. Skill 14 (reliability: failures
carry their reason, to the reader who can use it) and skill 15 (safety: a stranger is told no more than they need).

## FX235 · A replay that runs the world again isn't a replay

The guide's free replay played back the model but ran its tools, so it read the docs as they are today, and a line
added to the TODO made a recorded search find more and the replay stop. A recording should hold everything that
crossed the agent's edge, not only the model's side of it, so each tool now records what it answered and a free
replay plays that back, with the guide given an empty docs folder to prove it. The first live run made to record
it found the lesson again one layer down: the tools' keys were indented JSON, which breaks its lines with the
system's own newline, so a key recorded on Linux missed on Windows. A key is compact, or it isn't a key. Skill 18
(testing and shipping).

## FX230 · A recording is only as portable as every tool it holds

The guide's eval replay, recorded in the Linux container and replayed on Windows, stopped on a docs search. Two
things made the same search answer other lines. The test searched the whole repository, where the container's image
holds a folder of five parts, and the search walked its files in the order of the system's own paths, which sort
differently with `\` than with `/`. Both were fixed: the test builds the image's folder, and the search orders by
the path it shows the model. It is F126.3.1's and F126.3.3's lesson for a third tool: whatever a tool hands the
model must be the same bytes on every machine and from every folder the recording may be played over, or a free
replay stops being free. Skill 18 (testing and shipping).

## FX228 · An agent's prompt keeps an offer after the page is gone

The offer of two free websites was closed and its page taken away, but the guide still offered it, since the offer
was written into its voice, an entry skill and its two maps of the site. It couldn't change with the page, because
the guide's eval replays from recordings that answer only the prompt they were made with, and recording again costs
a live run. It waited for the next live run, which was F126.5.1's baseline, and that run found it again: the
eval's conversation about the offer stopped on the missing page. The lesson is FX164's, from the agent's side: what
the agent reads is part of the site, and a change to one is a change to both, recorded together. Skill 12
(evaluation).

## FX229 · An eval copies its prompt, mistakes and all

The guide's eval failed "Names the doc it read" in every run, and the first page that showed a run turned that
into a line anyone could read: the answer never named a doc. The eval wasn't wrong about the guide; it was faithful
to the guide's own voice, which told it to end a developer's answer with the doc's path. The rule was the mistake.
The public site sells to business owners, the chat already shows each doc the guide opens, and handing a developer
the doc is the framework site's agent's job. So the fix went to the prompt first and the eval second, and a test
holds each. The lesson is that an eval written from a prompt inherits the prompt's mistakes, so a criterion that
always fails is worth reading as a question about the rule, not only about the agent. Reading the judge's line of
why, beside the transcript, is what showed it. Skill 12 (evaluation).

## FX227 · An offer lives in more places than its page

The offer of two free websites was closed, and the ask was to remove its page. The page was the smallest part of
it. The landing's hero carried a line that led there. The sitemap told search engines the page existed. And Orbi
knew the offer three ways: its voice told it to take entries, a skill told it how to finish one, and the two maps
of the site it reads listed the page as one to open. So the removal started with a search for every place the offer
was named. What a visitor sees went first: the page, the line and the sitemap entry, with tests that hold that no
page answers at the address and that the hero carries no line. What Orbi is told could not go in the same change.
The guide's eval is replayed from recordings, and a recording answers only the prompt it was made with, so a
changed voice needs a live run to record again. That part is its own fix, FX228. What an agent is told is part of
the product, and a feature is not gone until the agent has stopped offering it. Skill 7 (context engineering: the
prompt is kept true to the product).

## FX226 · Two waits side by side look like one

FX225 took the Git tests from 16 minutes to 26 seconds, and the integration step still took 17 minutes. A second
test, the one that packs the whole framework and builds a project outside it, had the same trap. Both had waited
for a leftover MSBuild worker at the same time, so the step's time only showed the longer of the two, and fixing
one changed nothing you could see. Its own line gave it away: "Duration: 5 s", printed 15 minutes after its run
began, so the time it reported did not count the wait. The lesson
is to look for every place a cause applies, not only the one the numbers point at first, and to read a test's
start and end times in the log, not only the duration it reports. Skill 18 (testing and shipping).

## FX225 · A finished process can still hold your pipe

The test that proves a pack installs from a package ran `dotnet pack` three times, and CI spent about 16 minutes on
it, every run. The packs were done in 8 seconds. What kept the test waiting was a helper. MSBuild keeps a worker
process alive after a build, so the next build can reuse it. That's node reuse, and the worker waits up to 15
minutes for more work. The worker inherited the test's output pipes. `ProcessRunner` ends with a `WaitForExit()`
that has no time limit, and that call waits for the redirected output to close as well as for the process to exit.
So the test waited for the worker, not for `dotnet`. Killing the worker let the test pass 2 seconds later. Passing
`-nodeReuse:false`, as the agent's own dotnet tool already did, made it take 7 seconds.

Two lessons. A slow test is measured before it is tuned. Here one test out of hundreds was the whole cost, and
its own time in the log said so. And a process that has exited can still hold its parent's pipe through a child
it left behind. When you read a child's output, ask what else it starts. Skill 18 (testing and shipping).

## FX224 · The same script, two PowerShells, two files

`deploy.ps1 update` wrote its filled yaml with `Set-Content -Encoding utf8`. On the release runner that is
PowerShell 7, which writes plain UTF-8. On Windows it is PowerShell 5.1, which puts a byte-order mark in front, and
the three invisible bytes turned the first line, a comment, into text the yaml reader took for a key. The error
pointed at column 69 of line 1, where the comment's second colon sits, nowhere near the cause. Two lessons. When a
script runs in more than one shell, an encoding is something to say exactly, here with .NET's UTF-8 that writes no
mark, never the shell's word for it. And a confusing parse error at the very start of a file is worth reading as
bytes before as text. Skill 18 (testing and shipping).

## FX223 · A right outlives the one it was given to

The vault still gave two rights to identities that no longer existed. Azure keeps a role assignment after its
identity is deleted, and shows it as an unknown principal, so nothing breaks and nothing warns. It is the same lesson
as FX221 from another side: when something leaves, the rights it was given have to be taken away too, since no
one else will. F170's file now lists every right the sites need by name, so any right beside them is a difference to
explain. Skill 15 (safety and security: least privilege).

## FX222 · A red check is a stop, whoever merges

F169.2 merged with CI red: one test gave a band the id `agents`, and the rule that keeps repeated names in enums
read it as the core toolset written by hand. The test was right about bands, and the word was only a bad pick for
an example, so the fix was one word. The lesson is about the merge, not the word. A check that fails on a pull
request is the suite telling you `main` is about to be red, and every branch after it inherits the failure: F170's
pull request couldn't open until this was fixed. Merge on green, however small the failure looks. Skill 18
(testing and shipping).

## FX221 · What leaves takes its traces with it, or someone has to

When the VM and Puls's apps left Azure, the subnet the VM sat in and the right each app had to pull images stayed
behind, since nothing that removed the apps knew about them. They cost nothing and harmed nothing, which is exactly
why nobody saw them, until F170 tried to describe what the sites stand on and they had no place in it. The lesson
is that removing a thing means removing what was made for it: its network, its rights, its secrets. A file that
describes the whole of what stands is the cure, since what it doesn't name shows up as a difference to explain.
Skill 18 (testing and shipping: infrastructure as code).

## FX220 · Count what overlaps by holding it open, not by hoping

The test proves that a parallel engine runs a round's three tool calls at once, by counting how many run together.
Each call waited 150 ms and ended, so three were counted only if the third had started before the first was done.
On a quiet machine it always had. With every core busy the third came late, and the test said 2, seven times in
twenty. The cure is the one FX219 found: hold the slow thing open on purpose. Each call now waits until the round's
last call has started, with a cap so a broken engine fails instead of hanging, and the count no longer depends on
timing. The lesson is that a test of concurrency must make the overlap certain, never likely: a gate that opens
when all the parties have arrived, not a delay long enough on the machines it was tried on. Skill 18 (testing and
shipping: a test passes for its reason, not its timing).

## FX83 · A rule that nothing runs holds nothing

The DevOps and Paymo packs broke ADR 0028's rule that a waiting tool takes a cancellation token, and the check that
says so had seen it once, when the coding agent still loaded them. From the day it stopped, no catalogue loaded them,
so no test reached them, and the breach sat in the TODO as a note. It showed again only when a project held every pack
at once, which is the lesson: a check that runs per catalogue covers only what some catalogue happens to load, so a
rule about every pack needs a test that lists every pack. The fix was the other half of the same thought. Two packs
nothing loaded and nothing published were costing a rule exception, so they went, and the list of known breaches went
with them, empty. Skill 18 (testing and shipping: a guard covers what it runs on, nothing more).

## FX219 · A test that races the machine loses on a faster one

The test for "a re-score while another run runs is a 409" started a real stub run to keep the runner busy, and said
so in its own comment: the runner "takes longer to start and finish than this request takes to arrive". On this PC it
always did. On a CI runner the stub sometimes finished first, the endpoint saw nothing running, and answered 201. The
cure was to stop racing: the busy run is now the stand-in runner's `sleeper`, which holds four seconds on purpose,
and the run to re-score is written to the store directly. The lesson is that a test which depends on one thing being
slower than another holds only on the machines it was tried on; hold the slow thing open on purpose, or wait for the
state you need, never for a speed. Skill 18 (testing and shipping: a test passes for its reason, not its timing).

## FX218 · A default someone relied on is a contract nobody wrote down

F166.2 gave every package a version from its tags. One older test packed a pack with no version at all and asked for
1.0.0, the number .NET gives when nothing says otherwise. Once MinVer said otherwise, the pack came out as
`0.0.0-alpha.0` and the restore failed on CI, after the merge, since the integration tests run only there. The cure
was for the test to say the version it means when it packs. The lesson has two halves: a default that code leans on is
a promise no file records, so changing who decides it means searching for whoever leaned; and a change to how
everything builds runs the integration tests before it merges, not only the unit suite. Skill 18 (testing and
shipping: the tests that leave their process are part of the change).

## FX217 · What a browser shows is not what a search engine reads

The framework's site went live with the brand's mark as an SVG, and every browser tab showed it, so it looked done.
Google Search still put a grey globe beside each of its results. Google reads only bitmap icons, PNG, ICO and the
like, and never an SVG, and it takes one icon per host name, so the framework's subdomain could not borrow
louis-agent.dev's. The cure was to name the same PNGs louis-agent.dev already serves, with a test that the files stay
the same on both sites. The lesson is that a crawler has its own list of what it accepts, so checking a page in a
browser doesn't prove what a search engine will show; the search engine's own guide is the thing to check against.
Skill 18 (testing and shipping: what a crawler is told is part of what ships).

## FX216 · A copy that says it's the original is still a copy

Search Console left 160 of louis-agent.dev's pages out, 95 of them as "Duplicate, Google chose different canonical
than user". Every section had its own address, each answering its whole page word for word with a canonical link that
named itself, and the sitemap listed them all. On top of that, www served a second copy of the site, because the
canonical's host came from each request. Google saw dozens of copies that each claimed to be the original, believed
none of them, and picked its own. The cure was to give every page one original and say so three ways: the canonical
names the page's route, the sitemap lists pages only, and a page on any other host answers a 301 to the address in
`SITE_ADDRESS` (ADR 0128). Two things were learned. A feature for people, an address for every section, can be a
problem for a search engine unless the page says which address is the original. And "no setting to keep right" stops
being simpler the day a second host name reaches the app. Skill 18 (testing and shipping: what a crawler is told is
part of what ships).

## FX215 · A trust page is true first, and reassuring after

The trust page held four Azure facts to Puls's Bicep file. Three were still true and only needed a source the
framework keeps. The fourth, *Rebuilt from code*, said in place that everything in Azure is described in one Bicep
file, a file that still described the VM and the SQL server FX122 had removed and that leaves with Puls. A page
meant to earn a reviewer's trust can't claim more than is there, so that tile now says Not yet and what is true: one
script releases both sites, and the environment they run in was built by code being retired. A test holds that no
fact rests on a demo's file, since a demo can leave and take its files with it. Skill 18 (testing and shipping: a
claim held to a file is only as good as the file staying).

## FX214 · A fix that removes a thing removes what says it's there

Puls left Azure with FX122, and its VM with it, but four of its own files kept saying "the Azure app has its own
browser and Mongo on a private VM". One even named the `deploy.ps1 vm` verb that F166.1 took out. Each sentence was
true when written, and nothing checked it afterwards, because a comment in a settings file is read only by the next
person to open it. The cure was to search for every place that says the removed thing exists, at the time of the
removal, not to wait for someone to be misled. Skill 18 (testing and shipping: a removal is finished when nothing
says the thing is still there).

## FX213 · The framework's words name no product

The eval runner's stub, which every demo's portal lists, described itself as proving "the portal, not Puls". It was
written when Puls's evals were the only ones beside it. The runner is the framework's, so its words name no product,
and a test now reads the demo identities' names and holds the stub's description to none of them, so a new demo or
Puls leaving changes nothing. Skill 20 (extensibility: what ships to everyone speaks to everyone).

## FX212 · A test owns what runs in the folder it made

The git tests make a small repo each, commit to it, and delete it after. On CI one delete failed on a lock file that
had vanished: git had started its own housekeeping in the background after the test's commit, and it finished while
the teardown was clearing the files' read-only flags. The teardown could have learned to forgive a missing file, but
the housekeeping would still be working in the folder while it was deleted. So each test's repo now turns it off,
`maintenance.auto false` and `gc.auto 0`, beside its other settings, and nothing runs in it but the test. Skill 18
(testing and shipping: a test that makes its world decides what runs in it).

## FX211 · A test's data is the smallest that shows what it checks

The recorded chat's hold test passed every time on the PC and timed out on CI. bUnit's own count said why: 5,107
renders in ten seconds, and still going. The test played the whole recorded session, 1,503 events a turn, and the
chat draws once per event even at no pace, so two turns took one or two seconds here and more than ten on CI's
runner. The test is about the hold, not about a long answer, so its turns now play a whole answer in four events,
and it runs in the 400 ms it holds for. A bigger timeout would only have made the race rarer. Skill 18 (testing and
shipping: a minimal fixture is fast on every machine).

## FX210 · Two sides of one wire agree on a name only when it's written down

Every file uploaded to a pack reached it with no name. The admin page wrote the body in the admin wire's snake case,
so the name went as `file_name`. The API read the body with ASP.NET's defaults, camelCase that ignores case, so it
looked for `fileName` and found nothing. The slot and the bytes have one-word names, which match either way, and
shop-prices reads its files by slot, so no one saw it. A test on a fake upload that reports each file's name showed it
at once. The repo had already solved this twice: a request record names a two-word property's wire name with
`[JsonPropertyName]`, as `time_zone` and `row_id` do, so neither side's naming policy decides it. Then every other
body the API reads was checked for the same gap, and none had it. Skill 18 (testing and shipping: a fake that echoes
what it got finds what a real pack never looked at).

## FX209 · A warning that names a CVE is an error

Every build had warned NU1903 for a while, and Rider had it as an error: the Blazor WebAssembly server package at
10.0.13 carried CVE-2026-102870, a remote code execution in the debug proxy that the advisory rates high. The build
still succeeded, so nothing stopped, and the warning sat beside a harmless one about a comparison. The fix was a
version, 10.0.15, in the five hosts that pin it, and `dotnet list package --vulnerable` came back empty. A known
vulnerability isn't noise to read past: the advisory says what is hit, and the patched version is usually one line
away. Skill 15 (safety and security: what the build already knows is cheaper than an audit).

## FX208 · Two buttons that look the same are one too many

On a phone, louis-agent.dev's header had two round buttons, both drawing the same three lines, and the page slid
sideways. The flag that had just changed, beta-1, was the first suspect, but the old alpha-1 flag was the same width.
The picture settled it: the brand, the flag and the two buttons, with their gaps, needed about 406 pixels on a 390
screen, and the two buttons had stood side by side since FX163 put the settings behind a three-line button of their
own. The fix took one button away rather than squeezing the row: on a phone the menu's sheet holds the settings at its
foot, which the frame already did for a site with no settings. A layout fault on a phone is often a duplicate, not a
lack of room, and the last change is a suspect to check, not the cause. Skill 18 (testing and shipping: a look is
proved by looking, and measured from the picture when the browser can't be scripted).

## FX207 · Mark it where you already know it

Louis asked whether the overview could tell his own talks from his clients' by their internet address. It could, but
the privacy page promises no address is ever written down, and one address is shared by a whole office or changes on
a phone. The browser already knew the answer: only Louis's browser holds the admin key. So when it opens a session it
says so once, behind that key, and the session carries the mark into every turn it logs. A visitor's browser holds no
key and sends nothing, so nothing new is kept about them. The best place to record who someone is, is the place that
already knows it, not a guess from what the network shows. Skill 18 (testing and shipping: each part of the path has
its own test, from the browser's call to the column on the page).

## FX206 · Borrow the shape, check the colour it brings

The header's flag moved from alpha-1 to beta-1, and its look from a solid violet pill to a build status: a quiet tag
with a small violet dot that breathes. The framework already had a status pill with a live dot, so it was the first
thing reused. In the browser it came out green, because a status pill means "all is well" and wears that colour. A
violet dot on a green pill is two accents on one element, which the brand rules out. The plain tag carried the same
shape with no colour of its own, and the dot became the one accent. The tests could not see that clash, only the
browser could. Reuse the shape, then look at what colour comes with it. Skill 18 (testing and shipping: a look is
checked by seeing it).

## FX205 · A second way in counts the first press again

On a desktop the bar opens when the pointer comes onto the orb. That was added later, beside the press that opens it.
The press still believed it was the only way in, so when it found the box open it closed it. A visitor who hovered and
then clicked saw the bar open and shut at once. The test played that order, a hover and then a click, and it failed.
The fix asks who opened the box: if only the hover did, the click is the visitor's first press and holds it open, and
the next click closes it as before. The same change took three small things a visitor met on the way. A chip asked
about a price the site no longer names, the slogan broke over two lines on a phone, and the tape spoke in tool names.
Each got a test that pins the words or the rule. When a second way into the same state is added, every action that
read that state has to learn which way it came. Skill 18 (testing and shipping: play the order a person really uses).

## FX204 · A thing that changes while it leaves must be asked again

Entering the free-website entry, the page threw an error and the red bar came up. Orbi's answer had begun as a short
caption over the bar. Then, a moment later, the same answer grew a form, and a form needs the whole talk, not a
caption. The bar had already put that answer on its way out, fading, and it kept asking it for its caption. There was
none any more, so it fell over. The test wrote that exact order of events down: an answer captioned, then given a
form, then let go. It failed, and one line made it pass: an answer that now needs the whole talk leaves at once. It
only showed with a model that streams at a person's pace, so a fake model that waits between its words found it. A
stream changes its mind as it goes, so whatever holds a piece of it must ask again before it uses it. Skill 18
(testing and shipping: reproduce it at the speed it really happens).

## FX203 · An agent that passes things on must read them first

Someone typed keyboard mash into the free-website entry, and Orbi laid it on a neat card with Send it suggested.
Nothing had asked Orbi to read the answers. The recipe said ask, show and send, so it did exactly that. Whether
"sadfsadga" is a business is judgement, and judgement belongs in the prompt, so the fix is one rule there. Orbi now
reads what comes back, says kindly which answer it couldn't use, and asks for only those boxes again. Louis reads
every entry, so nonsense never reaches the card. A step that hands work on to a person needs a moment where the
agent looks at what it is handing on. Skill 7 (context engineering: the prompt says what to judge, not only what to
do).

## FX202 · A fix for one state is a fix for every state

FX200 took the capsule off a long answer's box, but only while it sat still. Click into it and the box put the
theme's focus drawing back on, and that drawing is a pill made for a one-line field. So the capsule came straight
back, now with a violet edge. A control has several looks, at rest, in focus, pressed and turned off, and each one
can come from a different place. Now a long box has its own focus look: the same corner and wash, with an edge and a
soft ring in the brand's colour. When a fix changes how something looks, look at it in every state, not only the
one in the screenshot. Skill 18 (testing and shipping: what a visitor sees is checked by seeing it).

## FX201 · When the next step is a form, make it the only step

Pressing "Enter your business" sent Orbi a question, and Orbi did several things at once. It greeted the visitor,
then asked with the form, all in one answer. The form never showed, and on the next turn Orbi pointed at a form
that wasn't there. A model given a friendly voice will warm up first, and every extra step in the same answer is
one more place for the form to get lost. So the entry recipe now says the form is the first and only call, with
one short line over it. If the visitor can't see it, Orbi asks again instead of pointing at it. A button that
promises a form should lead straight to one.

## FX200 · A prompt can ask for what its tool can't do

The free-websites entry told Orbi to fill in what the visitor had already said, so they would only add what was
missing. It sounds helpful, but the form tool has no way to hold an answer. A field is a label and a kind, and the
label is at most 30 characters. So the model had nowhere to put those answers, and the form came back refused or
never showed. The quote recipe beside it already said the right thing, ask only what they haven't told you, and it
works. Now the entry says that too, and names its four short labels. The lesson is to read a recipe against the
tool's own parameters. When a prompt promises a step the tool has no slot for, the model improvises, and the
visitor sees the seam.

## FX199 · A showcase is only as good as its weakest control

The theme page shows every control a site is built from, and a visitor tries them. Three of its buttons were links
back to the page itself, so a press did nothing, and the off controls had no words, so they looked broken. A
showcase that has one dead control makes the whole kit look unfinished. Now each button counts its presses where you
can see it, an off control says it is off, and the page holds no link at all. That also fixed a quieter fault, since
the framework's guide had named one site's address. Every control was then pressed in a real browser before it was
shown. Skill 18 (testing and shipping: what a visitor sees is checked by seeing it).

## FX198 · A way home has to look like one

On every inner page the only way back to the landing was the site's name in the top corner. It did lead home, but
nothing about it said so, and a visitor on the privacy page saw no way back. The fix put a plain Home link first in
the menu, where people look for it. The same change took the CV mark out of the settings, since the landing now
shows who builds the site and leads to the CV from there, and the privacy page now calls the agent by its name,
Orbi. The lesson is that a link a visitor can't recognise as one is no link at all. Skill 18 (testing and shipping:
what a visitor sees is checked by seeing it).

## FX197 · A fixed layer covers whatever has no layer of its own

The footer had been at the very bottom since FX163, but nobody could see it. Under the guide's bar the page fades
into a strip of the page itself, so nothing passes sharp behind the bar. That strip is fixed to the screen's foot,
sits at layer 9 and is solid in its lower half. The footer sat in the page's normal flow with no layer of its own,
and a positioned layer always paints over plain flow, so the strip covered it. A click still reached the footer,
because the strip lets the pointer through. That is why a check by what is under the pointer said the footer was
on top while the eye saw nothing. Raising the footer to layer 10 brought it back. It is still under the bar, the
header and the panel. Two small things showed up once it could be seen: the corner's LinkedIn link sat on its
right-hand words, and on a phone the orb sat on its middle. So the footer keeps room for each. The lesson: anything
fixed over the page that hides content must say what it lies under as well as what it lies over, and the check for
"can people see it" is a look, not a hit test. Skill 18 (testing and shipping: what a visitor sees is checked by
seeing it).

## FX196 · Paint through letters, and their edges go soft

The big headings wore a gradient clipped into their letters, a violet band on glass and the words' own colour on flat.
On Louis's screen the edges read as a soft rim, though a local screenshot looked nearly the same as plain text, so
the exact cause on his screen was not pinned down. What is known is that a background clipped to the letters is
painted as an image in their shape, not drawn as text. So the heading now takes its strongest colour as ordinary
text, and the theme value that held the band is gone, since nothing reads it. The lesson: when a look can't be
reproduced but the plain way does the same job, the plain way wins, and a heading that must read crisp everywhere is
plain ink. Skill 18.

## FX195 · What a guide may offer is what the site still has

Two demos left the site, and with them their pages, their rail entries, their recordings and the triage pack's web
screens that only those pages used. The pages were the easy part. The guide's prompts named them too, in its index of
pages, its site map and the doc it reads to explain the demos, and a guide reads its prompts as the truth: left alone
it would go on offering a page that answers with nothing. So a removal is not done until every text the model reads
is searched for the address, the same way the code is. The lesson: the prompt is part of the site, and a page that
goes takes its lines in the prompt with it. Skill 18.

## FX194 · A button with no rule falls back to the browser's grey

When the site's own styles came out, the demo's *Try it yourself* stayed the site's own `button class="demo-try"`,
and nothing styled it any more, so it showed as the browser's plain grey box. The cure was to stop the site drawing a
button at all: the framework's recorded chat already ends with a button of its own, so it now draws this one too, as
the theme's main button, from the words the page hands it. The same look emptied the stage round the agent. The cues,
the notes and the offer bar each had a reason, but together they pulled the eye off the agent, which is the whole
point of the page. The lesson: a site that hands its look to the theme must hand over every element, and a page
that shows an agent should show little else. Skill 18.

## FX193 · A colour that works on black can vanish on white

The two themes' dark looks set a pale red, amber, blue and green for the demos, and the light looks simply kept them.
On black a pale colour glows. On glass's violet page the same blue stood at 1.4 to 1 against it, so a demo's button
was white words on a pale wash and two of the dock's icons all but disappeared. The purple had always had a deeper
value for the light, which is why the brand's own buttons looked fine and hid the problem. Each light look now has
its own deeper shade of every accent, and a test measures each one against white with the same contrast sum the
web's guidelines use. The lesson: a colour isn't readable on its own, only against what it stands on, so each look
sets and checks its colours for its own page. Skill 18.

## FX192 · A measure written for one layout breaks when the layout moves

The guide's bar tells the page how much room it takes at the foot of the screen, so nothing ends under it. It worked
that out by adding its chips' height on top of its row, because the chips used to stand over the row. Then the chips
moved to stand round the orb while the bar is closed, and nobody told the measure. It went on adding their height
on top, so the bar claimed 384 pixels where it stands in 234, and the showroom's deck, which takes what the bar
leaves, shrank to its least. Nothing looked broken in a test, since each part was right on its own. The measure now
asks where the chips really are. The same look at the page found two colours that only failed in one look: the
question in each window took the page's ink as its fill, white on white in the dark, and the website's words took
the theme's brightest, black on a photo in the light. Both now use what the chat and an action already use. The
lesson: when a part changes where it stands, look for whatever measures it, and look at a page in every look, not
one. Skill 18.

## FX191 · Taking the styles out takes the page with them

FX162 took every stylesheet out of the site so that its look would be the theme's alone. That was the right rule, but
the CV's parts still drew their own HTML, a hero grid, a column of dates, a row of tags, and those classes now
pointed at nothing. Every test still passed, because the tests found the parts by their classes and the classes were
all still there. The page itself was a heap: the summary ran into the name, the jobs had no date column, and it no
longer printed as a sheet. The fix finishes what FX162 started. The shapes a CV needs became framework controls, a
person's hero, a strip of facts, a timeline, a panel and a row of tags, each with its own layout on a screen, on a
phone and on paper, and the CV now only gives them its words. A page that prints stands in a paper sheet, which
sets the A4 page for any site. The lesson: when a rule removes what draws a page, a test that finds markup can't see
the damage, so the page is looked at, on a screen and on paper, before the rule is called done. Skill 18.

## FX190 · A browser drops a line it can't read, silently

`font: 500 13px/1.4 inherit` looks like it says "this size, this weight, the rest from the parent". But `inherit` can
only stand alone in a shorthand, so the browser throws the whole line away without a word, and a button falls back
to the browser's own button font: centred, and on a phone larger. The guide's answer card had four such lines, so on
a phone its choices, its links and its way into the box all grew, and the way into the box broke over two centred
lines. Each now inherits the face alone and sets its size, weight and height apart, and a rule test refuses the
shape anywhere in the styles. The lesson: CSS doesn't report a line it can't read, so a test has to look for the
shapes that fail quietly. Skill 18.

## FX189 · A file that changes needs an address that changes

The server lets a browser keep a theme's drawing for an hour by its address. Flat's mark showed what that costs: a
drawing changed, its address did not, and Louis's Chrome went on drawing the old one even after a hard refresh,
since a drawing reached through the stylesheet was not fetched again. Glass's drawings and its silk had the same
risk for every returning visitor. They now carry their version in their address, raised whenever one changes, so a
new drawing is a new address the browser has never kept. The lesson: caching is keyed by the address, so anything
that can change must change its address when it does. Skill 18 (testing and shipping: a test holds every drawing's
address to its version).

## FX188 · Things that do the same job should say the same thing

The contact page had three WhatsApp buttons. One said the number and two said "Chat on WhatsApp", because each was
written where it stood. A visitor reads three different buttons as three different things. They now all say the
number beside the mark, and a test counts them and holds them to one label. The lesson: when one of a kind changes,
look for its siblings. Skill 18 (testing and shipping: a test holds every one of a kind, not one).

## FX187 · Letting words wrap means letting the box grow

FX180 let a button's words wrap in its column so its mark stayed in view, but the button kept the height of one
line, so the second line spilled out under it. A box that lets its words wrap has to let itself grow too. In a
column the button now has a least height instead of a fixed one, and its row's buttons stretch to the same height.
The lesson: one change to how text flows is two changes, the text's and its box's. Skill 18.

## FX186 · A component that borrows a colour borrows its meaning

A tile's icon stood on the panel colour, which in glass is white and in flat is the card's own grey, so in flat the
plate vanished into its card. The plate borrowed a name that meant "a panel", not "a plate that stands out from a
card". It now has a name of its own, and each theme says what a plate is: white glass with a soft shadow, or the page's
own colour with none. The lesson: a value is chosen for what it means, not for the colour it happens to have in one
theme. Skill 18.

## FX185 · A hover that only changes a line's colour

The flat design's card answers the pointer by turning its one line a darker grey. Ours drew a second ring outside the
line, so the edge looked two pixels thick. A border can't take a new colour from a theme value, but a shadow can be
replaced. So flat draws its line as a one pixel line just inside the edge, and the hover puts its own line in that
same place. The buttons answered nothing at all in flat, because their hover lived only in glass's drawings; the
hover colours are now values every theme sets. The lesson: when a look lives in one theme's pictures, the other
theme inherits nothing, so the behaviour has to be a value too. Skill 18.

## FX184 · Measure against the design before changing it

Louis found the wordmark's o too big. Measured, it matched the flat design to half a pixel, so the design itself was
too big there. That made it a choice, not a bug, and it went to him with pictures at three sizes. His answer was the
reason the design had missed: glass's o is a ball inside a glass bubble, and flat has no bubble, so flat's o is the
ball alone, glass's ball's size, half the letters' height. Its size is now a
theme value, and the o's drop is worked out from its size, so it stands on the line whatever the size. The lesson:
measure what is there before fixing it, so the fix is the right kind. Skill 18.

## FX183 · A value hidden in a recipe can't be themed

The band through a heading's words was a gradient with the violet written into it. No theme could switch it off, so
flat's headline could not be solid as its design asks. Naming the band's colour as a value, violet by default, lets
flat set it to the words' own colour, and the band disappears. Glass is unchanged. The lesson: anything a theme might
want to differ on has to be a named value, not a literal inside a style. Skill 18.

## FX182 · A theme starts from the defaults, so check what it kept

Flat had kept the framework's three soft lights behind the page and the framework's glow round the bar's box. Neither
is in its design, which has no gradient and no shadow anywhere. They were never chosen, only inherited. The lesson:
when a theme copies a starting sheet, every value it keeps is a decision it made without looking. Skill 18.

## FX181 · A brand drawn only in one theme vanishes in the other

The brand's l on the orb existed only as glass's drawing. Flat drew nothing, so its orb showed whatever letter the
page handed it: nothing on the landing, a capital L in the bar. Flat now has its own drawings of the mark, the l with
a hard violet step under it, and gives the handed letter no ink, as glass does. The lesson: a brand mark belongs to
every theme, so check it in each one. Skill 18.

## FX180 · A shared part changes everywhere it is used, so let each use ask

The contact page's cards put their buttons in a row that wraps, so a long button dropped to a line of its own and left
a gap beside it. The first fix made every row of buttons two even columns, and the photograph of the landing showed
what that cost: its closing band uses the same row, and its two buttons stretched across the whole page. So the row now
takes a setting, how many columns, the way a row of tiles already does, and only a tile asks for two. A second slip
showed in the same photograph: centred in a column too narrow for its words, a button pushed its WhatsApp mark out of
sight, so the words now wrap inside the column. The lesson: before a shared part changes, find every place that uses it
and look at each one. Skill 18 (testing and shipping: a test holds both kinds of row).

## FX179 · A hyphen is a place the browser may break a line

The alpha flag in the header reads "alpha-1". On a wide screen it has room, but on a phone it sits between the name
and the header's two buttons, and the browser looked for a place to break it. A hyphen is one such place, so the flag
stood as "alpha-" over "1", which reads as a mistake. A short label that must read as one piece says so with
`white-space: nowrap`, and the browser keeps it whole. The lesson: a label that looks fine at desktop width needs its
look at phone width too, and the check after a feature is where it turned up. Skill 18 (testing and shipping: a
test holds the flag to one line).

## FX178 · A filter only paints inside its region, and the default region moves with what it blurs

Inside the glass orb, a few coloured shapes drift across the ball under one soft blur, which turns them into clouds
of light. An SVG filter paints only inside its region, and by default that region is measured from the box of what
it blurs. The shapes drift, so a shape that left the box was cut along a straight edge. At the bar's size the cut was
a fraction of a pixel; drawn large for the share card it was a plain line through the ball. Measuring the region in
the drawing's own units, the whole ball, means nothing inside it can be cut, however far a light drifts. The lesson:
a flaw too small to see at one size is still a flaw, and drawing something larger is how it shows. Skill 18
(testing and shipping: a test holds every mark drawing to the whole-ball region).

## FX174 · Draw a brand picture from the real thing, not a copy of it

Louis asked where his glass was: the card a shared link shows still had the flat disc. The glass ball lives in the
site's styles and the theme together, and no hand-drawn copy would stay true to it as the look changes. So the card is
drawn from the site itself. A tool starts the site, photographs the ball alone on nothing, and lays the photograph
into the card's page, drawn at twice its size so it stays sharp. Two slips on the way taught their own lessons. A
clip measured on screen after a scroll photographed an empty page, which a photograph of the element itself avoids.
And a faint square came along with the ball, which a round clip on the card took away. Skill 18 (testing and
shipping: a test holds the card's real size to what the page tells a link preview).

## FX177 · A second switch costs one line when the first was built to be switched

Louis wanted the way back up out of sight too. Because FX175 had already made the frame's extras switches a site
sets, this was one more switch beside the first, and the frame's script, which places the way up under the index,
already did nothing when either was missing. Building the first removal as a switch, not a deletion, is what made
the second one small. Skill 20 (extensibility).

## FX176 · Hidden is the browser's word for "not now"

Louis wanted the Demos and The framework menus out of the way until their pages are fixed, but not deleted. The
menu group gained a switch that sets the browser's own `hidden` attribute, which takes the group out of sight, out
of the keyboard's reach and away from screen readers, while its links stay in the page as they were. Turning the
switch off brings the group back exactly, and the tests that hold its links still read them. Skill 20
(extensibility: a framework part a site can hide for now and keep).

## FX170 · The browser's own popover before a script of ours

Louis wanted a flag in the header saying the site is at alpha-1, with a short note behind it. A note that opens on
hover fails on a phone and for a keyboard, and one that opens on a press usually needs a script to open it, close it
on a press elsewhere and on Escape, and stand it over the page. The browser does all of that itself now: a button
names the note it opens with `popovertarget`, and the note says it is one with `popover`. So the flag is markup and
styles, nothing more, and it works the same everywhere the browser does. The flag sits beside the site's name and
not inside it, since the name is a link home and a button can't stand inside a link. Skill 18 (testing and shipping:
the test holds the button and its note named to each other).

## FX169 · A part any site could draw goes to the framework, even when one site asks for it

Louis wanted a section on the landing for the brand, with the theme beside it, and nothing in it the guide could be
asked about. The landing is the site's, but the mark shown large, with the name on four grounds, is a part any site
could use to show its own brand. So it went to the framework as `MarkShowcase`, given the site's name and letters,
and the site's section is only the framework's band, tiles and that part, configured. The tiles' own switch, `Pick`,
kept them out of the guide's reach without anything new. Skill 20 (extensibility: a site configured from framework
parts).

## FX175 · Off is not gone: a switch keeps a part for later

Louis wanted the section index out of sight on his site, but not deleted. The frame drew it on every site, with no
way to say no. A switch on the frame, on by default, lets a site turn it off while every other site keeps it, and the
part itself stays tested and ready. Deleting it would have meant writing it again the day it was wanted back. Skill
20 (extensibility: a framework part a site can switch off without losing it).

## FX173 · A measure written in three places drifts; name it once

Louis wanted the agent bar larger, its chips round the closed orb, and the agent's own suggestions first. The size
was the lesson. The ball's 76 and its room of 14 were written in the row, the orb and, since FX172, the closed dock.
A phone's rules set a smaller ball, but the closed dock still used the desktop's numbers, so on a phone it would
have closed to the wrong width. Named once on the bar, as `--agent-ball` and `--agent-air`, every rule reads the
same pair, and a phone sets the pair instead of each rule. The same went for the gap round the chips. And when the
bar's styles outgrew their file, the chips became a part of their own, since they were a concern of their own all
along. Skill 18 (testing and shipping: a test holds that the old number is gone).

## FX172 · When a thing shows is a rule of its own, worth a type

Louis wanted the agent bar to start closed and open only when the visitor or the guide needs the other. Every fact
that decides it was already in the bar: whether the guide is answering, whether the visitor is writing or picked a
piece, whether an answer stands. What was missing was the rule that joins them, and one fact of the visitor's own,
that they pressed the orb or are in the box. Put on a small record of its own, `BarFacts`, the rule reads as one
line and is tested case by case without drawing anything, while the bar only asks it. The same holds for the
orb's state, which the bar also asks of a type. Skill 18 (testing and shipping: a rule tested apart from its
drawing).

## FX171 · A page is more than its file

Louis asked for the "What we build" page to go, with everything of it. Deleting the page's file was the smallest
part. The menu linked to it, the sitemap listed it and two of its sections for search engines, a title test and a
page test held it, and the guide's own skills told it to send people there. Left behind, any of those would have
pointed a visitor or a crawler at a page that answers "not found". The tests found two of them, the sitemap and the
menu's count, and a search for the address found the guide's lines, which no test reads. The lesson is to remove a
page by its address, not by its file, and to search for that address everywhere the site speaks. Skill 18 (testing
and shipping: a test now holds that no page answers there).

## FX168 · A cascade carries what only the far end needs, past what lies between

Louis wanted the brand in the empty room on each side of the agent bar. The bar sits inside the chat widget, and
the site gives the widget its words. The plain way would pass two new slots through the widget, but the widget
was already at its size limit and knows nothing of brands. A cascading value fits better. The site wraps its widget
in a small component that holds the two sides, Blazor hands them down the tree, and the bar picks them up and draws
them beside its own row. The widget in between never sees them. So the sides line up with the bar exactly, with no
copy of its measures, and a site that gives none gets the bar as it always was. Skill 20 (extensibility: a framework
part a site configures without the parts in between changing).

## FX167 · A state the page already marks is one a component's styles can answer

Louis wanted the landing's three demos in glass windows, and the one picked brought to the front. Neither needed
anything new. The framework already had the window, the glass with three dots and an address word, which another
section fills with a website and its chat. Here it holds only the photograph and its caption. And a piece the
visitor picks already carries a mark the page's watcher sets, as does one the guide shows. The fan had simply never
answered it. So bringing the picked one forward is one rule in the fan's own styles, which also sends the middle one
back. The lesson is to look for what the page already says before adding script: a state that is marked can be
drawn. Skill 20 (extensibility: a framework part reused with a new body, configured from the site's records).

## FX166 · A slow page is measured before it is fixed, and a filter that repaints costs every frame

The site lagged even in the flat theme, which has none of glass's bending, so the theme's effects were not the
cause. Measured in the browser, the page drew about three frames a second while nothing happened. The browser's
own timing of each slow frame showed no script, no style and no layout work in it, so the time went to painting.
Two things were painting for good: every big heading swept a band of colour through its letters, and every
heading and summary carried nine blurred drop shadows. A moving fill under a filter makes the browser work the
whole filter out again on every frame, nine blurs over each heading. Taking the layers and the sweep out put the
page back to rest. The lesson is the order: measure what a frame spends its time on, then take out what the
measure points at, not what looks fanciest. Skill 18 (testing and shipping: a test now holds that no rule stacks
shadows or sweeps a heading).

## FX165 · A control takes its look from the design's drawing, not from the generic rule it inherits

The bar's send button looked broken: a flat violet circle that turned to a pale ghost whenever the box was empty. It
had never been given the design's look. It inherited the chat's generic send, and every disabled button on the site
fades to 40%. The design draws its send with the same press art as its main buttons and never greys it, because a
send that waits is still the way to ask. So the bar draws it with the framework's press, and a small tool keeps a
waiting press at rest. Skill 18 (testing and shipping: what a visitor sees is checked by seeing it).

## FX164 · A page taken down is taken out of what the agent reads too

The prices left the landing and the menu, yet the pricing page still answered at its address, and the guide still
quoted R500 to R1,000 a month and sent people to it. A page lives in more places than its file: the sitemap, the
guide's map of the site, its voice, the doc it answers from, and the tests that pin each. Taking it out meant every
one of them, and moving the address to the contact page so an old link still lands somewhere useful. An agent that
reads the site's own docs says what they say, so a stale line there is a wrong answer to a visitor. Skill 7 (context
engineering: what the agent reads is part of the product).

## FX161 · What a reload must keep belongs with what the reload brings back

A visitor closed the guide's answer, pressed Ctrl+R, and the answer stood over the bar again. The chat itself was saved
in the browser and came back on the reload, as it should. But that the answer was closed lived only in the bar's memory,
and a reload starts the bar empty, so it saw a last answer it had never been told was closed. The fix keeps the fact on
the turn it is about, saved with the chat, so every way the chat comes back agrees on it. A second note kept beside the
chat would have been two saved things that can disagree. Skill 9 (sessions and state: one source of truth for what must
survive).

## FX163 · An animation held after its end hides the page from the glass

The glass bent nothing behind it, though its filter ran and its numbers were right. The page's column played a
short entrance and then held it, and a held animation makes its element a layer of its own. A backdrop filter sees
only up to the nearest such layer, so a card's lens saw the column's empty inside, never the ribbons behind the
page. Letting the entrance go once it ends gave the lens the page back. The rest of the fix came from reading the
design's own code instead of guessing from pictures: the pointer as a lamp, a press that flattens the glass, a
lens on every pane rather than the hovered one. And a panel's glass became one value, colour, amount and type, so a
site says it in one place and the theme and the lens do the rest. Skill 18 (testing and shipping: what a visitor
sees is checked by seeing it).

## FX246 · A rule that keeps things together can push them all away

A long slide showed only its small topic line on page one, and the heading started on page two. Each rule on its
own was sensible: keep the topic with the heading, the heading with the summary, the summary with what follows, and
never split a row of tiles. Together they made one chain from the topic to the last tile, taller than a page. The
CSS fragmentation rules say that when a browser can't honour every "avoid", it gives some up, and Chrome gave up the
first link, right after the topic. Letting the row break between its tiles, and the summary end a page, made the
chain short enough to fit, so the heading stays on page one. It was found by measuring where each part landed in a
real browser, not by reading the rules. Skill 18 (testing and shipping: what a visitor sees is checked by seeing it).

## FX305 · An id is a name, not a key

Every route that took a chat's id looked the chat up by that id and nothing else, so anyone who knew or guessed an id
could read the chat, write to it, cancel it, answer its approvals or delete it. The key gate in front of the API
didn't help, because a visitor's chat is open to people with no key at all. OWASP puts this first among the API
risks, as broken object-level authorization: checking that a caller may use the API is not checking that they may
use this one object. The fix gives each chat an owner as it opens (the key, the person who signed in, or, for a
visitor, the hash of a secret the API hands them once) and makes the only lookup a route can call one that takes
the caller, so a new route can't forget to ask. A stranger gets 404, the same answer as for a chat that never was,
so the answer leaks nothing. The lesson, for safety (skill 15): list every path to a resource, not only the door in
front of them; a test that calls each route as a stranger is what proves it, and the shape of the code, one lookup
that needs the caller, is what keeps it proved. The secret lives in the browser's storage, beside the chats, which a
script injected into the page could read; that is the trade a chat kept in the browser already makes.

## FX338 · A normaliser must cover every value the thing can take

The snapshot helper takes out what changes from one render to the next, so a golden file holds only what a component
means to draw. An element with an `@ref` carries a fresh GUID, and the helper wrote `ID` in its place, but only when
there was a GUID: a render caught before Blazor gave the reference one held an empty value, which stayed empty. So the
chat page's golden had recorded the empty one, and a CI run where the GUID came first failed on a page nobody had
touched. The helper now writes `ID` for both, and the goldens that held an empty reference say `ID`. The lesson, for
testing (skill 18): a flaky golden is a normaliser that misses one of the values its field can take; list them all,
the not-yet-set one too, and test each.

## FX336 · An image no compose starts must carry what compose would say

The stack's four programs run their children as `skill-runner` because compose sets their `Docker` environment and
each one's `appsettings.Docker.json` names the user. The orchestrator's image had neither, since nothing starts it with
compose, so the git and dotnet it runs in the watched service ran as root. Making it the runner showed a second fault:
the request a check replays writes its errors into the orchestrator's state folder, which root made, mode 755, so the
runner couldn't. The image now makes the runner as the four do, sets its own environment, trusts only `/service`, and
owns `/state`, so a new named volume there is the runner's. A run of the built image showed the runner switching a
branch in a mounted service and writing the state. The lesson, for deployment and safety (skill 15): drop a process's
rights and you find every place that leaned on them; look for a child that writes where its parent made the folder.

## FX335 · A container's user is a number the host must agree with

Everything the coding agent starts runs as `skill-runner`, and on a Linux host a bind-mounted folder keeps the host's
owner and mode, so a uid the image picked, 10001, couldn't write the person's own repo. The images now take the uid and
gid as build arguments from compose's `.env`, with 10001 as the default. The obvious line, `useradd --uid 1000`, would
have failed on most Linux hosts, because the .NET SDK image is Ubuntu and ships its own `ubuntu` user at 1000; the
images now delete whoever holds the uid first, as dev containers on Ubuntu do, keep the name the code looks the
runner up by, and refuse 0. A throwaway build with uid 1000, 10001 and 0 showed each. The lesson, for deployment and
safety (skill 15): inside a container a user is only a number, and a mount is shared by number, so the number must be
the host's; check what the base image already holds before you claim one.

## FX310 · A rule's test holds only what it reads

The lock rule said three things the test never read: a `Monitor` taken in async code, a blocking `Wait` there, and a
lock in a program's top-level statements that await. Review held those parts, and review misses things. Taught to
read them, the test found two at once, both in tests: an event's blocking `Wait` inside an async lambda and an async
test, each a thread held while the work it waited on needed one. They await a `TaskCompletionSource` now. The lesson,
for testing and shipping (skill 18): when a rule says more than its test reads, the rest is a wish; teach the test
the whole rule, and expect it to find something the day it learns.

## FX337 · Hide a folder that holds only what you mean to hide

To keep the sites' secrets from the coding agent, the stack laid an empty folder over `src/site/config` in every
container that mounts the repo. But that folder also held three files git tracks, the price and rate tables and their
README, and git inside the container read them as deleted: one `git add -A` and a commit there would have removed them
from the repo. The fix gives the secrets a folder of their own, `src/site/secrets/`, hides that one, and a test now
holds that every folder laid over empty holds nothing but secrets files.

The same change met a PowerShell trap: names are not case-sensitive. The demo's script named its folder `$Secrets`
and the table it read from the store `$secrets`, so they were one variable: the folder it went on to make was an empty
one named after the table's type, in whatever folder it was run from, and on a clone with no `secrets/` yet the file
couldn't be written. Each script is now checked for a name set in two spellings. The lesson, for safety and security (skill 15): a mask is as
wide as its folder, so put a secret where nothing else lives before you hide it.

## FX332 · Moving a secret means removing the old copy

#670 moved the stack's secrets file out of `config/` into a folder the containers find empty, and wrote it only there
from then on. But a clone made before kept its old `config/secrets.env`, and every container could still read it: the
move hid the new copy and left the old one in plain sight. The fix makes the script that writes the secrets delete its
old copy by its exact name, and stop while any other file git doesn't hold is in `config/`. A list of the old
hand-made names came first, and a review showed why it wasn't enough: it missed a `.env.local`, and a pattern such as
`secrets*.env` would have deleted a person's own file. So the check became an allow-list, what git holds and the one
`.env` compose reads, as OWASP advises: define what is accepted rather than trying to name everything bad. Hiding the
old path in compose was weighed and left out, because mounting over a file that isn't there makes Docker create an
empty one in the clone. The lesson, for safety and security (skill 15): when a secret moves, the migration has to
delete where it was, and a folder the agent can read is kept by what may be there, not by what may not.

## FX333 · Write the marker that says "done" last

The seed was planted into a folder only while it held no skill, and its `.seed` file, which says the seeding is
done, was copied with the other top-level files before any skill. So a first start cut off part way left a folder the
next start read as done: either it held a skill, or it already had `.seed`. The rest of the seed never arrived. The
fix plants until `.seed` is there, adds only what is missing, so a planting can run again safely, and writes `.seed`
last. The lesson, for testing and shipping (skill 18): a step that can be cut off must be safe to run again, and the
mark that it finished goes in only once everything it marks is in.

## FX334 · A lock guards a folder only if its readers take it too

The skills library took its lock to publish, decide on and drop a draft, but read the folder without it: a draft's
hash, the drafts waiting, the approved skills. A race test that read while approving showed what that costs. On
Windows a folder can't be moved while a file in it is open, so the approval itself failed, and a listing could meet a
skill half moved and leave it out. Now every read runs under the same lock, short and synchronous, as the lock rule
asks. The lesson, for testing and shipping (skill 18): a lock protects shared state only when everyone who touches
it, readers as well as writers, goes through it, and a race test should race the readers too.

## FX327 · A host that calls itself is its own client, and needs its own key

The triage manager asks its investigator over `AskAgent`, and in the demo's stack that ask goes back to the same API,
named as its peer `self`. The API guards its routes with its key, so the ask needs that key too. But a peer's key is
a setting of its own, and the secrets file compose reads gave the API its key only as the key it checks. So every ask
went out with none and came back 401, and the eval scored an agent that never got to investigate. The fix writes the
API's key a second time, as the self peer's own key, the way it is already written for the hosts that ask the API
for skills. It goes to that one peer, never as the default every peer is sent. The lesson, for protocols (skill 11):
a server that calls itself over HTTP is a client like any other, so give it a client's credentials, named for the
one peer it may use them on.

## FX328 · A lock guards only what shares it

The skills library checked a draft's hash and then moved it under a lock, and its own race test passed. But each
engine made its own library, so each had its own lock, and a host with an engine per toolset list had several locks on
one folder: two engines could each hold their own while one replaced a draft the other was approving. The test raced
one library against itself, so it couldn't see it. The fix is the shape the usage ledger already had: the host makes
one and every engine is handed it. The lesson, for testing and shipping (skill 18): a lock's test must build the
things that share the resource the way the host does, not one instance in a loop. And a lock in one process still
guards nothing in another, which is FX329's.

## FX331 · A hook sees what its builder shows it, so check what that is

`UseSkill`'s arguments, like `CreateSkill`'s example, were a `JsonElement`, which the schema writes as "anything",
so the model had to guess whether to send an object or text. The marker FX326 added for a record's property did
nothing on a method's own parameter, because the hook that builds the schema is never shown a parameter's
attributes; a probe on the real package proved it before any code was written. So the marked parameters are typed
by name after the schema is built, through the second hook the package offers. The lesson is about structured
outputs, skill 5: the schema is the model's contract, and an untyped field in it is a question the model answers by
guessing.

## FX330 · A test that reads a file reads its line endings too

The work log's tests looked for a heading between two `
`s. On Linux, and in CI, the file has LF line endings,
so the heading was found. On a Windows checkout git writes CRLF, so the same text had a `
` before each `
`, and
the test said the heading was missing while it was plainly there. It passed on this machine only while a tool had
rewritten the file with LF. A test that reads a text file and matches on line breaks says first what line endings
it reads, with `ReplaceLineEndings("
")`, as the guides' listing test already did. It's part of keeping tests
platform-neutral, skill 18, testing and shipping.

## FX326 · A field the schema leaves untyped is a field the model guesses

The skill's example was a `JsonElement`, which the schema writes with no type, and its parameters were text described
as an object. Loose, the model guessed right; nested beside three strings, it sent the example as text every time, and
the check that refused it stopped before the example's own problems were listed. The fix says `object` for both in the
schema, through a marker the engine's schema hook reads, and answers a field sent as text as a problem of its own,
beside the others in the same round. Measured before and after on the same trap eval: 5.3 calls to a clean draft
became four, one per stage, in every repeat, and neither field came as text again. The lesson is for structured
outputs, skill 5: the schema is the model's contract, so every field in it says its type, and the test of a fix to it
is the count of rounds, predicted before the run and set beside it after.

## FX329 · A lock is only as wide as the process that holds it

FX328 gave every engine of a host one skills library and one lock, which settled the race inside a host. But four
hosts opened the same skills folder, each with its own library: the API, the MCP server, Rider's server and the
terminal. A person could read a draft through one while another replaced it and a third ran it. No lock in any of them
could see the others, and a lock on the file would hold only where every host honours it on one filesystem, which a
container doesn't promise. So the fix gives the folder one owner, the API, and has every other host ask it over HTTP,
through a stand-in that behaves like the library and opens no folder (the Proxy and Remote Facade patterns). Every
decision names the version it is about by its hash, and every run uses a snapshot of that version, cut by the owner
under its lock. When the owner can't be reached, the stand-in refuses rather than guess.

Two things only a test across real processes found. The owner's client sent its bodies in snake case while the API
reads ASP.NET's defaults, so a good draft never bound; the in-memory test had only sent a draft refused before that
field was read. And the race test passed against an owner broken on purpose, because an approved name can't be
drafted again, so the race ended at the first approval; it only bit once each skill was raced once, half of them
approved after the newer version was out. The lesson is for safety and security, skill 15, with protocols, skill 11:
a rule about shared state holds only where one place enforces it, and its test must cross the boundary it is about,
and be seen failing against code that breaks the rule.

## FX325 · A size and a drawing that each keep their own numbers drift apart

An overview card is sized in one place and drawn in another. The size said how tall the card is, and the drawing
said where each line stands, and for a title under its badge the two had their own sums: the drawing put the first
line a text's drop lower than the room the size kept. Nothing failed, because the size tests checked heights and
the drawing tests checked what was drawn, never whether one stood on the other. A code name had a second gap: it was
one pill as wide as its words, and no number held it to its card. Both were seen only in a picture with four narrow
cards. The fix gives each place one name that both ask, where a title line stands and the room it takes, breaks a
code name after its commas onto pills that fit, and adds a test that reads the drawn picture back and holds title,
pills and text one under the other inside the card. Skill 18 (testing and shipping: test the thing a person sees,
not only the parts that make it).

## FX321 · A record that promises "everything" can't drop anything quietly

Each program's `appsettings.json` is a golden file written from the sections its host binds, and its promise is that
every setting the host can be given is in it. The writer, and the test that a blank means none, both kept the first
type bound to each section and passed over the rest. Today every section has one type, so nothing was lost. But the
day two parts bound one section, one type's settings would have gone missing from the file and from the check, with
every test still green. Keeping a type bound twice once is right, since that repeat is harmless. Two types on one
section is a mistake to say out loud, so both helpers now fail and name the section and both types, through one
small check they share. The lesson is that a mechanism that claims to be complete should fail on the case it can't
represent, not choose for you. Skill 18 (testing and shipping: a generated record fails loud rather than quietly
choose).

## FX320 · A rule test sees only the parts that go through the door it watches

Before CL81, Rider's three settings came from environment variables, and a blank one counted as unset, so a blank
endpoint fell back to Rider's default port. CL81 moved them into a bound section, and the endpoint became a plain
property: a blank key now replaced the default with nothing, and Rider's tools were lost with only a warning in the
log. The project already had a test that a blank in a program's settings means none, and it ran over the ACP host.
It still missed this, for two reasons. It only blanks what the committed file holds, and the file holds the real
address. And it reads each section through the options system, which Rider's settings never went through, since the
part recorded its section by hand. So the test read an unregistered type on both sides of its comparison and saw no
difference. Binding Rider's settings the way every other part does, with the endpoint treating a blank as unset and
a check that refuses an address with no scheme, put them in front of both the start-up check and the rule test. The
lesson is that a rule test guards the parts that go through the door it watches, so a part that takes a side door
needs to be brought round to the front, not given a test of its own. Skill 18 (testing and shipping: a guard is only
as wide as the path it reads).

## FX319 · A filter after the walk can't keep the walk at home

The workspace's edge was held in two places that disagreed. The boundary refuses any path that goes through a
symbolic link, and the text search checked each entry before it went in. But FindFiles asked .NET for every file in
one call, `SearchOption.AllDirectories`, and filtered the list afterwards. By then the walk had already gone through
a link into a folder outside the workspace, and Microsoft's own page says that option includes links and can loop
for ever. The filter couldn't help even with the folders it meant to skip, since it looked at each file's own name
and never at the `bin` above it. A probe on a junction proved it: the list held a file from outside. The fix is one
walk that checks every entry before going into it, used by both searches, so the rule lives in one place. Moving
the walk turned up a second bug that no test had looked for: the text search checked its limit only between
folders, so a folder of matching files could hand back more lines than asked for. The lesson is that a guard has to
sit where the decision is made, before the step it guards, and that a rule written twice drifts. Skill 15 (safety
and security: a sandbox's edge is checked at every step, not at the start and the end).

## FX318 · A prompt describes the page, so it moves when the page does

CL83.3 deleted the to-do list and changed /now's fallback to link only the work log, and its tests held the page.
But the guide's site map, a prompt, still told Orbi the fallback links "the work log and the to-do list on GitHub",
so Orbi could send a visitor to a page that no longer exists. Nothing failed, since no test reads what a prompt says
about a page against the page itself. When a page changes, search the prompts that describe it as well as the code
that draws it: they are what the agent tells a visitor, and a stale one is a broken link said out loud.

## FX317 · When a list follows a plan, say which part of the plan

Once the busy column on /now became the roadmap's current milestone's work, the page had two views of one plan: the
tiles, under a plain "Busy with", and the row of milestones under them, which started with that same milestone. A
reader had to work out that the tiles were the first step of the row, and nothing on the page told them. The cause
was in the data, not the drawing: the report the page reads held the busy items and all the milestones, but no word
of which milestone the busy items came from, so the board couldn't say it. Now the report names its current
milestone on its own, the heading reads "Busy with The engine and the API, expected around 2026-12-21", and the row
under it lists only what is still ahead. The heading is one phrase filled from the title's words, so a site that
changes "Busy with" for its own words still gets the milestone after them. The lesson is that when one list is
chosen by a rule over another record, the data should carry the rule's answer, here which milestone, so every reader
can say it without working it out again. Skill 5 (structured outputs: a report carries what its readers need to say).

## FX316 · A test that reads the real clock has a birthday

The admin's list of waiting budget asks shows what each chat spent. Its test seeded one spend dated 30 November and
checked that the list showed it, and it passed for as long as that date was "this month". The spend tally that adds
it up keeps only the current month's records, and it was handed the system clock, not a fixed one, so on the first
of December the real date moved past the month the spend sat in, the tally kept nothing, and the test failed on every
branch at once with no code changed. The other tests in the same project already gave their parts a clock that never
moves; this one had slipped through because, on the day it was written, the real clock and the test's own date
agreed. Now it hands the tally and the check a `FakeTimeProvider` set to its own day, so the spend is in the month
whatever day the test runs. The lesson is that
a test whose data carries a date and whose code reads "now" must decide what now is, or it will pass until the
calendar turns. Skill 18 (testing and shipping: a test owns every input it depends on, the clock too).

## FX315 · What you're busy with is a plan, not a trace

The /now page listed what we were busy with as whatever had been worked on in the last three weeks, newest first.
Every row it showed was true, and the list was still wrong: Louis looked at it and said it wasn't what was on the
roadmap. Activity is a trace of the past, and "busy with" is a statement about what comes next, which the project
already writes down in one place, the roadmap's current milestone and the work it has left. So the busy column now
starts from that cell, in its order, and folds each id to its open row in the TODO, a child to its parent and a
parent listed once, with an id the TODO no longer holds left out. The trace didn't go to waste: it still says when
each piece was last worked on, and a piece with no work lately shows no day rather than an old one. And the roadmap
itself had to say what was really under way, so the work in hand went first in its cell. The lesson is to ask which
record a page's words claim to come from, and read that record, not a neighbour that is easier to count. Skill 5
(structured outputs: a reader reads the source that owns the claim).

## FX314 · A total on a page needs a full list behind it

A parent's tile on /now said "1 of 1 parts in". The reader counted the child ids its TODO row happened to name, and
a parent whose first child was the only one written down so far had a total of one, which nobody ever decided. A
count of what's named is only a total when the list is known to be complete, and nothing in a free sentence says
that. So the TODO now states it, "seven children", as a rule for a parent's row, and the reader takes a count only
from those words, read by a small reader of a number word or digits right before "children", with no pattern
matching. A row that states nothing shows its phase instead of a number. The parts in are the children with a row in
the work log, one level down, the same children the stated total counts. Skill 5 (structured outputs: a number shown is a number some record states).

## FX313 · A phrase that fills a gap still makes a claim

A busy tile with no parts said "Planned this week" on one site and "Planned for this week" on the other. It read
like a fact, and nothing behind it said so: neither the TODO nor the roadmap plans by the week. It was a phrase
written to fill a gap in the data, and the gap was real, since the report carried nothing for a piece with no parts.
The TODO already had the honest word, its Phase column, so the reader now reads that column's first word once, as a
choice with wire names, the report carries it, and the badge says "Now", "Next", "Later", "A cleanup", "A fix" or
"Waiting". A row with no phase the framework knows draws no badge at all, because nothing is better than a guess.
Skill 18 (testing and shipping: a golden file shows every word a page changes).

## FX312 · A disposable belongs to whoever made it

The /now reader's `HttpClient` was made in the reader's factory and handed to the reader. The container hadn't made
the client, so it never disposed it, and the reader was handed it, so it shouldn't. Nobody let it go. Microsoft's
dependency injection guidelines say the container cleans up what it creates, and the class that receives a
disposable doesn't dispose it. So the client is now a singleton the container makes, under the reader's own type as
its key so no other part is handed it, and the container lets it go when the host shuts down. The reader still
takes any client, so a test keeps handing it one over a fake handler and keeps it its own. The test asks the host
for the registration, shuts the host down, and sends on the client, which must refuse. Skill 18 (testing and
shipping: what a host owns is proved by shutting the host down).

## FX311 · Letting go waits for all the work out, not the kind you thought of

The /now cache, as the host let it go, stopped and waited for a refresh running behind a visitor. But a first read,
the one a visitor waits for when no report was ever read, ran on the same lock and memory, and letting go didn't
wait for it, so the lock was disposed under it and the visitor got an `ObjectDisposedException`. A refresh starting
in the same moment as letting go could slip in too. Both were found in review, and reaching them took a fake that
holds its answer past the cancellation, since a fast cancellation unwound before the race could show. The fix keeps
one thing to wait for: every round, first read or refresh, is one task the cache keeps, started only behind a gate
that letting go takes too, so once the cache is going no round can start, and the one out is stopped and waited for
before the memory goes. A round stopped that way logs nothing, because GitHub didn't fail. And the cache lets go
both ways, `DisposeAsync` and `Dispose`, as Microsoft's guidance advises. Skill 18 (testing and shipping: a race is
tested by holding one side until the other has gone).

## FX309 · Two steps that must be seen together are one step, for readers too

The eval desk runs one run at a time. A run kept its end in its file, and a moment later the desk freed its slot.
Each step was right, but between them a client could read the run as finished, start the next one, and be told a
run was still going. CI hit that gap now and then. Making the end and the freeing one step under the desk's lock
closed it for starts, and moved it to reads: a read that took the file's "running" just before the end, then asked
the desk after it was freed, called a finished run cut off. So a read takes the same lock and does both of its
halves in it. The lesson is that an invariant like "ended means free" holds only if every reader sees the two facts
in one step, not just every writer. The test for each half holds the end's save open in the middle of the lock and
shows that a start, and a read, wait for it and then see it whole; a race that a sleep only makes rarer would never
show that.

Louis asked on the way whether a lock belongs in async code at all, and the answer became a rule. A `lock` is tied
to the thread that took it, so it must never span an await, and the .NET `Lock` type isn't allowed in an async
method even without one. So a lock sits only in a synchronous method, a small step the async code calls, and work
that must await while guarded takes a `SemaphoreSlim(1, 1)` with `WaitAsync`. A Roslyn test now reads every C# file
for a lock in an async method; it found fourteen, all moved into synchronous steps in the same fix. Skill 18
(testing and shipping: an invariant between two steps is tested with the gap held open).

## FX308 · Whatever starts work in the background owes a way to stop it

When a turn keeps the API busy, the chat asks again where its approvals stand, for up to two minutes. Opening
another chat stopped that asking, because the next call cancelled the one before. But leaving the page started no
next call, so the old page kept asking the API until its two minutes ran out, about a page nobody was looking at.
The asking had a start and a replacement, and no end. A review found it by asking what happens to the loop when the
page goes, not when the next one comes. Blazor tells a component it is going through `DisposeAsync`, so that is the
stop: the shell lets the runner go, the runner lets its approvals go, and they cancel the asking and dispose its
cancellation source. A finished asking disposes its own source too, unless a stop already took it, so each source is
let go exactly once. The test drops the page while the API stays busy and checks that no second ask comes, which
the old code failed a second later. Skill 18 (testing and shipping: a loop's stop is tested by leaving, not only by
replacing).

## FX306 · The Docs tests are not every test a doc can break

The roadmap gained an overview picture, and its pull request merged once the Docs tests passed, as a docs-only
change may. But the rule that every picture is shown by a doc lives in the diagrams tool's tests, not in the Docs
tests, and it read only the docs under its roots and, by name, the README at the repo's root. So the roadmap's
picture counted as shown by nobody, and the next code change would have gone red on a test it never touched. A
docs-only change that adds a picture also runs `LouisAgent.DocDiagrams.Tests`. The list of docs named the one
top-level doc that had a picture when it was written, instead of saying what it meant, so the tests now read every
`.md` at the repo's top, and the test beside it, which checks the pictures the docs ask for, reads the same list.
Skill 18 (testing and shipping: the tests a change can break are found by what reads its files, not by the kind of
change, and a rule lists places by what they are, not by the ones there today).

## FX304 · What an await gives you is not yours until it comes back

The click watch gets a ticket from the page when it starts, and hands it back when it goes. The ticket was kept in
a field, set on the line after the `await`. That reads as one step, and it is two: the call leaves, and some time
later its answer comes back. Blazor may dispose a component in between. Microsoft's page on disposal says so
plainly, that disposal "can be triggered before or after" awaited work completes and that the timing is not to be
relied on. A watch disposed in that gap handed back 0, which matches nothing, and the start then landed and left
the page telling a widget that was gone. Nobody saw it happen. A review found it by reading the two methods side
by side and asking what each one knows at the moment the other runs. The fix keeps the start itself, the task, and
not only what it brings. The going waits for it and hands back the ticket that comes. A browser that is gone took
its listeners with it, so that one case is caught and nothing is handed back. The test holds the start open, lets
the watch go, and only then lets the start finish, which is the order no ordinary test produces by itself. Skill 18
(testing and shipping: a component's start and stop are tested overlapping, not only one after the other).

## FX303 · Something shared is given back by its owner, not cleared by whoever leaves

A script beside a component is one module for the whole page, however many copies of the component are drawn. The
click watch kept one listener in it, and each copy that started watching threw the last one out and set its own.
That worked while a page had one guide. With two, the lit window's and the site's, the copy that left took the
listener with it, and the copy that stayed had no way to know. So after a link from the landing, a click on a card
did nothing, while the same page loaded directly worked, which is what made it hard to see. The same shape is in
any shared thing with a "stop" that takes no argument: stop what, and whose? The fix gives each watch a ticket when
it starts. The script keeps a list, tells the newest, and takes off only the ticket handed back. The ticket is
needed because a reference to a .NET object arrives in the script as a new object on each call, so a copy can't be
found again by what it is. The test runs the script as it ships, in a JavaScript engine inside the test project,
with a made-up page and two made-up widgets. A test that only read the script's text could not have shown the
order of who comes and who goes. Skill 18 (testing and shipping: state that outlives a component is tested with
two of them, one leaving).

## FX302 · A rule at the front door is asked of every other way in

The guide on the landing is drawn twice, in the lit window at the top and at the page's foot, and one small part,
the line, says which of the two answers. A button's question has gone through the line since the second widget
came. A click on a card did not. It called straight into whichever widget's click watch heard it, and that was the
lit window's. The lit window is always open, so it answered into itself, 3,500 pixels above the screen, and nothing
told the folded guide at the foot to open. An earlier fix for the same symptom had closed one route, the guide's
own page move, and its test asked about that route only. When a second copy of a thing is added, the question is
what all the ways in are, and whether each one passes the one place that decides. Written as a list (a button, a
typed message, a choice card, a click on a piece), the click stands out as the one that skipped it. The fix sends
the click through the line, so the widget that answers takes it and opens. And it moves the picked piece from the
widget to the guide's kept state, so its chip and the next typed message follow the visitor too. Skill 18 (testing
and shipping: a rule is tested at every way in, not only the one that was reported).

## FX301 · What a build fetches is part of what a release depends on

Two releases in a row failed, and nothing in the code had changed between the last good one and the first bad one.
The log said why: while the site's image builds, it installs one small program, curl, and it fetches that from
Ubuntu's two package servers. That afternoon neither answered for about three quarters of an hour. A build that reaches out to
the internet depends on whatever it reaches, each time it runs, because nothing of that step is kept between
releases. So the list of what a release needs to succeed is longer than the repo and Azure. It includes every
server a docker file names, and the ones its base image names for it, which nobody had written down. The cause was
proved before anything was changed: the last good release's log showed the same step fetching from the same two
servers, and a request to each from another machine timed out while Azure's copy of the same packages answered.
The fix names that copy in the image before the install. The packages are still Ubuntu's: apt checks each list
against Ubuntu's key, whichever server hands it over. The release still leans on one outside server, Azure's now,
and the guide to deploying says so. The first move in a failure like this is to ask whether the failing step
talks to something outside, and to test that thing directly, before reading our own diff for a bug that isn't
there. Skill 18 (testing and shipping: a release's outside dependencies are found and named).

## FX300 · A rule made for one of a family is a question about the rest

At dusk the small line over a demo's title, written in the demo's own colour, measured 3.85 to 1 on a phone, and
"current" on the CV 4.09. The web's guidelines ask 4.5 for words that size (WCAG 1.4.3). The page at dusk is not
one colour. It shows a sky that runs from near white down to a lilac, and a word may stand anywhere on it. The
purple accent had already been made deeper for that, and its line in the sheet said so. Red, amber, blue and
green had not: they were the values the other themes use in the light, where no lilac sky stands behind. And the
test that holds every word to the sky, from its top to its foot, asked the purple and none of the others. So the
rule was known and written down, for one member of a family of five. The fix gives the other four a deeper value
at dusk, and the test now asks all five. When a value is changed for a reason, the reason is asked of everything
that shares its kind, and the test takes the whole kind and not the one that was caught. Skill 18 (testing and
shipping: a test names the family, not the member that failed).

## FX299 · Close the door every route passes through, not each route

FX297 stopped the clean filter by reading attributes from git's empty tree, and a review found two more ways in:
`.git/info/attributes`, which outranks every other source, and the file `core.attributesFile` names. Each could
still send a file through a planted filter, and the `process` filter they named ran on a status. Adding a flag per
source would have chased routes. Looking one level down found the point they all share: an attribute only names a
driver, and the program comes from five configuration key families, a filter's clean, smudge and process and a diff
driver's textconv and command. So a read now asks git for every one of those keys that is set and passes each
empty, whichever source names the driver, and refuses to run when git can't list them. The empty tree went with it,
and the repository's line-ending rules came back, a cost FX297 had paid for nothing. The test plants all five
families in each of the three sources, the monitor and the external diff, and checks each read's answer as well as
its silence. Skill 15 (safety and security: guard the shared point a capability needs, so a new route to it is
already closed).

## FX298 · Taking a default away is a promise to put something in its place

With the Tab key on it, a button in After hours or flat looked exactly as it does at rest. Nothing said where the
keyboard was. A browser draws an outline round whatever the keyboard is on, and that outline is the default sign.
The button's rule turned it off, because the theme was meant to draw a ring of its own there. Glass does. Flat
and After hours draw nothing, so their buttons had the default taken away and nothing given back. The web's
guidelines ask that the keyboard's place can always be seen (WCAG 2.4.7), and they list an outline styled away
with nothing in its place as a failure by name (F78). So the rule no longer turns the outline off. It draws the
plain ring a link gets, as thick as the theme says in `--web-plain-ring-width`: two pixels, unless the theme draws
its own ring, and then 0. The way a theme names its drawings sets that width, so a theme that names no ring gets
the plain one with it. A test holds that pair for each theme and style, and that the ring's colour stands 3 to 1 apart
from the page, which is what the guidelines ask of a sign you must see (WCAG 1.4.11). It was found by pressing
Tab in a browser, not by reading the sheet. Skill 18 (testing and shipping: a control is checked with the keyboard
in every theme, not only the one it was designed in).

## FX297 · A read is only a read if nothing it starts can run someone else's code

F41.1 declared the git pack's reads read-only and closed-world, and a review then showed that git doesn't keep that
promise on its own. Git reads its configuration and the repository's `.gitattributes`, and both can name programs.
In a scratch repository with each one planted, a plain `git status` ran the filesystem monitor (`core.fsmonitor`)
and the clean filter, `git diff` ran the clean filter and an external diff driver, and `git blame` ran a clean filter
and a textconv. Turning off optional locks, the F41.1 fix for `post-index-change`, stopped only one route. The
fix turns them all off for a read: the monitor and signature checks off, the attributes read from git's empty tree
so none names a filter or a driver, and `--no-ext-diff --no-textconv` on the reads shaped like a diff. A test plants
every route and calls each read, so a route git adds later shows up as a mark rather than as a surprise. The lesson
is in the order of things: a declaration that something is safe is a claim about every way it can run, so it is
proved against a hostile set-up, not a normal one. Skill 15 (safety and security: a tool is classified by what it
can be made to do, not by what it usually does).

## FX296 · The words on a colour belong to that colour, not to the brand's

A demo's play button is filled with the demo's colour, and its words were white. White is what every theme sets for
the words on the brand's violet, and the button borrowed that name. It worked by day, when an accent is a deep
colour. At night an accent is pale so that it reads on a dark page, the button's fill runs into a paler shade
still, and the white words measured 1.5 to 1 on it. A pair of colours that must read together is one decision, and
design systems write it as a pair: Material names an "on" colour beside each fill, the colour of anything drawn on
top of it. So an accent now has its own, `--web-on-accent`, which a theme sets beside each style's accents: white
in the light, near black in the dark. A test works the sum out at both ends of the fill, for the five accents and
the three themes it lists, in both styles. A new accent or a new theme is added to that list by hand, and until it
is, the test says nothing about it. The button on an offer's bar was filled with the same borrowed white and
written in the brightest words, white on white in the dark, and the one name mended it too. Skill 18 (testing and shipping: a colour pair is measured in every look it is drawn in).

## FX295 · A fix for one state is a question about every state

FX293 gave a button its white words back under the pointer. The cause was Bootstrap's own rule for a button under
the pointer, which reads names our bare `.btn` never sets. Bootstrap has the same rule for a button under the
keyboard and for one being pressed, and nobody had pressed Tab. With the keyboard on it a purple button lost its
whole fill and stood as dark words on the card, and the second button lost its line, since Bootstrap's name for the
line of a focused button is see-through. The states of a control are a short, known list: at rest, under the
pointer, under the keyboard, pressed, switched off. A cause found in one of them is looked for in each of the
others in the same sitting, and each is looked at in a browser, with the Tab key for the keyboard's. The press now
says its ink and fill again under the keyboard and its ink while pressed, and the second button its line and its
words. Skill 18 (testing and shipping: a control is checked in every state, the keyboard's too).

## FX294 · Words over a picture read on the picture, not on the colour you wrote

The line under a demo's name, in the fan of photographs on the landing, measured 4.01 to 1 where 4.5 is asked. The
sheet looked safe: white words, and a caption that fades to a dark that is 94% solid. But a fade is only that dark at
its foot. The words stand higher, where the fade is about half as strong, and what shows through there is the
photograph. Over the guesthouse's sea it read well, and over the law practice's cream page it did not. So the
contrast of words over a picture isn't a pair of colours in a sheet. It is whatever is drawn under each word, and it
changes with the picture. It was found by making the words see-through in a browser, taking a picture of the screen
and reading the pixels where the words stand, which is the only way to see a fade over a photograph as a visitor
does. The fade now reaches its full strength at 80% of the caption, above the words' last line, and the line reads
at 6 to 1 or better over all three photographs. Skill 18 (testing and shipping: what stands over a picture is
measured on the screen, over every picture it may meet).

## FX293 · A colour you set at rest is not set under the pointer

A purple button's white words went dark when the pointer came over it, at 2.11 to 1 against its fill where 4.5 is
asked. Our press set its ink once, at rest, and trusted it to stay. But the button is drawn on Bootstrap's `.btn`,
and Bootstrap has a hover rule of its own that sets the colour from a variable. A bare `.btn`, with no `btn-primary`
beside it, never gives that variable a value. In CSS a `var()` with no value doesn't fall back to the rule before it:
the declaration is thrown away at the last moment and the property takes what it inherits, here the page's text
colour. So nothing in the sheet said "dark", and nothing in our Sass looked wrong. A link in the menu lost its ink
the same way to the rail's own hover colour, which had the same weight and came later. The fix says the ink again
in the press's hover rule, where it outweighs both. Every state a library styles is a state our rule must speak for
too, and a contrast check that looks only at rest sees half of a button. Skill 18 (testing and shipping: a control
is measured in each of its states, at rest and under the pointer).

## FX292 · A rule made for the visitor's move also meets the agent's

The guide in the landing's window folds the site's own guide to a small button, so the guide is never twice on one
screen, and that fold was kept after the window scrolled away. The rule was made with one picture in mind: a visitor
who scrolls on, done with the talk. But the guide scrolls the page too. Asked for a tour, it showed a card five
screens down, and the visitor stood there with the card lit, no answer and no next choices, since the answer was in a
window above the screen. Each rule was right alone, and nobody had played them together: the live check asked one
question and looked at the first move only. Now the widget that answers asks, as it leaves, whether the guide's last
answer showed a place, and if so the guide opens where the page went, once for that answer. When an agent can do what
a person does to the page, every rule about "the visitor did this" needs a second look for "the agent did this", and
a check of an agent that moves the page follows it through more than one move. Skill 9 (sessions and state: one talk
drawn in two places, and which of them the visitor can see).

## FX291 · Write the contract down, not the next case

Four reviews in a row found a namespace shape the code reader skipped: a nested block, a branch under `#if`, a
sibling block, and now an enclosing block that holds a class beside the namespace nested in it. Each fix added one
case. This one also wrote the whole contract as one table of eleven shapes, from a file-scoped namespace to an empty
file, each with the namespaces it must read as. A block counts unless it holds nothing but other namespaces, which
is what the compiler means by where a type lives. When a reader keeps missing shapes one at a time, stop fixing the
shape and write the contract: then a missing case is a missing row, plain to see. Skill 18 (testing and shipping).

## FX290 · Read the siblings, not only the first

The code reader named a file's namespace by following the first namespace declaration at each level. A file may
declare several, side by side, so an empty first block in the right namespace hid a class in a second one, and the
layout rule passed. The reader now reads every innermost declaration, each joined to the blocks around it, and none
when code sits outside every namespace. It is the third time a review found a legal shape the reader skipped: a
reader a rule trusts has to walk every node of a kind, never stop at the first. Skill 18 (testing and shipping).

## FX289 · A union is only whole if every field joins it

FX287 read a file once for every build and merged what each parse found, its dependencies, its types and whether it
builds a command line, but took the namespace from the first parse alone. So a file could sit in the right
namespace by default and another under `#if DEBUG`, and the layout rule saw only the first. The reader now keeps
every namespace a build could give a file, none among them, and the rule checks each, with a planted case run
through the rule itself. When a change says "every build counts", check that every field the rules read follows
it, not only the one the change was about. Skill 18 (testing and shipping).

## FX288 · Name a thing the way the compiler does

The code reader took a file's namespace from the first declaration's own name, which is right for the file-scoped
form every file here uses and wrong for a block nested in another: `namespace LouisAgent { namespace Core.Agent }`
read as `LouisAgent`. The reader now joins nested names, outermost first, so it says what the compiler says. A reader
that a rule trusts has to agree with the compiler on every legal shape, not only on the house style, or the rule
holds only while the style does. Skill 18 (testing and shipping).

## FX287 · Read every build, not just the one you parse

The architecture tests' code reader moved from regular expressions to Roslyn so that how a line is spelled couldn't
get around a rule, and it left a door open: Roslyn parses with no preprocessor symbols unless it is given some. A
using under `#if DEBUG` was disabled text, so a Config file could use Hosting in every Debug build and the layer rule
would pass. The reader now parses a file once for each combination of the symbols its `#if` and `#elif` lines name,
each on or off, and keeps what any of those parses finds. A file with no conditional lines, every file in the repo
today, is still one parse. A file naming more than six symbols fails and says so, rather than passing on branches it
never read. A check that reads the code must ask which code: every build that could compile, not the one its
defaults happen to describe. Skill 18 (testing and shipping: a fitness function sees every way in).

## FX286 · Let go of a resource on every way out

The fix that let a cancellation through the API client left a leak behind it: the error's reply was disposed only
after its message was read, so when the read threw, nothing let the reply go. A `using` around the read and the
throw lets it go on every way out, a cancellation among them. The first test hadn't seen it, since its body threw
the cancellation on its own. The test now waits on a real token, cancels it once the read has begun, and checks
the body was let go. A test that fakes the failure in one line can hide what the code does around it. Skill 14
(reliability: every resource let go of on every path).

## FX285 · One way in is one way to keep working

Each console host kept a hand-built `RunAsync` beside the builder's run, from before the builder existed. No program
called them any more, but each was still a way in that had to keep working, be tested and be explained, and a reader
couldn't tell which one was meant. With every program on the builder, they went: each host now offers only the
builder's run, and a test in each host's project holds that its public calls are exactly those. Core's own types stay
public for anyone who builds a host fully by hand. Code nothing calls still costs, every time someone reads it. Skill
20 (extensibility: one way to extend a thing, held by a test).

## FX284 · Catch what you can handle, and let cancellation through

The web's API client read the body of an error to show the API's own words, and caught every exception so a proxy's
page or an empty body fell back to the status text. Every exception included the cancellation, so a page that had
stopped waiting while the body was read was told the API had failed. The catch now names what it can handle, a body
that isn't JSON, a content type it can't read, a body that breaks off, and a cancellation always comes through. The
test had to reach the right place: an ordinary call buffers the whole reply before it looks at the status, so the
cancellation came from the send and the test passed on the broken code; a streamed message reads its error's body
after the status, where the bug was. Skill 14 (reliability: a cancellation is the caller's, never an error of yours).

## FX282 · A rule the model must keep goes where it reads first

The framework Orbi's `explain-code` skill already said to stay on a listing's lines, but in the middle of a step,
after the Never list. Asked about the builder's `Program.cs`, the agent read the ADR, then explained what two calls do
inside and got a third one wrong. Moving that rule into the Never, with this very case as its example, fixed it on
the next live run: all twelve of the eval's conversations passed, for about three cents. One repeat shows the change
can work, not that it always will, so the next runs with three repeats are what will tell. Where a rule sits in a
prompt is part of what it says. Skill 3 (prompt design: the rules a model must never break come first, with an
example).

## FX283 · An eval asks about the code people see today

The framework Orbi's eval had a case that pasted a `Program.cs` and asked the agent to explain it. When F140.1 moved
every program onto the builder, the page started showing other lines, but the case kept the old ones, so it went on
grading an answer about code no visitor could see any more. The listing and its criterion now match the page, and
one live run re-recorded the eval, so the free replay plays what the agent says about today's program. That run also
caught the agent explaining what two calls do inside, which its skill says to leave out, so the case still earns its
place. An eval is a test of what people meet, so it moves when what they meet moves. Skill 12 (evaluation: a case is
only worth what it still resembles).

## FX281 · A wait you can't cancel is one you stop making

The ACP server reads Rider's lines in a loop, starts each request as it comes, and once the loop ends waits for every
request it started. The loop handed its read the host's stopping token, which looked like enough. It wasn't. .NET's
`Console.In` reads on the thread that asks and checks its token only before it starts, so in Rider the read went on
waiting through a stop until the host's grace ran out, and nothing was joined. Two fakes made it look fine: a scripted
reader whose read did end with the token, and then one that threw on cancellation. Neither blocked the way stdin does.
Now each read runs off the server's thread and only the wait for it is given the stop, so the server stops waiting,
leaves the read blocked until the process ends, and still joins its requests, on every way out of the loop. A test
proves code only as far as its fake behaves like the real thing, so the fake is read against the real one's source
first. Skill 18 (testing and shipping: a test's fake has to fail the way the real thing does).

## FX280 · A line that forgets an event hands the turn to the wrong one

The guides in place on one page wait in a line, and the one on top answers. A place that scrolled away stepped to the
back only if it was answering then. So with two places, A then B, A scrolling away while B answered changed nothing,
and when B scrolled away too, A came back on top though it was off screen. The line had dropped what A told it. Now
every place that leaves the screen steps to the back, answering or not, so the order of the line always says what is
in view: the most recent place still showing answers, and with none, the site's own widget. Two tests pin it, one
where neither place shows and one where A still does, so neither can pass by always falling back to the site's
widget. A coordinator has to hear every change of state, not only the ones that move the answer today. Skill 9
(sessions and state: state kept for many parts records each part's news, even when it changes nothing yet).

## FX279 · A signal keeps the meaning its platform gives it

The console host's lifetime took SIGQUIT on every platform to stop gracefully, as .NET's own console lifetime does.
On Windows SIGQUIT is Ctrl+Break, and a graceful stop is right for it. On Unix it means something else: end and leave
a core dump, where the system's core limit allows one, which is how a hung process is diagnosed, and taking it threw
that away. Now it is taken on Windows alone. That parts from .NET's own lifetime, and the code's summary says so. A
signal is a contract the platform wrote, so a program that handles one keeps what it means there. Skill 18 (testing
and shipping: a process behaves as its platform's tools expect).

## FX278 · A stop asks, waits, and then goes on

On SIGTERM the console host stopped and disposed itself while the chat or the ACP server might still be running, so a
live run could reach a service already disposed. Stopping the hosted services isn't stopping the work. Now the run is
handed a token cancelled when the host is asked to stop, the host waits for it to finish, and only then stops and is
disposed. A run that can't be interrupted, as a console read can't, is given five seconds and then left behind, said
in the log, since a graceful stop gets a chance to finish but not unlimited time. Skill 14 (reliability: shutdown is
cooperative first and bounded last).

## FX277 · An identity is handed on, never worked out again

The open door knows who a child chat belongs to by its parent: a guide's chat that asks a shop's agent counts for the
same visitor. After a restart, a resumed chat was remembered under the address that resumed it, and a child it
opened got a key made from that address, so parent and child counted for two visitors. Once an identity is known, it
is passed to whatever comes from it, the child taking its parent's key, and never rebuilt from whatever request
happens to be at hand. Skill 9 (sessions and state: identity travels with the work, across a restart and to its
children).

## FX276 · Not knowing is said as not knowing

A visitor's chat stored before keys were kept had no key after the deploy, and the turn fell back to the tags it
opened with, so a day tag from the day it opened went on counting as if it were a known visitor. The budgets' own
answer for that visitor said none at the same time. When a fact can't be worked out, the honest value is none, not
the last one seen: the chat now counts toward the visitors as a whole and toward no one visitor. Skill 13 (cost: a
total under a stale key is a total nobody can act on).

## FX275 · A guard that can't work says so where it is set

On a host that keeps no usage ledger there is nothing to add up, so every budget lets every request through. That
was right, and the design doc said it, but the budgets page let an admin save and list budgets as if they worked. A
silent no-op is the worst kind of guard, since the person trusting it has no reason to look. The check, which is
the part that knows whether it counts anything, now says so, the page shows a line over the budgets, and the log
warns once at start-up. Louis picked saying it over refusing to save a budget or refusing to start, since a host may
turn its ledger on later. Skill 17 (observability: a control that is off says it is off, where people look).

## FX274 · Two readers of one fact get it from one place

A visitor's day tag was set when their chat opened, and every turn took the chat's tags as they were, so a chat
open across midnight went on counting toward yesterday. The obvious fix, working the tag out again where the budget
check reads it, would have left the ledger writing yesterday's tag beside it, and the two would disagree; Louis said
so before a line was written. So the tag is worked out once per turn, by the door that knows the visitor, and put on
the turn's usage scope, which both the check and the ledger already read. The test runs one turn with a chat's old
tag and a new one for the turn, and holds that the check and the ledger both saw the new one. A review of the pull
request then found that the door's memory of who a chat belongs to lives only in the process, so after a restart a
stored chat was let in under the address of whoever resumed it, which the fix made matter. The visitor's identity now
travels with the chat as a stable keyed hash, and each day's tag is made from it. Skill 13 (cost: a figure and the
limit on it must be counted the same way, or the limit means nothing).

## FX273 · A rule that says "once" is kept by the store, in one step

"An ask is answered once" held only while answers came one at a time. Each answer read the ask, checked that it
waited, then wrote it back whole, and another request could fall between the read and the write; both then
succeeded, and the last one won. A rule like "once" has to be checked where the data lives, in the same step as the
change: MongoDB's `FindOneAndUpdate` with the condition in its filter, so only one of two writes can match, and in
memory a lock around the check and the change. The grant follows the same idea with the count it saw as its
condition. The test that proves it runs both answers at once, on both stores, the MongoDB one against a real
database. Skill 9 (sessions and state: a check and its change are one step, or the check means nothing).

## FX272 · State that isn't saved is read again on the way back

A chat stopped at a budget that asks keeps what the owner answered only in memory, on purpose, since the server
holds the truth and a saved copy could be stale. But only the end of a live turn started the check that reads it,
so a reload came back with the stop's words and nothing more: no "waiting", no Go on, until the visitor typed
again. When state lives on the server and only a view of it lives in the page, every way into the page has to read
it, a reload as much as a new turn. Resuming a saved chat now starts the same check when its last turn asks. Skill
16 (human in the loop: the person waiting is told where they stand, whatever brought them back).

## FX271 · A figure says how long it has been counting

The budgets page shows two kinds of figure side by side: the spending, read back from the ledger so a restart loses
none of it, and each budget's warnings and stops today, counted in the host's memory as the check answers. A restart
starts the second kind again, and the page gave no sign of it, so after a deploy at noon "warned 0" read as a quiet
morning. The counts stay in memory, by Louis's pick, since they are operational figures and not a record; the column
now says since when they were kept, "Today, since 09:12 UTC", on the day the host started. Skill 17 (observability:
a figure says what it covers).

## FX270 · A number is shown with what it means

The budgets page already showed how many requests this month had no price. What it didn't say was that the budgets
leave those out, since the running total adds nothing for a request it can't price, so a budget could read healthy
while part of the use went uncounted. The number was true and the page still misled, because a reader takes a
figure beside the budgets to be counted in them. One line under the figures, shown only when the count isn't 0, says
what it means. Louis picked that over a strict setting that stops unpriced models outright, which stays possible
later. Skill 13 (cost and token economics: unknown is said as unknown, and so is what it leaves out).

## FX269 · A guarantee kept by chance is held by a test

The budgets' running total is exact because each site runs one copy, and the only thing that made it so was
`maxReplicas: 1` in two app files, set months before for cost, not for budgets. Nothing would have stopped someone
raising it for a busy day, and two copies would each have counted and approved on their own. The fix is small: a
line beside the setting that says why it is one, the budgets doc saying it plainly, and a test that fails if the
line or the one goes, so the next person to touch it meets the reason first. The real cure, a total every copy
shares, is planned as F184. Skill 18 (testing and shipping: a rule the code rests on is held where it is set).

## FX268 · A check and the spending it guards are two moments, not one

F7.2's docs promised a budget would overshoot by one request's cost at most. That was true of a chat asking one thing
at a time, and of nothing else. The check reads what has been spent, and a request's cost is added only when its
answer ends, so between the two moments any number of other requests can pass the same check: several visitors under
one day's budget, or a turn whose tool calls run in parallel. A review of the pull request saw it, by asking what
happens when two requests check at once. Louis picked saying so plainly, a best-effort limit like a provider's own,
over reserving an estimate before each request now, which is how a hard limit is built, and that is planned as F183.
The lesson is about any guard of the form "look, then act": its promise holds only for one actor at a time, unless the
look and the act are one step. Skill 13 (cost and token economics: a limit says what it guarantees).

## FX267 · Who knows that nothing happened must be the one to say so

The admin's home said "0 talks today, unknown cost", the mistake FX261 had fixed for the Budgets page alone. The
first plan was to fix it once, in the engine's own total, so every host would say 0 for an empty list. Reading the
callers before changing it showed why that was wrong. An empty list of requests means two different things. For
the budgets, which read the ledger itself, it means nothing was asked. For the overview it can also mean talks
happened and nothing was measured, and that is unknown, never 0 (ADR 0007). The total can't tell which, since it
is handed only the list. And "empty is unknown" was no accident: three copies of the sum, the engine's, the web's
and the evals', each hold it in a test, and one test exists only to keep them the same. So the engine stays as it
is, and the overview's reader, which counts the talks, says 0 for a period with none and leaves a period with
unmeasured talks unknown. SQL has the same wart and the same cure: `SUM` of no rows is NULL, and the query that
knows better writes `COALESCE`. The lesson is that a shared sum should give the cautious answer, and the caller
with the missing fact adds it. Skill 18 (testing and shipping: read every caller before changing what a shared
function means).

## FX259 · Ask the signal why the work ended, not the error

A test failed once in the checks of a pull request that touched only docs, and passed five times out of five on
the PC. It holds that an eval run cut by its host's shutdown is left in its file as it was. The run's file said
could not finish, with an empty reason. The check's own log had the proof: the run's read of the agent's answer
had failed with an `IOException`, "The client aborted the request", not with a cancellation. The work knew a
shutdown only by `OperationCanceledException`, so it kept this as a failure and wrote the error's empty message as
the reason. When a host stops, the cancellation and the broken stream race, and either can reach the run first,
so the test was right most of the time. FX251 had met the same shutdown and fixed a later write, not this. The fix
reads the cause from the two signals the work is handed: any error while a person's stop is set is a stop, any
error while only the shutdown is set is the shutdown, and only an error with neither is a failure. A test now
breaks the stream itself, as the shutdown did, so the rare order happens every time, and it showed that a
person's stop could be misread the same way. The lesson is that a cancelled operation may fail in any way it
likes, and the token, not the exception, says whether it was cancelled. Microsoft's guidance on cancellation says
to check the token for this reason. Skill 18 (testing and shipping: a flaky test is a real bug seen rarely, and
its log is evidence).

## FX266 · "Started" is not "done", and a flag that says done must wait for it

The admin's home asked for its key though the key was saved. Two of its four cards read fine and two were refused,
with one key, on one page load. Every page and card does the same thing before it asks the API: is the store
loaded, and if not, load it. The store set its flag at the top of the load, before the browser had answered. In
a browser that answer takes a moment, so the first card waited for the keys and every card after it saw "loaded",
skipped the wait and asked the API with no key at all. The refusal put the key box up, saving a key reloaded the
page, and the race ran again. It was found by reading which cards failed, not which key: the same key can't be
right for two and wrong for two. Now the store keeps the read that is going and hands the same one to whoever
asks meanwhile, and says loaded only when it is through, so twenty call sites are right without one of them
changing. The pattern has a name, single flight: many callers, one piece of work, one result. Skill 18 (testing
and shipping: the test's browser answered at once, so the test never met the race the real one always has).

## FX265 · A rule about words needs a test that reads the words

"Not read: the admin key, or the API." stood on five admin cards, and four admin pages and a pack's panel opened
with a colon in their first line, though page words take no colon and no semicolon: two clauses are two
sentences. The rule was held only by three page tests of the site, each looking for a semicolon in its own page,
so every other page was held by whoever remembered. One had been copied four times with its colon. Each was
reworded as two sentences, and a test now reads the fixed words any markup hands a control, a `Text`, a `Lead`, a
`Title`, a `Label`, a `Hint` or a `Summary`, across the framework, the sites, the packs and the demos, and
refuses either mark. The budgets' own words, which live in a dictionary, got the same check there. It does not
reach words worked out in code elsewhere, which is said in the test. The lesson is that a rule held in a few
places is a rule for those places. Skill 18 (testing and shipping: a rule of the whole repo gets a test that reads
the whole repo).

## FX264 · A box and its drawing must be one shape

On the glass theme a field in use showed four small corners sticking out past its round ends. Glass draws a field
as a pill, laid on the box as a picture, while the box itself kept the framework's small corner. At rest nobody
could tell, since the box paints nothing of its own. In focus the box gets a ring, a shadow that follows the box,
so the ring was a rounded rectangle round a pill. Every field did it, and it had since the theme got its
drawings. Louis picked giving the box the theme's corner over switching the ring off in glass and over redrawing
glass's fields as rounded boxes: a new name, `--web-field-radius`, that glass sets to the pill and flat and retro
leave at the small corner, read by the box. A box of several lines keeps the small corner, since a pill's ends
would cut into its first line. The lesson is that a picture laid over an element hides the element's shape only
until something follows that shape: a ring, a shadow, a clip. Give the element the shape its drawing has. Skill
18 (testing and shipping: a state is looked at too, not only the page at rest).

## FX263 · Keep the browser's control, and take only its look

A dropdown's open list on the glass theme was a grey box with a blue highlight, since a select's list is the
browser's own and no rule of the theme's reached it. Three ways were on the card: the new customizable select, the
framework's own menu in its place, and a listbox built by hand to W3C's pattern. Louis picked the first. The select
stays a select, so its keys, its typing a letter to jump and its place in a form stay the browser's, and two lines
of CSS, `appearance: base-select` on the select and on its `::picker(select)`, hand the list over to be drawn: a
float of the surface tool on the menu's colour, the chosen item tinted and ticked. It is not Baseline, so every
rule sits inside an `@supports` and a browser without it keeps its own list, which is today's look and no worse.
Replacing a native control to change its look means rebuilding its behaviour too, and the hand-built ones lose
something each time. The lesson is to ask first whether the platform now lets the look be changed alone. It was
seen in Chrome 157, in glass light and dark and flat dark, with the arrow keys still moving the choice. Skill 18
(testing and shipping: a look is checked by looking, in each theme).

## FX262 · What can't be changed is said, not shown as a control

The form that changes a budget drew "For" and "Covers" as two dropdowns that did nothing. They were disabled on
purpose, since a budget's id is made from who it is for and what it covers, but they looked exactly like the
dropdown beside them that works, and nothing said why. A control that doesn't respond reads as broken, and it was
reported as broken. Louis picked "Show as words" over making them changeable and over a greyed look: the kept
form now says "each visitor, a day" over its fields, as the group's heading, and one quiet line says how to change
them, by adding a new budget and removing this one. The sources agree: a disabled control leaves the tab order, so
a keyboard can't reach it, and it rarely explains itself (Adrian Roselli, "Don't Disable Form Controls"; Staffbase's
pattern on disabling elements). The lesson is that a fixed value is content, and content is written. Skill 18
(testing and shipping: a person's "it's broken" is a finding even when every test passes).

## FX261 · Nothing asked is a known nothing

Just after midnight the admin's Budgets page said "unknown" for today's spending, by everyone, by the visitors and
by the busiest of them. Nothing was wrong with the ledger: nobody had asked anything yet. The sum the page reads
adds up what the priced requests cost, and gives null when none of them was priced, which is right, since a cost
nobody priced is not free (ADR 0007). But a day with no requests has no priced ones either, so it took the same
null, and "nothing happened" read as "we don't know". The visitor's own figure had already been given the
difference by hand, which is the sign it belonged in the sum itself. Now the sum says 0 for no requests and null
only for requests nobody priced, and every figure gets it, with the busiest visitor of an empty day 0 too. The
lesson is to tell apart the two empties a total can have: none counted, and none countable. Skill 18 (testing and
shipping: the edge a test missed was the day's first minute).

## FX260 · A name that only a stylesheet answers needs a test that asks it

The admin's new Budgets link showed a filled purple square where every other link has its icon. The link asked for
the frame's `coin`, and the frame had no coin any more: it and the work panel's `pulse` lived in Puls's stylesheet,
which went with Puls's folders in F166.4, while the framework's own chat menus and header still named them. An icon
here is a class whose drawing is a mask, so a missing class draws no error, only a box filled with the colour. The
build can't see it, since a name in markup and a class in Sass are two strings nobody joins. The fix put the two
drawings back, word for word, in the framework's own partial, and a test now reads every control that turns a
parameter into an icon's class, then every page that gives one a plain name, and asks a stylesheet for each.
Deleting a stylesheet should have asked who still named its classes. Skill 18 (testing and shipping: a link between
two files that no compiler checks gets a test that does).

## FX258 · A recording keys a call by what makes it that call

The triage eval was re-recorded and its replay failed at once: message 13, a tool's answer, had changed. Nothing in the agent had. The manager had read its run twice with the same arguments, once before a step was added to it and once after, and the replay handed the second read the first read's answer, because a tool's recording was found by its name and its arguments, and those were the same both times. Two calls that look alike are still two calls. The model gives every call its own id, and a replay plays the model's recorded answers whole, so each call comes back with the id it had when it ran live. Adding that id to the key makes the match exact, with nothing to count and nothing to reset, across every session of a trial. It cost one re-record of the three evals, $0.12, since every old key now misses. The lesson is that a self-initializing fake must key a recording by what makes the request unique, not by what usually does, and a tool that reads something that changes is exactly where "usually" breaks. Skill 12 (evaluation: a replay that is wrong in a rare case is wrong) and 18 (testing and shipping).

## FX257 · Tell the orchestrator what its decisions do, and keep the policy in one table

A triage case that passed three times out of three began failing two in three: the manager gave a missing data file to a person, saying it "had no route to an ops manager". The first suspect was the eval, whose cases had fixed run ids, so every repeat added to the same history file. Fresh ids per trial fixed that, but the case still failed, which is how the real cause was found, and a lesson of its own: a clue that fits is a suspect until removing it changes the result. The real cause was in the words. The voice said to hand a case "to that department's manager", and the runbook said "Escalate to", so the model read a hand-off as a delivery it had to make, looked for an address, found none, and fell back on "when in doubt, raise it to a person". In fact the tool only records the decision. Anthropic's lessons from its multi-agent research system say the same thing from the other side: an orchestrator needs to be taught how to delegate, and a tool's description has to say what really happens. The cure kept the design and moved the policy into data a person edits: each runbook has one Decisions table, what the investigation finds, the decision, and who, read by both the orchestrator and the triage manager. The manager applies the row and quotes it, a hand-off is said to need no address, and no row means a person. The lessons: say in the prompt and the tool what a decision makes happen, keep the rules where people set them rather than in a prompt's judgement, and make every eval trial start clean. Skill 10 (multi-agent orchestration) and 12 (evaluation).

## FX255 · The operator's controls are not the visitor's

The API answers a few typed commands itself, before the model sees them: list the tools the agent built, approve or reject one, show what the chat cost. They were written for the person running the agent, in the coding agent's chat, and the API ran them for every session. So a visitor on louis-agent.dev who typed `/tools` got the operator's answer, with instructions to approve and reject tools. Nothing could be approved there, since the guide builds no tools, but an engine is shared by every session with the same toolsets, so on another agent a visitor could have reached a tool someone else was waiting to approve. The fix asks who is talking before running a command. The open door already tags a visitor's chat for the ledger, and an operator's eval run through the same door goes untagged, so that tag is exactly the line between the two. The lesson is that every way into a running agent is a door, and each one needs a check on who may use it, not only the ones that look like an admin screen. Skill 15 (safety and security: least privilege for every entry point) and 16 (human in the loop: the approval belongs to the operator alone).

## FX256 · A count is not a number, and a finally must always finish

Right after a deploy the chat on louis-agent.dev stopped answering: every message came back as "still answering". The log said why in one line, a duplicate key in MongoDB. A stored turn's id is the chat's and its number, and a command like `/tools` takes a number but keeps nothing. A chat read back after the restart set its count to how many turns were kept, one fewer than it had used, so its next turn tried a number that was taken. That alone would have lost one turn. What made it break the chat was where the error landed: in the turn's `finally`, on the line before the one that lets the chat go, so the lock was never released. Three changes cure it. The chat counts on from its newest kept number, the in-memory store refuses a repeated number as MongoDB does so a test can see it, and a save that fails is logged while the lock is let go all the same. The lessons are that the count of things kept is not the last number given out, that a test store must refuse what the real store refuses, and that cleanup code which can throw needs its own `finally`. Skill 9 (sessions and state) and 14 (reliability: one failure must not hold everything after it).

## FX254 · The same bytes on every machine means every string

The engine already promised that what the model is sent is the same on Windows and on Linux: a tool's description written as a raw string takes the checkout's line endings, so it was turned into LF before it went out. The promise stopped at the tool's own description. A parameter's description went out as it was compiled, and nobody noticed until FX253 wrote the first one across several lines. Its golden file and its eval recordings were made on Windows, with CRLF, and CI on Linux got LF, so main went red the moment it merged. The cure was to send both through one factory that cleans every description in the schema as it is built, with the hook Microsoft.Extensions.AI gives for it, so the next kind of description can't slip past either. The lesson is that a rule held in two places by hand is held in neither: a promise about everything sent belongs in the one place everything passes through, and a merge before CI is green ships what only one machine has checked. Skill 18 (testing and shipping: a test that runs where the code is checked, not only where it was written).

## FX253 · A tool that ends the turn goes last, and the prompt must say so

The guide sometimes walked a page with nothing but a choice card. It looked like stored chat data, because a fresh incognito chat was fine, but the turns themselves told the story: of 26 silent answers in one visitor's history, 25 were a single model call. A model writes its words first and its tool calls after, all in one reply. The prompts told it to show the page, then talk about it, then offer the choices, and one line even said the words could come after the page. So the model planned its sentences in its thinking and sent ShowPage and Offer together, and Offer ends the turn, so the "after" never came. Once a silent answer was in the history the model copied it, which is why it got worse as a chat went on. The cure was in the words the model reads, written the way Anthropic's prompting guide advises: say what to do rather than what not to, give the reason, and put steps in order. Show the page on its own and wait, then write, then offer, because the card ends the answer. And the tools' own descriptions say they end it, since that is where the model looks when it calls them. A prompt rule that only a model can break is held by an eval, and an eval only holds what it checks, so a `has-words` fact now marks every turn in code, free in the replay tests. The lesson is that a prompt describing an order must match the order the model can actually write in. Skill 3 (prompt design: the order a prompt asks for is the order a model can write) and 12 (evaluation: a fact in code for what a judge would only guess).

## FX251 · A test host shuts down the way a real one does

A test that cut a run by shutting its host down passed on this PC and failed on CI now and then with "Directory not empty". The host was only disposed, never stopped, and a dispose doesn't stop the hosted services. So the run went on, met the disposed server, saved itself as could-not-finish, and that late write sometimes landed while the other host was deleting the folder. The test had passed only because it read the file before the write came. The cure was to shut down as a real host does, stopping first, with a model that gives up when its call is cancelled, so the test now proves what the code claims: a cut run is left as it was, and nothing writes after the host has gone. The lesson is that a flaky test is a test proving the wrong thing, and the way to find out what is a throwaway look at what changed after the moment it should have stopped. Skill 18 (testing and shipping: a test that passes by timing proves nothing).

## FX250 · A feature that lands in one host is still missing in the other

F43.1 gave sessions a store, and the plan named only louis-agent.dev to use it. The framework's site runs the same API, so it went on losing its chats on a restart, and its own Comparison page went on calling durable sessions planned, a claim about the framework the framework had just made untrue. Sharing one database was the cheap fix, since a session's id is a GUID neither site can repeat, and the free tier allows one cluster. The lesson is the search F43.1's close missed: when a feature changes what the framework can do, read every page that describes the framework, not only the site the plan was for. Skill 9 (sessions and state) and 18 (testing and shipping: a claim held to the code by a test).

## FX249 · A setting fixed at birth is paid for until you rebuild

An environment's network is chosen when it is made and can't change after, so a network kept for one VM went on costing a load balancer and an IP a month after the VM left. The only way out was a new environment, and the way to move without an outage was to build it beside the old one: a group of its own so the apps kept their names, the certificates issued before the DNS moved, and the old deleted only once all three names answered. One step needed a second road: Azure's bind command answered an internal error twice for the apex, and setting the same binding on the app directly worked. Skill 13 (cost and token economics: what a choice costs every month) and 18 (testing and shipping: a move with the old beside the new).

## FX248 · A convenience that is billed by the minute

Building the image in the registry meant no machine needed Docker, which was handy when every release ran from a PC. Once every merge released both sites from GitHub, the same convenience ran twice per merge on Azure's machines, and it became the biggest line on the bill, ahead of the apps themselves. The runner already has Docker and builds for nothing, so the image is built there and pushed. Reading the bill by meter, not by service, is what showed it: "Container Registry" looked like storage, and the meter said it was build minutes. Skill 13 (cost and token economics: measure what each part costs before guessing).

## FX247 · Room kept for one thing is room taken from another

The guide's bar keeps its room free at the foot of the screen, so no page ends under it. On a 1366 by 768 laptop that
room was 234 pixels, and a page of slides takes it off every slide, which left a slide about 200 pixels for its
words. So every slide paged, even the last one with a heading and two buttons. Nothing was broken in either part. The
two simply didn't fit on that screen together, and which one gives way is a product choice, so it went to Louis. His
pick, the guide as a corner button on a page of slides, gives each slide the whole screen and keeps the guide one tap
away. Skill 18 (testing and shipping: a layout is checked at the screen sizes people really have).

---
[Learning](README.md) · [Fixes](../fixes/README.md) · [Docs index](../README.md)
