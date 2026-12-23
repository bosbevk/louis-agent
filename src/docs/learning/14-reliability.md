# 14 · Reliability: what F8, F172, F188 and CL72 taught

> **Skill:** #14 in the [goal](../GOAL.md)'s map, with #5 (structured outputs) and #18 (testing and shipping) for
> F172 · **Stages:** F8 *Reliability* (2026-11-27), F172 *What we are building, and what just landed* (2026-11-30),
> F188 *A loader a page shows while it waits* (2026-12-01), CL72 *A fancy terminal chat* (2026-12-23) ·
> **Written by** Claude, for Louis to read · **Next:** F180, a second model that takes over when the first keeps
> failing

![Reliability: a busy moment retried before any words, an account limit said plainly, a slow source kept behind a cache, and a page's wait given an outline](diagrams/14-reliability.svg)

What this answers: how the agent rides out a provider's busy moment without ever saying an answer twice, why an
account limit is treated as the opposite of a busy moment, and what a free probe saved us from building. Then, from
F172, how a page that reads a slow outside source with a small limit stays up when that source says no, and why
counting the calls changed the design. From F188, what a page shows while it waits, and how that wait is told to
someone who can't see it. Last, from CL72, how a reply, your keyboard, a stop, the log and a sign that turns while you
wait share one terminal, and none of them breaks another.

## F8: a busy moment retried, an account limit said plainly (2026-11-27)

F8's feature doc was a month old and planned retries for every provider, with a client of our own. The first thing
the research found was that Anthropic's C# SDK already retries: twice, on 429 and every 5xx, waiting as `retry-after`
says. But its docs also said "the SDK doesn't retry an error in a stream", and every turn of ours is streamed, so it
was easy to conclude that none of our turns were retried at all. Louis asked for the research to be done properly
before choosing, and a free probe settled it in a minute, with no network: the SDK's own client over a stub answering
429, then 529, then 400, then an overload inside a stream. The first two were retried and answered, the 400 wasn't,
and only the overload that arrived as an event inside a stream that had begun failed at once. So F8 built only that
gap, not the whole thing the old doc imagined.

The design rests on one rule: ask again only before any words. A retry after part of an answer has gone out would say
it twice. The surprise was that a real stream opens with an event that carries no words, and the SDK turns it into an
empty update before the overload arrives, so a client that counted any update as "spoken" would never retry the very
case F8 is for. The retrying client holds such empty updates back until the first one with content, and drops them on
a retry, so the person sees the opening once. A test on the SDK's own client over a stub proves it: a stream that opens
and then is overloaded is asked again and answered.

An account limit is the opposite of a busy moment: asking again only fails the same way, and hides what is wrong.
Anthropic says it three ways (a spend limit a person set answers 400, the tier's monthly cap 429, a billing problem
402), and each now becomes one exception carrying Anthropic's reason and the time access comes back, read from
Anthropic's own sentence. We met the 400 ourselves that same morning, mid-eval, which is the wording the tests use. A
chat now says it in our words, with that time, because the provider's sentence names its workspace and limits, which
a visitor shouldn't read (FX239). And an eval run stops at the first one, the agent's or the judge's, where it used to
fail every conversation after it.

What it cost: nothing was paid for. An overload can't be caused on purpose, so everything was proved over stubs on the
SDK's own client, and the probes were deleted once they had answered. What didn't work, or nearly: I committed the
first step without showing it, a step of the rule Louis set, and step 2's test wrote Anthropic's error types as strings
that share our own wire names' spelling, which the rule tests caught a step later. The second model that takes over
when the first keeps failing was left for its own feature, F180, at Louis's pick.

Concept: *14 Reliability* in the [goal](../GOAL.md): retry what passes, never what is final, and never after the
answer has started; and measure what a library already does before building around it.

## F172: a cache in front of a source that says no (2026-11-30)

F172 gave both sites a `/now` page: what we're busy with, what landed in the last three weeks, and where the roadmap
goes next. Nobody writes it. The project already says all of that every day, in the TODO, the work log, the roadmap
and the scope of every commit (`feat(f169)`), so the page only had to read them. They live on GitHub, and that is
where the reliability lesson is: GitHub is slow next to a page, it can fail, and it lets an address without a token
make only 60 API calls an hour, counted per IP address
([GitHub's rate limits](https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api), read
that day). A page that asked GitHub for every visitor would be slow for each of them and spent within the hour.

The answer is the Cache-Aside pattern ([Microsoft's description](https://learn.microsoft.com/azure/architecture/patterns/cache-aside)):
the host asks its cache first, and only when what it holds has run out does it go to the source, then keeps what
came back. Here that is `NowCache` in `LouisAgent.SiteNow`. It keeps two things apart: the last good report, which
never runs out, and a wait, which runs out 15 minutes after a round ends. While the wait is on, every visitor gets
the kept report and GitHub hears nothing. When it runs out, the next visitor still gets the kept report at once,
and the cache reads GitHub behind them, in the background. That is stale-while-revalidate, the idea HTTP caches
name in [RFC 5861](https://www.rfc-editor.org/rfc/rfc5861#section-3) (read that day): serve what you have, and
fetch the new one without making anyone wait for it. Only the very first visitor, with no report in memory at all,
waits for GitHub, and a second visitor arriving in the same moment waits for that same round rather than starting
another. One refresh runs at a time, so a crowd after the wait costs one round, not one each.

The part I like best is what a failure does. If GitHub errors, times out, answers JSON we can't read, or sends
something nobody planned for, the cache logs it, sets the wait anyway and keeps serving the last good report, and
the report carries the time it was read, so the page says when it was read, a time that has honestly stopped
moving. It never pretends to be fresh. Only when no report was ever read does the route answer 503, and the page
then says GitHub couldn't be reached and links the work log and the TODO instead. And when GitHub says the limit is
spent (a 403 or 429 with `x-ratelimit-remaining` at 0), the wait runs until the moment `x-ratelimit-reset` names,
if that is later than 15 minutes, because GitHub's own page says not to ask again before it.

The code review found three ways the first version could still spend GitHub's limit, and each is a lesson about
whose a piece of work is. The round ran on the visitor's cancellation, so a visitor who closed the tab stopped it
part way, set no wait, and the next visitor started the whole round again; on an open route that was a cheap way to
burn the limit. Now the round runs on a token the cache owns, and the visitor's only stops their own waiting. The
cache caught only the failures it expected, so a surprise, such as a commit with no message, skipped the wait and
let every visitor start a round; now any failure waits. And the wait was counted from when a round started, so a
round slower than 15 minutes left a wait that had already run out; now it counts from when the round ends. The
shared lesson: work that many people benefit from belongs to the thing that shares it, not to whichever person
happened to start it, and a guard against a flood has to hold for the failure you didn't foresee too.

Then the counting. The plan reckoned a refresh at six calls at most, so two hosts refreshing every 15 minutes would
stay under 60 an hour. Measured against the real repository, listing
three weeks of commits took about 24 calls a refresh, because the project commits a lot and GitHub hands them over
a hundred to a page. Four refreshes an hour would be about 96 calls, well past 60 for one host alone. So each host now
takes an optional read-only token, `NOW_GITHUB_TOKEN`, sent only on the commits calls, which then count against the
token's own, larger limit; the raw files never carry it. Without a token the page still works, it just meets the limit
sooner and leans on its kept report more. Whether the raw files count against the 60 at all, GitHub's page doesn't
say, but their answers do: a raw file comes back with no `x-ratelimit-*` headers, so by its headers it sits outside
the limit, and with `cache-control: max-age=300`, so GitHub may hand out a copy up to five minutes old. Every round
also reads at most 50 pages of commits, about twice what three weeks took, so a round stays bounded even if GitHub
kept sending full pages. The lesson is the one F8 taught from the other side: measure the real thing before
trusting the plan's arithmetic.

The second skill here is #5, structured outputs, without a model. The TODO, the work log and the roadmap are Markdown
tables written for people, so each source has a small reader that turns its rows into typed records, the
`NowReport` the page draws: the open rows, the dated rows of the last 21 days grouped by day, the commit scopes, the
roadmap's milestones. Each reader is a pure function with today passed in, so its tests read copies of the real files
taken on one day, with that day as today, and the three-week window falls exactly where it fell. That is the same
move an agent's tool makes when it reads a page's own data before its words
([ADR 0067](../adr/0067-a-pages-own-data-before-its-text.md)): read the structure in code, and keep the model, or the
page, away from the raw text. Text written for people kept pushing back. A headline ran past its colon into notes
like "the parent" or "all three children done", so the headline reader learned to cut at those too, and to end a long
one at its last whole clause. The parts bar first counted the child ids a row names, and on the live page a parent
with one child written down so far read "1 of 1 parts in", a total the TODO never said. So a bar now comes only from
a row that says how many children it has, "seven children", and a row that doesn't shows its phase from the TODO's
Phase column instead: a number on a page needs a full list behind it. And what's busy turned out to be a plan, not
a trace of activity: the busy column first listed whatever was worked on lately, which wasn't what the roadmap
said, so it now lists the work the roadmap's current milestone has left, in the roadmap's order, each id folded to
its open row in the TODO.

And #18, testing and shipping: the page is the project's own release notes, made from the records it already keeps,
in the spirit of [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) (for people, newest first, dated) and of
Derek Sivers's [/now page](https://sive.rs/now2), with what is busy and what shipped kept apart, as
[Fider](https://www.fider.io/blog/feedback-board-vs-roadmap-vs-changelog) separates a roadmap from a changelog. Two
things the rule tests caught on the way. A plain library that references the framework's web was taken for a site
with no page, so a site is now a Blazor WebAssembly app that references the framework. And the two pages, one per
site, were asking, waiting and drawing in the same lines, so that became one framework control, `LiveNowBoard`, that
each page hands its own words.

What it cost: no eval measured this feature, since nothing in it calls a model. But the guide and the framework Orbi
both list the site's pages, and `/now` joined that list, so their recorded evals no longer replayed. Each was run
live once: Orbi's for about $0.03 and the guide's for about $0.04, all 12 conversations passing in each, and those
runs are the new recordings. What I couldn't see from here: whether the two Azure apps share one outbound address,
which would put both hosts' calls on one 60, and the feature's last promise, that a merge shows on the page with
nobody touching it, which can only be watched on the live sites. The plan said within 15 minutes; with the raw
files' five minutes and the wait, it is within about twenty, plus a round's own time, and it shows once a visitor
past the wait has started the refresh and it has ended.

What comes next is not planned: a tool for the guide and Orbi over the same report, so "what are you working on?" is
answered from the facts rather than the prompt. That is skill 4, tool design, and
[ADR 0080](../adr/0080-a-tool-when-it-improves-the-prompt.md)'s rule that a tool beats another prompt line.

Concept: *14 Reliability* in the [goal](../GOAL.md): put a slow, limited source behind a cache that serves the last
good answer with its time, wait as long as the source asks, and count the calls before trusting the budget; with *5*,
read text written for people into typed records in code, and *18*, a page made from the records the project keeps.

## F188: what a page shows while it waits (2026-12-01)

F172's cache made the report quick to serve, but a visitor still waited for it twice: first while the browser's app
loaded, and then while the app asked the host. All that time /now showed one quiet line, "Fetching the latest work.",
and an empty space under the heading, so the page looked unfinished and then jumped when the board landed. Louis asked
for a loader there, built as a control any page can use.

Three designs went to him as pictures in both themes, a skeleton that lights up, a breathing dot and a running line,
and he picked the skeleton: the outline of what is coming, its windows lighting up in turn. A skeleton has to look like
what it stands in for, so something must tell it the shape. Ant Design's Skeleton names its parts on one control,
Telerik's has the page lay out several pieces itself, and Ant's Card draws its own wait. He picked the first, so the
framework's `Loader` takes the page's words and one of three named shapes, and /now asks for `Board`. A page that
waits writes one line and draws nothing of its own.

The part I hadn't thought about before was what a loader does to someone who can't see it. Adrian Roselli's
[More Accessible Skeletons](https://adrianroselli.com/2020/11/more-accessible-skeletons.html) settled three things.
The outline is hidden from a screen reader, which reads the page's words where they stand instead of a pile of empty
boxes. I had first made the loader a status, a live region a screen reader speaks aloud, and wrote that it would be
heard once. The review caught it: a live region speaks only of what changes after the page is drawn, and the loader's
words are there from the first paint, so the status said nothing. Roselli uses none, so neither does the loader now. The motion runs only for a visitor who hasn't turned motion down. And it stops: WCAG 2.2.2 asks for a way to
pause anything that moves for longer than five seconds, so Louis picked a light that rises and falls twice and is
still by four seconds, rather than a pause button nobody would find. A test reads the sheet's three timings and holds
that sum under five.

What it cost: nothing was paid for, since nothing here calls a model, and no eval measures it. It was looked at on the
running site in After hours, flat and glass, light and dark, at 1920 by 1080 and at 390 wide, with the report's route
held open so the loader stayed up. Seven pieces lit in turn, none was still moving at 4.6 seconds, and none moved with
motion turned down. What didn't work at first: the framework's surface rule caught the outline drawn with a plain
border and background, so it is drawn through the surface tool, which reads the same theme names. And the first local
look showed every piece stacked and the hidden words showing, because the container's browser couldn't reach
Bootstrap's CDN. It was the look that was broken, not the control, and it was looked at again with Bootstrap served
locally.

Concept: *14 Reliability*, from the visitor's side: a slow answer is part of how a page behaves, so the wait gets a
designed state of its own, told to every visitor the way they can take it in, and it never moves for longer than
someone can bear.

## CL72: one terminal, and everyone who wants it (2026-12-23)

The chat in the terminal got a new look, and
[16 · Human in the loop](16-human-in-the-loop.md#cl72-a-chat-that-shows-what-you-are-answering-2026-12-23) tells what you
see and why. This part is about what goes on behind it. There is one terminal, and several things want it at the same
moment. The reply writes to it. You type on it. Ctrl+C comes in whenever you press it, on a thread of its own. The
agent's log can write a line from any thread at any time. And while you wait, a small sign turns on it.

**What you borrow, you give back on every way out.** The rich chat changes your terminal while it's open: its colour,
and in a Windows console also its mode and the encoding of its output. Putting that back at the end of the chat is easy.
The trap is the one exit that skips the end. Ctrl+C at `You:` ends the program before the usual clean-up runs, so the
Ctrl+C handler closes the screen itself. That means the screen can be closed twice, and closing it twice does no harm.

**Two events, and one of them came first.** What if you press Ctrl+C just as a reply ends? The handler took hold of the
thing that stops the reply, the reply ended and let that thing go, and then the handler used it. .NET answers that with
[an exception](https://learn.microsoft.com/dotnet/api/system.threading.cancellationtokensource.cancel), and an exception
inside a Ctrl+C handler ended the whole program. You'd see it once in a long while and never when you looked for it.

The cure isn't to catch the exception. It's to decide which of the two came first. A small object now stands for the
running reply, and a stop and the end each take its lock for a moment. If the stop came first, you read `[stopped]`, even
when the last word is already there. If the end came first, the stop says it stopped nothing, and the chat acts on that.
The same page of .NET's docs says that whatever listens for a stop runs inside the call that asks for it. So the stop is
handed to another thread, and the handler never waits for the chat. The chat lets the reply go only once every listener
was told.

The handler had a second fault: the chat never took it off. .NET keeps one list of them for the whole program, so a
second chat in the same program would have shared the key with the first. Now each chat takes its own off as it ends.

**A log that waits, and nobody who waits for it.** A log line used to land wherever the cursor was: in the middle of a
word, inside a question's box, or on the row you were typing on. Now it waits for a row of its own. In an answer that is
the end of the row, at a question it's under your answer, and at `You:` it's under your message.

There were two easier ways, and each breaks something worse. You could make whoever logs wait. But a question can stand
open all night, and then every thread that logs stands still with it. Or you could show the log at once and draw the
question again under it. Then the same payment stands on the screen twice and reads like two. So a log call puts its
message in a queue and goes on. At most it waits for a write that is going on at that moment, never for you.

A queue that only grows is a slow leak, so this one holds 100,000 characters, about a thousand lines. Past that the
oldest messages go, each one whole, and the first line you then see says how many are missing. .NET has the same choice
for its own queues, [`DropOldest`](https://learn.microsoft.com/dotnet/api/system.threading.channels.boundedchannelfullmode).
The newest lines are the ones that say how things stand now.

It has a cost you should know. You can answer a question without knowing that an error came in while you read it. If the
program is killed while lines wait, the screen never gets them. With `Agent:LogDirectory` set, the run's log file has
every line, and that is the place to look.

**A sign that it's busy, and nothing of it left behind.** A model can take a while before its first word, and a tool can
run for minutes. Without a sign you can't tell a chat that is busy from one that hangs. So in the rich chat a small sign
turns on the row where the next words will come:

```text
  > RunTests
⠹ Running RunTests
```

It says `Thinking` while the model works, and names the tool that runs, or counts them: `Running 2 tools`. A call you
said no to is never said to run. The sign comes only after 300 milliseconds, so a quick reply never flickers, and then
it changes about ten times a second. It turns only on a free row. When the model stops halfway through a line, that row
has words on it, and nothing turns.

Drawing the sign is the easy half. The hard half is its end. A timer draws each picture, on a thread of its own. If it
goes off just as the reply's next words arrive, its picture could land on top of them. So each wait is a small object
that lives exactly as long as the wait, and C#'s `await using` lets it go on every way out: the next piece of the reply,
a stop or an error. Letting go stops the timer, waits for a picture that is already on its way, and only then blanks the
row. .NET's timer has a call for that, which
[completes once all its work has ceased](https://learn.microsoft.com/dotnet/api/system.threading.timer.disposeasync).
By the time you are asked a question, the wait before it has ended, so no timer runs beside it.

The sign and the log share one lock, so neither can write through the other. A log message blanks the sign's row, stands
there whole, and the sign goes on under it. The drawing library has a spinner of its own, but its docs say it
[isn't thread safe](https://spectreconsole.net/console/live/status), and here the log writes from any thread. So the
chat takes only the pictures from the library and does the turning itself.

**What didn't work at first.** Asking a question can change the thing you ask about. The drawing library finds out
whether a Windows console shows colour by switching colour codes on, and that switched on something else too: a new line
went down but not back to the left edge. The text ran down the screen like a staircase. So the chat remembers the
console's mode, sets what it needs itself, and puts the old mode back.

The second surprise was about order. A writer in .NET keeps the encoding it was made with. If the chat took the log's
writer after the switch to UTF-8, `café` came out as rubbish once the terminal was back in its old encoding. So the chat
takes that writer before the switch, and the one it draws with after it.

The sign had three surprises of its own. The first was in the tests. .NET's fake clock, the one a test moves by hand,
doesn't wait for a timer that is just going off. On that clock a picture drawn too late could never show, so the test
would have passed whatever the code did. The tests now have a clock of their own that does wait. A test tool that is
kinder than the real thing hides the very fault you look for.

The second was about the order of two small steps. The chat first forgot that a sign stood there and then blanked its
row. When that write failed, nobody knew there was a row to blank, and you read `⠋ ThinkingAll done.` Now it forgets the
sign last, so the next write tries again. The third was a window only two cells wide. The sign filled its row to the last
cell, and a full row starts the next one, while only one row is ever blanked. So the last cell stays free, and with no
room for a word nothing is drawn.

**What was measured, and what wasn't.** The tests never sleep and hope. They make the two things meet: one starts a log
call from inside a write, and another logs two thousand messages while a question stands open. Whoever logs goes on at
once, and the question stays the last thing on the screen. A stop and the end of a reply are played in both orders.

One test leans on numbers instead. The sign's timer, the log, a reply and a closing screen all work at the same moment,
300 rounds long. No round locked up, mixed two rows or left a timer behind. The sign was also looked at on Linux, and in
a window made narrower while it turned, in a stand-in terminal, and it left nothing behind. Windows Terminal itself
wasn't resized.

Ctrl+C was tried at a question too, and it ran none of the calls. A test that played the key while the read still waited
passed, but on Windows a real key ended the read first, and the program ended. Only trying it by hand showed that. So the
chat now waits up to a second for the stop, and on Windows you read `[stopped]` at once and the chat goes on. On Linux,
and with an event a program sends instead of a key, the read keeps waiting, so `[stopped]` comes only after one more
Enter. At `You:` such an event ended the program, and the console had its old encoding back. No eval measures any of
this.

Concept: *14 Reliability*, for a program where several things happen at once. Decide which of two events came first
instead of hoping they never meet. Give back what you borrowed on every way out. And let nothing in the background wait
for a person.

---
[Docs index](../README.md) · [Learning](README.md) · [Goal](../GOAL.md)
