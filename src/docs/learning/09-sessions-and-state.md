# 9 · Sessions and state: a chat that survives a restart

> **Skill:** #9 in the [goal](../GOAL.md)'s map · **Stage:** F43.1 Durable sessions (2026-11-25), the first child of
> F43 · **Since then:** [one account, several homes](#one-account-several-homes-f2091-2026-12-28) (F209.1) ·
> **Next:** chats kept apart by tenant (F209.2)

Until this feature, a chat with louis-agent.dev lived in the API's memory. A restart, a release or the site falling
asleep ended every conversation, and the visitor's next message was told the chat was gone. In an outside comparison
with Microsoft Agent Framework, LangGraph and OpenAI's Agents SDK, that was the biggest gap: each of them keeps a
conversation somewhere a restart can't reach. This write-up says how we closed it, what it cost, and what it taught.

![Sessions and state: one seam with two stores, a turn appended whole, a chat resumed on its next message, kept 30 days idle, on MongoDB locally and DocumentDB in Azure](diagrams/09-sessions-and-state.svg)

## Before and after

Before, a session was an object in a dictionary, dropped after four hours idle or on any restart. After, the same
object is still what runs a turn, but how it opened and every finished turn are written to a store as they happen.
When a message comes for a chat the API doesn't hold, it reads the chat back, opens it again exactly as it first
opened, puts its turns back after the system prompt, and answers. On the local copy of the site we checked it by
hand: a visitor told the guide a name and a bakery, the container restarted, and the next answer was "You told me
your name is Pieter and you run a bakery in Paarl." The two model calls of that check cost $0.0036 together. Then
the same on louis-agent.dev itself, once the free cluster was deployed: a chat told the same name, the app's running
revision restarted, and the answer was "You're Pieter, and you run a bakery in Paarl.", for $0.0036 again.

The store keeps a chat for 30 days after its last message, then MongoDB deletes it by itself. Photos and PDFs are
never written down, only text. The privacy page and the trust page say so, and a test holds them to it.

## What changed

The heart of it is one seam, `ISessionStore`, with four calls: save how a chat opened, append a finished turn, load a
chat, delete one. Two stores sit behind it. The in-memory one is what tests and a developer's machine use. The MongoDB
one is what the site uses. A setting picks one when the host starts, so the session and its turn never know which.
Both pass the same contract, a set of checks written once and run against each store, so a third store later only
has to pass the same checks.

Saving follows the rule the history already had: it is append-only (ADR 0008). A chat is one document for how it
opened and one document per turn, written once and never rewritten. So no document grows with the chat. A turn that
fails half way, or is stopped, is kept too, with the tool calls it made and without its half-written answer, so the
next message's model knows what was already done.

Resuming reuses the code that opens a new chat, given the old id. That matters more than it looks. A chat opened with
a coding agent's toolsets must come back with exactly those, and the safest way to make sure is to go through the
same checks it passed the first time, not a second path that could drift from the first.

## What it cost to get right

The first draft of the resume would have opened a hole. The API's open door lets a visitor talk to the guide without
a key, and after a restart it let any unknown chat id through, so the handler could say "gone". With resume, "gone"
became "here it is", for any id, a keyed coding chat included. So the store now also keeps whether a chat came in
through the open door and as whom. A visitor's chat is let in again; a chat opened with the key still needs the key.
A test holds the keyed case shut.

The money side was the other surprise. Azure's free DocumentDB tier isn't listed for South Africa North in
Microsoft's docs, though the region's price list has free meters for it. We put the free tier in the Bicep file
anyway, with North Europe as the fallback, since a refused deploy creates nothing and costs nothing. The smallest paid
cluster would have been about R430 a month, a fifth of what the cost fixes just before this had saved.

## What didn't work

A setting that can't be read used to fall back quietly, and for the open door that is right: a door that can't read
its cap stays shut. For the store it would be wrong. A typo in `SESSION_STORE` falling back to memory would lose every
chat at the next restart without a word, so a store setting that can't be read stops the host as it starts.

Our first plan named only the privacy page as the place that talks about what is kept. The trust page said it twice
more, in a fact and in its backups line, and its table of who handles data said Azure saw no words. All three would
have gone on saying the old thing.

## What it taught, in one line each

A session is state, and state outlives the process that holds it. Resume through the same door a session first came
in by, so it can't come back as something it wasn't allowed to be. Append, never rewrite: a document per turn keeps
every write small and every failure harmless. A setting that keeps data fails loud. When what is stored changes,
search the whole site for every sentence about storing.

## What's left

A sub-session whose parent was dropped is still looked up in memory only. The plan gave only louis-agent.dev the
store; FX250 gave the framework's site the same database the same day, since a session's id is a GUID neither site can
repeat. The free cluster has no backup, and pauses after 60 days with no use. Accounts and tenants came later, on a
relational database of their own.

## FX4: a chat owns what it was sent (2026-11-25)

A thinking model ties each thinking block to everything it was sent before it: the system prompt, the tools, the
earlier messages. Change any of those, and the next request that carries the old thinking is refused with a 400 that
says the block "is bound to a different conversation". Our engine changed them in six places. Every request was
handed the engine's live tool list, so a tool the model made mid-message, an `/approve` or a `/reject`, or a tool
another chat made on the same shared engine, changed the list under an open chat. A skill reload rewrote the first
message. And since F43.1 a chat brought back from the store was given today's prompt and tools.

The fix gives the chat what belongs to it. A `Conversation` owns its messages (Fowler's *Encapsulate Collection*:
adding is the only way in) and, from its first turn, its own copy of the tools. Each copied tool is wrapped in a
`FrozenTool` (a Decorator), which keeps the description and schema it was sent with, so an approval waits for the
next chat, and refuses to run once the user rejected it, so a rejected script never runs in a chat that still lists
it. The round limit's final request finds the same copy through `TurnTools`, an ambient scope like `UsageScope`; an
async iterator hands its caller's context back at every `yield`, so the streamed turn makes the scope current again
before each step, as it does its trace span. The system prompt is written once. The replies now say a change reaches
"your next chat", so the model doesn't promise to use what it can't call.

A saved chat keeps its prompt and, per turn, a fingerprint of the tools it was sent: each tool's name, description and
schema, hashed. A resume sends the saved prompt, takes today's tools, and knows whether they moved. When they did, the
provider decides what to do with the old thinking, a Strategy chosen once (ADR 0003): ours strips it and keeps the
words, calls and results; Anthropic's keeps it and asks, on every request, for the API to drop just the blocks that
fail. Louis approved a paid proof first, and it was worth it: the plan's one-member interface couldn't have carried a
setting that rides on every request, and a first try showed Haiku didn't think at all about an easy question, so the
proof only bit once the first answer was one that needed thought. Then the same request was a 400 without
`drop_block` and answered with it, the API reporting `thinking_dropped`, for about $0.002 across three runs.

What didn't go well. The rule that a file a commit touches leaves it whole kept widening the work: Rider's rename
reached 37 files, and five tidies and CL61 came before the steps they made room for, each put to Louis or following
his first pick. A test passed before any code, which said the test was wrong: the fake model kept each request's
options by reference, so every request showed the final tool list; it now notes each request's tools as it sends
them. Some record files were written with a shell command at the start, against the rule of editing files only. And
two smaller pieces of code, the fingerprint and the Anthropic strategy, were written alongside their tests rather
than after seeing them fail; the commits say which.

What it cost: about $0.002 for the proof, on Louis's word.

Concept: *9 Sessions and state* in the [goal](../GOAL.md): what a session was sent is part of its state, and only
appending keeps it valid. And *2 Reasoning and extended thinking*: the prefix a thinking model checks, and what each
provider lets you do when it can't be kept.

## F185.2: one talk, two places, one voice (2026-11-29)

The new landing wants the guide to answer from inside a lit window on the page, while the site's own guide still
stands in its corner or its bar. Louis picked a fourth way for the widget to stand, in place: the page drops the same
`ChatWidget` in its own markup with `Layout="WidgetLayout.InPlace"`, and that panel is always open in the box the page
sizes, with no round button and no window buttons.

The talk itself needed nothing new. The kept guide (a Memento) already held the runner, the chat and the session, so
a second widget of the same identity simply takes the same one, and what the visitor typed in the window is there
when they open the corner. That is the lesson of this skill in one picture: the state lives apart from what draws
it, so a surface can come and go, or be doubled, without the talk being lost.

What did need something new was who answers. Both widgets heard the same door and the same runner, so a button's
question would have been asked twice and the guide's page move made twice. A test with two widgets proved it first,
then failed for that reason. Louis asked for a small answering coordinator in the door's folder, attached through
`Join`, with ChatRunner and the talk left on the kept guide, and with special care that an old widget can never
unregister a newer one. So the kept guide holds a line, `AnswerLine` (a Mediator, on Microsoft's in-memory state
container), and each widget holds its own place in it, an `Answerer`. The top place answers. Because a widget only
ever removes the object it holds, and never looks itself up by its identity, a page change that throws the old
widget away after the new one arrived can't knock the new one out. Tests hold it exactly once with two widgets,
through a widget going and being replaced.

The window takes over while it is on screen. A small `PlaceWatch` asks the widget's script to watch the panel with
the browser's `IntersectionObserver` and calls back across the edge; a quarter of it showing under the header counts
as seen, the rule the site's blocks reveal by. While the window answers, the site's widget folds to the corner's
button whatever its layout, so a bar never doubles the guide on one screen, and the line keeps that fold past a page
change until the visitor opens it. The starter shows all of it: its landing puts its guide in a box of its own, and
since the starter has no identity, the widget may now name none and the host's own agent answers.

What didn't go well. The worker that built step 3 met the 200-line limit on the widget's code-behind, which is why
the line went to a folder of its own, `Door/Answering/`, after a card. The starter's box looked fine in its test but
not on the page: a band is a grid whose body lays out as if it weren't there, so a flex rule on the body never
applied, and the panel filled only half its box until the band's rows were set. Only a look at the running page at
1920 and 390 showed it. And the paid test call of the guide in its new place was not made, since this container
has no model key; the starter was looked at with a placeholder key that can't answer.

Concept: *9 Sessions and state* in the [goal](../GOAL.md): one agent, several surfaces, the same session drawn in two
places with one of them in charge at a time.

## One account, several homes (F209.1, 2026-12-28)

Think of one person who looks after their own house and also helps at a company. They want one account, with one
password and one passkey, and they want to choose which of the two they're working in. That is all *tenancy* means
here: a tenant is one home or company, and a person can belong to several.

The first thing to get right is who says what. Two different things are being asked, and each has its own answer. Which
product is this? The address says, because the person reached the program at one of the addresses the host's settings
list for that product. Whose is this person, and may they use it? The database says, from the rows that hold their
memberships and each tenant's products. Nothing the caller writes counts for either, so a tenant id in a header or a
body changes nothing. A sign-in made at one product doesn't work at another.

The second thing is where the choice lives. When somebody picks a home, we keep the pick in the sign-in itself, the
encrypted cookie, beside the product it was made for. It stays there when the cookie is renewed. We didn't make it a
claim the program trusts until the sign-in runs out. The database is asked again on every request, so taking somebody
out of a company counts at their very next call. That costs a small query each time. We pay it, because a stale yes is
worse than a slower one.

The same idea shows up on the page. A switch changes the cookie, which every tab shares, and the next page is loaded
fresh so nothing of the other home stays drawn. If the one somebody is in is taken away, the refused call does nothing,
and what they had typed isn't sent to the home that comes next. They're told where they are now.

Chats aren't kept apart by tenant yet. A person sees their own chats, whichever home they're in, and keeping the chats,
tools and skills apart is the next piece of work.

Concept: *9 Sessions and state* in the [goal](../GOAL.md): a choice that outlives a request is state, so decide where
it lives, and check it where it's used. It touches *15 Safety and security* too, since a name is never a right; the
rest of that is in [the safety write-up](15-safety-and-security.md#closed-doors-and-a-second-step-f2091-2026-12-28).
The rules are [ADR 0147](../adr/0147-one-account-many-tenants-the-host-names-the-product.md)'s.

---
[Docs index](../README.md) · Related: [Learning write-ups](README.md) ·
[LouisAgent.Api](../projects/LouisAgent.Api.md#8-sessions) · [Session architecture](../specs/SESSION_ARCHITECTURE.md)
