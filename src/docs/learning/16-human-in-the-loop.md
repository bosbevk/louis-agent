# 16 · Human in the loop: grading is a queue, not a hunt

> **Skill:** #16 in the [goal](../GOAL.md)'s map, with #12 (the eval workflow's portal) and a side lesson for #18
> (what an unattended build may decide) · **Stage:** Phase 3, F53 *The admin portal, organised by job*, three
> children in three pull requests (#132, #136 and F53.3's, 2026-11-03 to 2026-11-04), built unattended at Louis's word
> · **Written by** Claude, for Louis to read (2026-11-04) · **Next:** approval policies per action and the approvals screen (F41,
> Phase 7)

What this answers: why grading answers is now one page with three keys instead of a walk through the runs, what the
build decided on its own and why, and what a person in the loop is for when the judge is already a model. Later parts
carry the same idea further: a preview that is the check before data is saved (F55), and a visitor's click or form as
the yes before an agent acts (F127.4.1, F127.4.3). Four are about a yes in the terminal: what it means (F204),
how the chat shows you what you are answering (CL72), what you can see of the agent's tools before it asks (F207), and
how a line can arrive while you type without your keys ever answering a question they weren't meant for (F208.1). The
last part is about how far a yes reaches, and lets a program ask every time (F206.1).

![Human in the loop: grading as a queue, a preview that is the check, a click that is the yes, and a form for what only a person knows](diagrams/16-human-in-the-loop.svg)

## What a person is for

A model judge grades every answer. It is checked against people's labels (write-up 12), and that check only means
something while people keep labelling. So the person's job is not to grade everything: it is to grade enough, often
enough, that the judge stays honest. A job like that has to be cheap, or it stops happening.

Before F53, grading one answer meant: open the portal, open Benchmarks, open the run, open Conversations, open the
task, open the mode, find the panel, press Pass. About seven clicks, once per answer, and nothing anywhere said how
many answers were waiting. The review that led here counted it as finding 4 of 8.

## Before and after

| | Before | After |
|---|---|---|
| Where the waiting answers are | In each run's explorer, filtered with *to review* | One page, `/admin/review`, across every stored run |
| Getting to the next answer | Back out, open the next conversation | It opens by itself after a grade; *Skip* moves on without one |
| Grading | A click on Pass, Fail or Unsure | The same buttons, or the keys 1, 2 and 3 |
| Knowing how many wait | Nothing said it | The count beside *Review* in the sidebar, falling as you grade |
| Whose queue it is | — | This reviewer's: an answer leaves once *you* graded it, not once anyone did |

Labelling tools call this shape an **annotation queue** (Label Studio, Prodigy, LangSmith's queues all have it): a list
you never see whole, one item at a time, number keys, a done count. It is the standard shape because the person's
attention is the scarce thing, and every click spends it.

## What the build decided, and why

The build was unattended, so each design finding took the recommended option and said so, for Louis to reverse in
review. Four findings mattered.

**Whose queue (A).** An answer waits for *this reviewer* until they grade it, without a name until anyone does. The
alternative, one queue for everyone, is simpler but a second reviewer would never see what the first graded, and the
judge check wants more than one person's labels on the same answers. The rule is the explorer's *to review* rule,
unchanged, now held in the API (`ReviewQueue`) so that one place says what waits.

**Where the reading happens (B).** The API answers the whole item: the run, the eval, the run's graders, the
conversation's row with its grades and the people's, the questions asked and the last answer. The page reads one
route and hands the item to the explorer's review panel as the explorer does. The cost is that the API reads each
item's turns, so the route takes a `limit` (twenty) and reports the `total` separately, reading turns only for the
items it hands back. The other options (the page joining runs itself, or reading every run) moved that work into the
browser, where it is slower and untested.

**The keys (C).** The page listens for 1, 2 and 3 on its own box and grades through the panel, which stays the
explorer's panel with one addition: it reports a stored grade. Keys inside the panel would have made every panel in
the explorer answer keys too, where nobody expects it. One thing the test caught: a number typed in the note is a key
on the page, so the note and the name field stop their keys from reaching it.

**The count (D).** A scoped state the badge and the page share, the pattern the reviewer's name already uses
(`ReviewerState`): the badge reads the queue once when the portal opens, the page sets the count as it loads and
after each grade. Polling, as the live-run strip does, would spend reads on a number that changes only when this
person grades.

## Blind by construction, still

The review panel hides the judge's verdict until the person has graded (write-up 12: a person who sees the judge's
answer first agrees with it). The queue item carries the judge's grade, because the panel needs it afterwards, and the
panel draws it only after the person's own, as before. Reusing the panel unchanged is what kept the rule: a new panel
for the queue would have had to get it right a second time.

## What the numbers say

The build spent nothing: no run was started, no model was asked. The measure is clicks: seven per answer to one key,
and the next answer open before the hand moves. The count is the other measure. Before, "are there answers to grade?"
had no answer short of opening every run; now it is a number in the sidebar, and zero means done.

## What didn't work, or was left out

bUnit reports a stopped key (the note's `stopPropagation`) as a missing handler, rather than as nothing happening, so
the test for "typing in the note never grades" asserts that report. It's honest, but it reads oddly.

The route walks the newest fifty runs, as the runs list does. A store with more waiting answers further back shows
them only once the newer ones are graded. That's good enough for one reviewer, and a cursor can come when it isn't.

The studio's numbered steps (the review's finding 5) were in F53's plan "if the budget allows". They were left out of
F53 and came the same day as a side step of their own.

## Side lesson for #18: an unattended build names its picks

Three pull requests were built, reviewed by their own tests and merged without a person. What made that safe to try:
every finding took the *recommended* option and the pull request named it, so the review Louis does afterwards is a
review of decisions, not an archaeology of them; every step was test-first with the failing run kept; and nothing
paid ran. The pattern is the same as a person's: decide out loud, leave the trail.

## F55: the preview is the check (2026-11-04)

The same idea, used on data instead of grades. Stats SA's average prices are what the cook's estimates stand on, and
Stats SA doesn't release every month; each release also repeats every month back to 2017, sometimes with an earlier
month corrected. Louis: "I need to upload it via admin", and "we need to pick up the corrections".

A person, not a schedule, decides a release is in. The admin portal's Uploads page (`/admin/imports`) takes the two
spreadsheets. Preview reads them and says what saving would do: the new months, each corrected month with the prices
that changed, the unchanged ones, and any product with no names yet. Save writes exactly that. Choosing a file again
hides Save until the next preview, so nothing is written that the person didn't see.

No tick. The first plan replaced a stored month only when a box was ticked. Once the preview listed the corrections,
the tick added nothing: the preview *is* the check, and a second upload of the same files changes nothing. One fewer
thing to get wrong.

Data as content, not code (#7, #18). A new release used to be a JSON file made by hand and a build. Now it is an
operator's upload, and the code that turns sheets into price files is tested against the shipped August table, price
for price.

A plugin seam again. The API may not know a pack (ADR 0027), so core got a fourth thing a pack can give,
`IDataImport`, beside toolsets, prompts and feeds; the portal shows every upload without knowing whose it is
([ADR 0071](../adr/0071-packs-take-data-uploads.md)).

An old price beats no price, if it says so. A product the newest month lacks is priced from the newest month that has
it, and the line names that month. Nothing is copied forward, so a stored month stays what Stats SA published.

**Left out.** The files travel twice (preview, then save), fine at a few megabytes; an upload isn't served over MCP, since
it is a portal job.

## F127.4.1: the visitor's click is the yes (2026-11-12)

The demo businesses passed a booking on after the visitor typed "yes". A typed yes is easy to give to the wrong
question, and a booking read back as one long sentence is easy to miss a wrong date in. Louis: "when the guide must
give options to the user, like you do for me", and the booking summary "the agents must draw this themselves with
our diagram tool".

Show it, then ask with cards. The agent draws what it gathered as a ticket (`ShowCard`), every fact on its own row,
marked *Not sent yet*, then offers *Book it*, *Change something* and *Not now* (`Offer`). The click comes back as the
visitor's own message, and the lead goes only then. After it went, the ticket shows again as *Sent*. The person checks
a picture, not a paragraph, and their yes is one button with one meaning.

A tool, not a rule (#4, ADR 0080). "Ask before you send" was a prompt rule the model could skip. Now a decision is a
tool call the page draws, checked in code (two to four choices, one suggested) and refused with the reason when it is
wrong, so the model fixes it (#5, structured outputs).

The prompt asks; the page makes it true. The prompt said "words first, then the card". A small model put the card
first anyway, so the widget draws an answer's cards under its words, whatever the order. Where the order matters to a
person, the code holds it, and the prompt only explains it.

A refusal is an error. The tools' refusals start with "Error", so the stream marks the call failed and the widget
draws nothing. Otherwise the visitor would see the cards the model was told never showed, and then its second try as
well.

Look at it where it is used. The tests passed with the ticket drawn black: inside `@scope` a bare `svg` rule misses
the drawing's own root. Only the live check showed it. The 390 px check showed the words at 8 px, and Louis's look at
a walkthrough showed a stop asking in words where three cards belonged. Three findings that no test of ours could see,
each now held by one.

**Left out.** The guided live demo, where the guide runs a business's demo and the visitor carries on in its window, is
F127.4.2; letting the guide draw any docs diagram is F138.

## F127.4.3: what a person must write, they write in a form (2026-11-12)

Choices were cards, but what only the visitor knows was still asked in words, one thing at a time: a name, then a
contact, then the dates. Louis typed his name into the guide's chat while the guesthouse waited for it in its own
window, and the guide, made to end every answer with choices (FX139), offered a "Describe the job" card that only
said to type. Louis: "can the agent offer a card where I can put my name in?", "and then only that card".

Ask with the shape of the answer. `AskFor` draws a box per field, each suited to what it asks (a phone's number pad,
an email's keyboard, a box that grows for a job told in their own words), and Send waits until every box is filled.
The person sees at once what is needed, and answers it in the window that asked. The agent asks only what it wasn't
told: Seemeeu, told the room and the guests, asked for the name, a contact and the dates.

The answer stays a message. The filled form goes back as the visitor's own words, each field by its label, so the
model reads it like anything the visitor types, and the history stays plain text (ADR 0008). The form folds to what
was sent. Nothing new crosses the wire: the web reads the call it already streams.

A turn that asks must stop. Asking ends the turn (`[EndsTurn]`), as offering does, and the engine counts it as the
answer's close, so the guide's closing choices don't come under a form (#2, the loop: the engine, not the prompt,
decides when a turn is over). A refused form ended nothing, and then the choices are still owed.

The page makes it true again. The pack's guide says a form is the only card in its answer; the widget holds it,
drawing no choices beside a form whatever the model sends, as it holds the cards under the words.

**Left out.** The visitor's message repeats what the folded form shows, as a clicked card's label does today; whether
either should hide is Louis's call. The 390 px look wasn't checked: the browser window wouldn't resize.

## F7.3: a guard that asks the person who pays (2026-11-29)

F7.2's budgets only said no. A chat at its limit stopped, and that was the end of it, even when the site's owner
would happily have paid for one more answer. F7.3 makes the third action, ask, do what its name says. At an ask
budget the turn still stops before anything is sent, but the person who pays is asked whether it may go on.

Who that person is decides the whole design. In the owner's own chat they are the same person, so the stop says "Go
on to give it one more of its limit" and a tap grants it at once. In a visitor's chat they are two people, so the
stop says the site's owner was asked, and the chat waits. The owner sees the ask on the budgets page, with what that
chat has spent, and approves or refuses it; the admin's home counts the asks waiting. Louis picked each part over two
others: an approval on the admin page over the visitor deciding alone, one more of the limit per approval, the ask
kept with the chat in MongoDB so it survives a restart, the chat checking quietly every 15 seconds for up to 15
minutes over a pushed connection, and the visitor tapping Go on after an approval over the answer carrying on by
itself.

Three design questions came up during the build that the plan hadn't settled, and each went to Louis with three
options. The ask's routes live in the budgets library, which can't see the API's chats, so the API now offers one
narrow public seam, `IChatFacts`, that says whether a chat is there, whether it's a visitor's and its tags (a Facade
over a Separated Interface). A chat can sit under two ask budgets, and the stop didn't name either, so the check
answers "which ask budget stops this chat now" (Information Expert) and nothing about the budget travels on the wire.
And going on had to become a turn without the budgets library reaching into the API's streaming, so going on is two
calls: the permission, then an ordinary message marked `carryOn`, which the API turns into its own words asking the
model to carry on (Command–Query Separation). The answer then runs the one path every turn takes, and a `carryOn` sent
without the permission is simply stopped again by the check.

What makes it safe is that the guard keeps the truth. Nothing the chat says can raise a limit. A grant is given only
while a budget stops the chat, so a second tap can't pile them up, and the owner answers an ask once.

**What the look found.** The tests passed, and the walk on `:5080` still found a bug. A chat that had spent more than
its budget before the budget existed stayed "waiting" after the owner approved it, because one grant didn't lift its
limit past what it had already spent, and the state route read an approved ask under a stop as waiting. An approved
ask now reads go on, and the turn it carries on asks the owner again if the new limit is already used up. The test for
it was written from what the browser showed, and seen failing first.

**What was checked live.** A visitor's chat through the open door, stopped at a $0.003 budget on its fifth message,
waiting, refused Go on before the approval, listed for the owner with its spend, approved, then carried on with an
answer. The owner's own chat stopped at the same point with the owner's words, went on at once, refused a second Go
on, and carried on. All of F7.3's live checks cost about $0.019. No eval measured it: it changes nothing the model
reads but the carry-on line.

**Left out.** The CLI and Rider take no budgets, so nothing asks there. A waiting chat stops checking after 15
minutes, and an approval after that reaches it only on its next message. A waiting ask of a budget the admin has
since removed still shows on the list, with no spending beside it, until it is answered or its chat is gone.

## F41.2: a call waits for a person, bound to its answer (2026-11-30)

Until F41.2 the agent ran every call the model made. A person could only stop a skill the agent had written, by
typing `/approve` or `/reject`. Now a tool can wait for a person. The host's policy reads each tool's declared effect,
the four MCP hints F41.1 put on every tool, and says run, ask, ask every time or refuse. A call to ask about ends the
turn unrun, and the person answers it: once, for the rest of this chat, or no. A call asked every time takes no answer
for the chat ([F206.1](#f2061-ask-every-time-2026-12-26)). The web chat draws a card with a button for each answer,
the CLI asks a one-letter question in the console, and Rider shows its own permission dialog. A skill the agent makes
asks at once too, on a card of its own. ADR 0138 holds the rules, so later work keeps them.

**The proof came first.** Microsoft.Extensions.AI has the pieces, `ApprovalRequiredAIFunction` and the request and
response contents, but its docs say plainly that enforcing the approval is the caller's job. So the plan's first six
steps were tests only, over the real pipeline, before a line of integration. Most of the library's promises held. A
waiting call never ran, an approval ran it once with its own arguments, a rejection told the model why, and a chat
written to the store and read back could still be answered. Three did not hold, and each became one of Louis's picks.
The tool loop trusted the call inside the answer: an approval with the right id but `Pay(500)` paid 500. So an answer
is now only an id and a choice, and the engine builds the call from what it asked. The loop marked a call in the
history it was handed, changing an earlier message. So it gets the turn's own copies, and the history stays as sent.
And a request left unanswered made the next turn throw. So a new message now rejects the whole waiting set, kept
answers too. The lesson is the one F41.2 was planned around: a library's promise that a design rests on is proved
where it can fail, before anything is built on it (skill 18).

**One lifecycle, in the engine.** Recording an answer and going on are two operations, `AnswerApproval` and
`StreamAnswersAsync`, so a retried request can't run a call twice and recording never runs anything (Command–Query
Separation). The policy is a Strategy, one small class per host, as the providers are, and the coding demo's
`AskBeforePush` asks only before a push. "Approved for this chat" is a Decorator on the turn's stream,
`RememberedCalls`, which answers the same call with the same arguments itself and counts those turns against the
message's tool-round limit, so a model repeating it can't run on alone. On the web side the loop that plays a turn
was pulled out of `ChatRunner` into `TurnPlayer` (Fowler's Extract Class), so the turn the answers send is played
exactly as a message's turn, not by a second copy of it. And every host goes through the same engine operations, so
a typed command can never do what a button may not.

**A visitor approves nothing.** Building the sites' half turned up two things. A visitor's chat may not answer, since
the answer routes refuse it with 403. So a site with a destructive tool would have put a question to someone who
could never answer it, and the turn would wait forever. Louis's pick put the rule in core, as an authorization
invariant: the host marks a visitor's turn once, from how the session was opened, and the gate turns any ask into a
refusal, whatever the host's policy. The second thing was that the guide asks the showroom's agents with `AskAgent`,
then marked destructive, so the live demo would have been refused. Asking another agent changes nothing itself,
though. The asked agent runs in its own session, with its own tools and its own host's policy, and as a visitor's
session too, since it carries its parent's tag. So `AskAgent` is now not destructive, and delegating can't win the
asked agent anything the visitor couldn't approve. What one agent asks another is words to its model, not a command or
an approval. The split ADR 0138 writes down is the useful idea here: the policy is the host's to configure,
and the guarantees around it, binding, the whole set and the visitor rule, are not.

**What was measured.** The skill door's new description changed what the model reads, so two eval recordings were
made again live, for about $0.05. The coding agent passed 8 of 8, and triage 5 of 6, its one miss a judge's criterion
on wording, not a fact, which is Louis's to flip or leave. Nothing else was measured: the change adds no model
request to a turn that asks nothing.

**What wasn't checked, and what was left.** The skill card was held by its tests, not looked at in a browser, since no
running chat had a drafted skill to show. Rider's permission dialog was proved against the protocol's own examples
in a scripted test, not in Rider itself, and the CLI's question was not tried by hand. The tool-round limit the
remembered calls count against is still a constant, ten, which CL81 makes a host setting with the other limits.

**Side lesson for #18.** One step's commit went in with a red test, because a pipe hid the test's own exit code behind
`grep`'s. Since then a commit goes only on the test command's own result, with `set -o pipefail`.

## F41.3.2: you approve the version you read (2026-12-02)

F41.2 made a skill the agent writes wait for a person. It left one gap: the decision named the skill, not what was in
it. If the agent drafted it again between the card and the click, the person approved files they had never seen. So
an approval now carries the version it is for.

**The version is the content.** Each waiting draft has a hash, a SHA-256 over its name and every file a run of it
carries: its `SKILL.md`, its parameters, its script and any file beside them, such as a module the script imports.
Each file goes in by its path and then its bytes, each after its length, so a file renamed, or text moved from one to
the next, is a different draft. The example it was proved with is left out, since the person decides what the skill
does, not how it was tried. That is the version
number of Fowler's Optimistic Offline Lock, taken from the content the way an HTTP entity tag is, so nothing counts
versions and two drafts with the same files are the same version. The API's `skill_drafted` event carries it, the
card keeps it and sends it back, and the card says where to read the whole draft: `/skills <name>` shows the three
files under the hash's first eight characters. Typing works the same way. `/approve <name> <hash>` takes those eight
characters or more, and a missing or shorter hash only gets the usage.

**Checked and kept in one step.** The skill library checks the hash against the draft on disk and moves or keeps it
under one lock, the same lock that publishing a new draft takes. So no draft can be replaced between the check and
the move. A hash that isn't the draft waiting is refused (409 on the route), and the draft waits on. A draft kept for
one chat records the hash it was kept at, and once its files change, that chat can't use it until it is decided
again. A rejection needs no hash, since dropping a draft keeps nothing unread. ADR 0138 now says all of this, beside the
rule that binds a tool call's approval to its exact call: in both, a yes holds only for what the person was shown.

**What was looked at, and what wasn't.** This time the card was looked at in a running chat on the coding demo. One
small turn made a skill for $0.0055, the card named its version and where to read it, and "Only this chat" sent the
hash back and was accepted. The typed commands were tried over the demo's API, the right hash and a wrong one and one
too short, and the draft stayed waiting for every refusal. Two things weren't checked. The CLI's commands weren't tried
by hand, only through core's tests. And the test that fifty approvals race fifty publishes was never shown failing
with the lock taken out, so it shows the lock works, not that it would catch the lock's loss.

**A side lesson for #12.** Re-recording the triage eval, the first run passed 3 of 6. Every miss had the same
reason: the triage agent's `AskAgent` to its investigator came back 401. The demo's Docker stack never gives the API
the key it needs to ask itself (FX327). The run was thrown away, not kept as a result. A failed run says something
about the agent only once its tools were working, so read the misses' reasons before the score.

## F204: a yes means what was seen, and a stop means stop (2026-12-22)

F41.2 bound an answer to its exact call. That rule holds in the engine, but a person meets it in a host, and the
terminal chat broke it in three places. The question didn't show the whole call. What was printed before the question
could hide it. And a yes could still run after the person had stopped the reply. F204 mends all three, and makes the
chat a package, so a program in another repository can have it.

**What you see is what you sign.** The question was built from the same short text as the grey status line. It cut each
value at 60 characters, turned a line break into a space, and printed any other character as it was. So a long message
could keep its last words to itself. A character that clears a line or turns the reading direction around could change
what the person read, while the tool got the real value. OWASP's page on authorizing a transaction names the rule this
breaks, [What You See Is What You Sign](https://cheatsheetseries.owasp.org/cheatsheets/Transaction_Authorization_Cheat_Sheet.html):
a person must be able to check the data that matters before they agree.
[Trojan Source](https://trojansource.codes/) is the same trick played on a code reviewer. Now the question has a text of
its own. Every value is whole and written as JSON, and a character that doesn't show is written as its code. The quotes
do quiet work here: `amount=5` is a number, `amount="5"` is a text, and a text holding `5, to=Bob` can't pass for two
values. The strongest test takes every character there is, and holds that the question hides none and reads back as
exactly the value.

**Guard the screen, not only the question.** The question was whole now, but what stood before it wasn't guarded, and
the boundary review found that. A terminal obeys some characters instead of showing them:
[one sequence erases the screen, another makes the text after it invisible](https://invisible-island.net/xterm/ctlseqs/ctlseqs.html).
The model's own words could hold one, and so could the first line of a tool's answer. So a perfect question could be
printed and never seen. The weakness has a name,
[CWE-150](https://cwe.mitre.org/data/definitions/150.html): control sequences passed on without being made harmless.
Now all the text the chat prints on stdout goes through one writer, `PlainTextWriter`, which writes such a character as
its code. With the guard in the writer, a new line of the chat's can't forget it. The question also starts on a line of its
own, even when the model writes on after its call.

The writer is gentler than the question, on purpose. You sign the question, so it shows every character that would
otherwise be invisible. A reply is there to be read. The joiner inside some emoji, and the marks that Arabic, Persian
and Hindi need, don't show either, and written as codes they would spoil an honest answer. So the writer stops only
what drives the terminal or turns the reading order around.

**Collect first, then commit.** The chat recorded each answer as it was typed. That looks harmless, because recording
an answer runs nothing. But the engine treats a set with every answer in it as decided, and sends it with the next
message. The tests that went red showed what that costs, with a tool that pays. The model asked to pay 5 and to pay 7.
The person typed `y`, stopped at the second question, and then wrote "hello". With no line left at the stopped
question, 5 was paid. With a `y` still waiting to be read there, 5 and 7 were both paid. And when the input simply
ended after the first `y`, the missing answer counted as a no, so the set was whole and 5 was paid at once. A payment
allowed for the chat earlier was paid again in the same way.

Now the chat asks every question first, and hands the answers over only when all are there, with no stop and no
missing line. The engine didn't change. It already rejects a set that isn't whole when a new message comes, so the cure
was to stop handing it half-made decisions. The lesson is about where a safe step stops being safe: "recording runs
nothing" was true of the one call, and wrong as a reason to record early, because the last answer is what releases the
set.

**What it costs, and what still gets through.** In the question, a Windows path reads `C:\\temp`, since a backslash in
a text gets another in front. Some emoji there show a code beside them, because they carry a character that doesn't
show. Both are the price of a question that never guesses.

Four tricks are left. A letter that looks like another, such as a Cyrillic `а` for a Latin `a`, does show, so it is
left as it is. The model can write a question of its own in plain words, though the real one is always the last. A
character that only draws nothing, such as a zero-width space, passes unseen in a reply and in a command's reply, so a
draft skill that `/skills <Name>` shows you can hold one. And in the plain chat, core's log goes to stderr, usually on
the same screen, and doesn't pass through the chat's writer. By default it shows a hash of a tool's result, but with
`Agent:LogContent` set to `full` it shows the result raw. In the colour chat a log line passes the same guard and waits
while a row is open. So you can answer a question before you've seen an error that is still held.

**What didn't work at first.** JSON from a model can hold half of a character, the first of a pair with no second.
An early version of the question threw an exception on it instead of asking. A test found that, and such a value is now
shown as the model sent it, the half as its code. A guard that fails on strange input has to fail by asking, never by
going quiet.

**A side lesson for #20 and #15: the program decides which tools exist.** A chat about one device needs that device's
tools and nothing else. Until now a program could only take every toolset its host could load. In the tests' own
program that was 13 tools, and with the web toolset named it is three: its two and the clock. No prompt has to ask the
model to leave the others alone, since it is never told of them. The list can't be left out by accident either. It is a
parameter with no default, an empty one means no toolset, and a name the host can't use stops the program before
anything reaches a model.

**A side lesson for #18: what a package shows is a promise.** As a package, the chat showed a program one type,
`CliHost`, and since CL72 three more that describe the program itself. Its words and the records that fill them were
public before, and each would have been something a product could build on and a later change could break. It is proved
from outside, by a program in a temporary folder that knows only the packed framework.

**What wasn't measured, and what is left.** No eval measured any of this. The tests hold it, on a model that follows a
script. No test presses a real Ctrl+C: they stop a reply through the method the Ctrl+C handler's own call ends in. What a
real terminal did with one is in [CL72's part of write-up 14](14-reliability.md#cl72-one-terminal-and-everyone-who-wants-it-2026-12-23).
F204's tests also read the text the chat writes, not what a terminal draws from it. And in Rider's host a yes can still
run after a stop, by a reading of its code. It records each answer as it is given, so that half is open.

## CL72: a chat that shows what you are answering (2026-12-23)

F204 made a yes in the terminal count only for what you saw. CL72 is about the seeing. The chat now has a look of its
own, and most of that look is there to answer three questions: what am I being asked, what became of it, and who is
speaking?

**What you see now.** The chat opens with louis-agent's mark and a card beside it. The card has your program's name,
what it is for, and the version of louis-agent it runs on. Under it stands a small table of what is working, if your
program gives one. In a reply that thinks, `Thinking` stands above each stretch of thinking and `Answer` above the
answer. A call that needs your yes stands in a box, and its result says in a word how it ended:

```text
Assistant
╭───────────────────╮
│ waiting for a yes │
│ Run Pay amount=5? │
╰───────────────────╯
  Pay? [y] yes, [a] yes for this chat, [n] no: y
  > Pay amount=5
    done: paid 5
```

You get all this only in a chat at a terminal that shows colour. A file, a pipe and a single prompt stay plain text, and
so does a chat with [`NO_COLOR`](https://no-color.org/) set. Inside, the chat decides what happens and tells a *screen*
to show it. There are two screens, a plain one and a rich one, and the chat doesn't know which it has. That is the
Strategy pattern, and it is why a test can hold every decision without a terminal.

**Text from outside must never drive the terminal.** A terminal obeys some characters instead of showing them, and F204
put one writer in front of it. A library that draws boxes and colours opens a second road. Spectre.Console passes such a
character on, can turn `[red]` in a text into a colour, and makes links. Its prompts also read the keyboard themselves,
past any check your program put in front.

You could clean each text by hand before you draw it, but one forgotten call would be a hole. So one class holds the
library's console and gives it to nobody. Every drawing passes a guard at the last moment, just before it is written.
That guard writes a dangerous character as its code and lets only colour through. A test then reads the compiled chat
and compares each part of the library it uses with a written list. A new part fails the test until a person adds it.

Harmless characters can lie too, by where they stand. A server could put many spaces before its words, so the terminal
wraps them onto a row of their own. There they would look like the chat's own line. So the rich chat cuts long lines
itself and starts each further row six spaces in, deeper than any line of its own. An answer from another server also
stands behind a label that is always the chat's:

```text
    done: outside text: moved to 20
```

**The chat's word, and what it can know.** Say no to a call, and the chat used to print `done` for it. Now it says
`done`, `failed`, `refused`, `not run` or `may have run`. The word never comes from the tool, because a tool can write
anything about itself. It comes from what the chat knows of that call's id: whether it asked you, what you said, and
whether an answer came.

The two ways to be wrong don't cost the same. If a call that never ran reads `may have run`, you check for nothing. If a
call that ran reads `not run`, you may pay twice. So every doubt falls to `may have run`, and most of the tests look for
the second mistake. `done` has a limit of its own. It means only that an answer came, so a tool that fails politely is
`done` too. That is why the word is never green.

**A yes is typed after the question.** You can type while a chat is busy, and the terminal keeps your keys until
something reads them. So a `y` meant for one thing could approve a payment that came up a moment later. The rich chat
draws the box and the line you answer on, throws away every key that waits, and only then reads your answer. The order is
the whole idea: throw the keys away before the box is drawn, and a key pressed during the drawing still counts.

The price is that half a message you were typing goes with it. When no question comes, your keys go to the next `You:`
as before. Two gaps are left. The end of a long paste can still arrive after the keys were thrown away, and it is then
read as your answer. And the plain chat throws nothing away, so an early `y` can still answer there.

**Commands and slips, answered without paying.** `/help` lists what you can type, and the engine answers it itself. The
list is made from the commands, one enum with a line for each, so a new command can't be left out. A slip such as
`/usgae` used to go to the model as a message, and you paid for an answer about nothing. Now the engine says
`I don't know /usgae, did you mean /usage?`.

It doesn't run the command it names. The [Command Line Interface Guidelines](https://clig.dev/) warn against guessing
when the guess changes something, and here `/aprove` must never approve. The hard part is what not to catch.
`/etc is full, why?` is a real message. So the engine steps in only when the first word is a slash and plain letters, and
then only if it stands alone or is one slip from a command. A slip is one letter too many, one missing, one wrong, or two
swapped. A command with two slips and more words after it still goes to the model, which can't approve anything. A
visitor on a site has no commands, nor does a chat an agent asked for, so there every word is a message.

**What didn't work at first.** Grey was meant to say "this is a thought". In real use the thinking read as if it were the
answer, and no test could have said so. The two names fixed it. Counting results to match them to calls didn't hold
either, because the chat isn't asked about a call you allowed earlier, so one call would get another's word. Matching by
id does hold. But a model can use an id twice, so an id whose call has ended never gets `refused` or `not run` again.

**A side lesson for #18.** The chat's output was written down to the letter in a test before its code was split, so the
split showed it changed nothing. The rich chat is tested on a small pretend terminal that fails on any code it doesn't
know. And the code was broken on purpose, one promise at a time, to see a test fail.
`AYTypedWhileTheQuestionIsDrawn_AnswersNothing` is there for one such break: the keys thrown away before the box is
drawn, and not after.

**A side lesson for #20.** A program hands the chat a small record of words, `CliLook`, and never drawing code. So the
package shows four types where it showed one, and the drawing library stays hidden. The package can draw with something
else one day without breaking a program. The new argument is optional, so a program's code stays as it is, but it must be
built again against the new version.

**What was measured, and what wasn't.** Nothing here was measured with an eval, and nobody counted how often a slip
reached the model, so the saving has no number. The tests ask about a call with 300 spaces and a last word, with
Japanese and with emoji, at three widths, and read it back whole. Throwing keys away was tried by a small program that
typed into a real Windows console and into a Linux container. Both kept only what was typed after the question.

The other half of this work is about time: Ctrl+C as a reply ends, a log that waits, and a sign that turns while you do.
That is in [14 · Reliability](14-reliability.md#cl72-one-terminal-and-everyone-who-wants-it-2026-12-23).

## F207: what the agent can do, before it asks (2026-12-24)

A yes is easier to give when you already know what the agent has in its hands. So you can now type `/tools`, and the
engine answers it itself, without the model. It lists the chat's tools under three headings:

```text
Needs your yes before it runs:
- `Pay`: `Pays an amount.`

Doesn't need your yes:
- `Add`: `Adds two numbers.`
```

A third heading, `Never runs in this chat, since the program refuses it:`, holds what is refused. A line under the list
starts with `Off now:` when a server's tools can't run now: it hasn't answered yet, its tools were refused, or its
certificate isn't approved. It starts with `Note:` when a server answered before and has gone silent since, and its
tools stay.

**Why the heading comes from your program.** A server of tools can describe its own tool any way it likes. Which tools
need your yes is your program's rule to decide. So the list sends the tools through the same gate a turn's tools pass,
asking for whoever the chat runs as. The list then follows the same rule a call does.

A heading is about the tool, though, and one call can go differently. When the model asks for several calls together
and one needs your yes, you're asked about all of them. And a call you allowed for this chat isn't asked about again
with the same arguments, up to the message's limit of tool rounds.

**Where a server's word does count.** A server can say its tool only reads. Your program believes that only if you set
`Trusted` for that server. Under the default rule such a tool then needs no yes, unless the server also says it
destroys. So there its word counts, by your own setting.

**Why a tool's words stand between backticks.** The words may come from someone else's server, so they are its claim and
not the chat's. A chat that draws markdown shows `\"` as a plain quote, so words in quotes could seem to leave them, and
it draws a link too. Between backticks nothing is drawn as a link or bold, and a backtick of the tool's own is written
as its code. A line break or a hidden character can't get out either, so no tool can write a row, or a heading, of its
own. Such a chat also takes a line right under a row for more of that row, so a blank line ends each group. You read
only the first sentence, or as many words as fit on one row.

One limit: in a terminal narrower than 80 columns a long row goes on at the start of the next line.

One thing the list can't show. A toolset you can do without, such as `eye?`, whose server was away when the chat opened
isn't in the chat, so it isn't listed. The log names it. No eval measured any of this.

## F208.1: a line that arrives while you type (2026-12-24)

A program that runs the chat may have news while you're halfway through a line: a gate has opened, a job is done. It can
now show it on a row of its own, above what you're typing, if it adds `ChatLines()` to its host. That is the colour chat.
The plain one can't move what the terminal itself shows, so there the line waits until the chat next writes.

**Why it couldn't before.** Normally you don't type into the program at all. You type into Windows, which shows the
letters and holds them until you press Enter. Only then does the program get the line. Until that moment it doesn't know
there is half a line on the screen, so it can't move it out of the way. Anything it writes lands in the middle of it.

**So the chat reads the keys itself.** It takes one key at a time, keeps the line, and draws it. Now it knows what is on
the screen, and can take it away, write the news and put it back. The price is that everything Windows did for a line is
now the chat's job, and what the chat doesn't do is gone.

**A read you can't call back.** Asking .NET for a key waits until there is one, and nothing can end that wait. A chat
that is told to stop mustn't hang there. So one *thread*, a second line of work inside the program, does nothing but wait
for keys. Whoever wanted a key asks that thread, and can stop asking. The key it brings later is for whoever asks next.

**Why each question has a number.** A `y` typed before you could read the question must never say yes to it. The thread
may already be waiting for a key when the question comes up, and nobody can tell whether that key was pressed before or
after. So each question gets a number, and the thread notes the number before it starts to wait. At a question, a key
with an older number is thrown away. At `You:` there's nothing to say yes to, so it's kept. The price is that you may
sometimes have to press a key twice. That can cost you a yes, and never give one.

**One place at the bottom, and one lock.** The line you're typing stands in one place, under everything else on the
screen, the same place the turning sign uses. To write above it, the chat blanks it, writes, and draws it again. A
*lock* is what lets only one thread do something at a time. All drawing goes through one, so a message can't land between
the blanking and the redrawing.

**A check that must never be passed by.** A program may put a reader of its own in front of the input, to look at each
line before the chat does, and to refuse a `y`, say. `ChatLines()` puts a reader of the chat's own in the same spot. The
plan said that naming the two in the wrong order was harmless. It wasn't: the chat's reader would have stood in front,
and taken the lines the program's check was there to see. Now the chat's reader looks first at whose place it would take.
It only goes in where .NET's own reader is. Otherwise it stays out, the chat waits for Enter as before, and a warning
says what order to use. A wrong order now costs you the feature and never the check.

**What the review found.** A line you had started before a question came up could carry a `y` into the answer, when a
program's own reader read ahead. Now that read starts again with an empty line.

It also found that a program's line could look like one of the chat's own, such as a call's result. So the chat now puts
a mark, `* `, in front of every one of your program's lines.

**One line for ten events.** If the gate opens ten times while you're looking at a question, you want one line saying so.
So the program doesn't only get a yes back when it shows a line. It gets a *handle*, a small object that stands for that
line, and can give it a new text while it waits. A yes alone would be out of date the moment the line reached the screen.
With the handle the program asks and changes in one step, and hears no when it's too late. Then it shows a new line.

**What was measured.** A paste of 5,000 letters took 3,233 ms when the line was drawn again for every key, and 20 ms
with at most one drawing in 30 milliseconds. That was a window of 80 by 24 cells, a Debug build, writing to a counter and
not to a real console, so a real terminal will take other times. No eval measured anything here, and nobody has counted
how often a line arrives while somebody types.

**What isn't proved, and what is lost.** It hasn't been tried in a real terminal on Linux. Nor with an *input method*,
the tool that puts together a letter from several keys, as for Japanese. And on Windows some keys that used to work on a
line don't in this chat: F7's list of earlier lines, F1 to F4, F8 and F9, and writing over text with Insert.

## F206.1: ask every time (2026-12-26)

When the agent asked you about a call, you could say yes for this chat. The same tool with the same arguments then ran
again without a question. For a camera or a speaker that is one yes too many.

So a program's policy now has a fourth answer, `ToolApproval.AskEachTime`. The engine puts a *mark* on such a question,
a small note saved with it in the chat's history. The mark goes on before the question is recorded or shown, and it is
still there after a restart. Any program can read it with `AskedEachTime.On(request)`. A visitor is still refused and
never asked.

**How far a yes reaches.** A yes can cover one call, or every later call that is exactly the same. The narrower it is,
the more often you're asked. Neither is right for every tool, so your program chooses tool by tool. A yes you gave for
the chat before the policy started asking every time no longer counts either.

It is also chosen question by question. When the model asks for several calls at once and one needs a yes, Microsoft's
library turns all of them into questions. So each is marked by its own tool, and an unmarked neighbour still takes a
yes for the chat. A question for a tool the engine can't find on the turn's list is marked too. When in doubt, a yes
counts once.

**Enforce a rule where every caller passes.** Every answer goes through the engine, whichever screen or program sends
it. So the engine is what refuses "for this chat" on a marked question. It says `NotOffered`, runs nothing, leaves the
question waiting and writes one warning to the log. Over the API that is a 409. A hidden button is a kindness to the
person. The server's no is the rule, since a client of your own can send any answer it likes. This is skill 15, safety,
as much as 16.

**One rule, many screens.** Each host reads the same mark, so none keeps its own list of careful tools. That is skill
20, extensibility, in the [goal](../GOAL.md)'s map. The terminal offers `y` and `n`, and Rider gets allow once and
reject. The web card draws Approve and Reject. The API says `each_time` on the `approval_request` event, so your own
client can do the same. The API's list of approvals doesn't repeat it. So the web chat saves the mark with the chat,
and still shows two buttons after a reload.

A screen can still get an answer it didn't offer, such as an `a` you type in the terminal anyway. The terminal and
Rider's host turn that into a no. Passing it on would have the engine refuse it, and the chat would end the reply with
the question still open.

**What the rule doesn't reach.** Rider may
[allow or reject a request by its user's own settings](https://agentclientprotocol.com/protocol/tool-calls), without
anyone seeing it. That reply looks the same as a click, so our side can't tell the two apart. If a person has to see
such a call, check what Rider is set to do. Tools served to another program through `LouisAgent.Mcp` are outside the
rule too, since that host asks nothing and leaves approving to its client.

**What a program on the packages has to change.** Nothing, if its policy never gives the new answer. Code of its own
that switches over `ToolApproval` or `ApprovalAnswerStatus` has one new value to handle.

**What was measured.** Nothing, and no eval ran for it. The model is never sent the mark, so no recorded reply had to
be made again. The tests play Rider's side of the protocol with a script, not Rider itself.

---
[Write-ups](README.md) · [Goal](../GOAL.md) · [12 · Evaluation](12-evaluation.md)
