# LouisAgent.Web — design

> **Kind:** Razor library (`net11.0`, runs in the browser) · **Path:** `src/web/LouisAgent.Web/` ·
> **References:** LouisAgent.Abstractions, LouisAgent.Choices, LouisAgent.SessionStream, LouisAgent.Api.Contracts,
> LouisAgent.Diagrams and LouisAgent.Diagrams.Engine; Markdig, Net.Codecrete.QrCodeGenerator,
> Microsoft.AspNetCore.Components.Web · **Used by:** every site: LouisAgent.Site,
> LouisAgent.SiteFramework, LouisAgent.CodeReview and LouisAgent.Starter, and Puls on its packages; the web libraries
> beside it (accounts, evals, places, docs, framework, themes); and the packs' own views under `packs/web/`
> **Also shows:** `component`, `sequence`

![The framework's web, and its parts: the chat's frame, the admin's frame, the site's parts, styles and scripts, and the seams](diagrams/LouisAgent.Web.svg)

## Purpose

This library is the framework's web: what every site built on the framework shares. That is the chat's frame, the
admin's frame, the screens a pack brings, the frame of a site's public pages and its showroom of demos. Under them
it is everything a chat needs to work the same on each site: the chat as data, the client that calls the API, a
turn's life from the first message to the saved answer, the views of a turn and of a subagent's work, markdown,
usage and currency.

A site holds what makes it itself. For now that is its colours and its brand, with its own words and pages. The
rules and the scripts of the frames are here.

Two rules let the same parts fit any site. A component only gives its elements class names, so how it looks comes
from the site's colours. And a component's words come from one `ChatText`, English by default, which a site can
replace.

*Decided in:* [ADR 0084](../adr/0084-every-site-is-built-on-the-frameworks-web.md).

## How it works

This section has eight parts, to be read in order. Part 1 is how a site says what it has. Parts 2 to 5 each
follow one person: someone who chats, someone who reads the site, someone who watches a demo, and the owner who
opens the admin. Part 6 is what a site can opt into, part 7 how it looks and moves, and part 8 the general parts
any page can use. *Structure*, further down, goes folder by folder, for looking a file up.

### 1. A site says what it has

A site never builds or registers the framework's parts itself. It names its **areas**, in one call, and the
framework does the rest. This is louis-agent.dev's, cut short:

```csharp
builder.Services.AddSiteAreas(areas => areas
    .Showroom(SiteDemos.All)
    .Focuses(Focuses)
    .Admin(typeof(AdminLayout)).Overview(count => count.Tool("SendLead", "leads")));
```

`AddSiteAreas` does three things, in this order.

**First it registers the chat's plumbing, for every site.** The settings kept in the browser (`ChatSettings`), the
store of chats (`ChatStore`), the client that calls the API (`AgentApi`), the currency (`CurrencyState`) and an
English `ChatText`. Each is registered only where the site set none of its own. The door comes with them
(`GuideDoor`). It is how a button anywhere on a page reaches the site's chat: the button asks through the door, and
the chat, listening, opens and sends the question. A button may also only open the chat, as a header's "Ask Orbi"
does with `OpenAgentButton`, and then nothing is sent until the visitor types. The buttons are the framework's, and
any site may draw them, so every site gets a door, and a press always has a chat to reach when the site has one.

**What remembers something of a person is kept per view.** A view is one showing of the site's pages. In a browser the
page is the whole program, so there is one view, and a reload starts it all again. An app that shows the pages in a
web view is different: the program carries on, and each time its page loads it opens a new view. A page the API's host
draws first, before the browser has the app, is a view of its own too. So the chats and the keys, the API client, the
currency, the door and the guide kept across layouts are made once for each view. So is the chat portal's handoff
(`ChatHandoff`), which holds a draft until the chat takes it, and so is the admin home's one ask for a refused key
(`AdminAccess`). The showroom's two are as well, which windows show which agent (`AgentWindows`) and whether the guide
is talking (`GuideActivity`). .NET calls that *scoped*.

It is so for two reasons. The first is that per view keeps things apart in the program's memory, so a draft nobody
took, or a key that was only held there, is gone with its view. It keeps nothing apart that was saved. A saved key
lies in the browser's storage, and every view that shares that storage reads it, so all of an app's views do. That is
also how a reload still finds its chats. The second reason is that the store of chats reads that storage through the
script runner, the part that runs the page's JavaScript, and in a web view each view has a script runner of its own. A
store kept for the whole program couldn't take one, and .NET refuses to build it.

What is the same for everyone, such as the words, the demos and the list of areas, is still made once for the whole
program (*singleton*). A site that registers a part of its own follows the same line: nothing it makes once for the
whole program may take one of these.

A site may bring one of these parts itself, such as settings that draw a card's answer as a bubble too. It registers
it with `AddScoped`, before `AddSiteAreas`, which then keeps the site's own. `AddSiteAreas` reads what the site
registered before it, and a part that is there for the whole program, or made anew each time it is asked for, stops
the site at start-up. The message names the part and how it was registered, and says to use `AddScoped`. A part under
a key is left alone, since the framework never asks for one by a key.

A web view is also why the library asks for no browser-only package. `Microsoft.AspNetCore.Components.WebAssembly` is
the package a program running in a browser is built on, so neither this library, nor the web libraries beside it, nor
the packs' views name it or get it through another. A website names it in its own project. Nothing has to be switched
on for a turn's events to arrive one at a time, since a browser
[streams a reply by default since .NET 10](https://learn.microsoft.com/en-us/dotnet/core/compatibility/networking/10.0/default-http-streaming).

**Then it registers each area the site named.**

`Chat()` adds the chat portal's handoff. That is how a Review or Ask button on an admin screen reaches the chat:
it opens the site's chat with the words as a draft. It can't send them, so the person always reads the prompt and
sends it themselves.

`Admin(layout)` adds the admin's frame, its home and its pages. Part 5 explains them.

`Showroom(demos)` adds the demos and the demos' windows. Part 4 explains them. The guide's door and the guide kept
across layouts come with every site, whatever areas it names.

A library adds an area of its own through `Add`. The accounts' `Accounts(layout)` does that. An area may also bring a theme, a look the site can wear, in its `Theme` slot. Part 7 explains themes.

An area named twice counts once.

**Last, it keeps one record of what the site has.** `SiteAreas` is registered once. It gives the router its page
assemblies, it gives the admin's shell each area's admin links, and it lists the themes the areas brought, in the
order the site named them, the first one being the site's default. Beside it goes `SitePageAssemblies`, a record of
the API's contracts that names the same page assemblies, so the site's host draws the pages a package brought for a
search engine, as it draws the site's own, without the host being told of the package
([LouisAgent.Api](LouisAgent.Api.md)).

Three libraries beside the framework's web add areas this way too: `.Places(home, site)` for every place's address
([LouisAgent.Web.Places](LouisAgent.Web.Places.md)), `.Docs(address)` for where a page's doc links lead
([LouisAgent.Web.Docs](LouisAgent.Web.Docs.md)), and `.Framework()` for the framework's own pages
([LouisAgent.Web.Framework](LouisAgent.Web.Framework.md)).

`Focuses(f => …)` names the part of the site each page is. A page's part is the longest address that matches it,
compared by whole segments, and the default when none matches. The guide's widget sends that part with every
message.

`SitesNameTheirAreasTests` holds the rule that a site names its areas this way. The code is in `Components/Areas/`,
and the focuses' builder in `Components/Areas/Focuses/`. The rule it builds, `SiteFocuses`, is the shared contract's,
in `LouisAgent.Abstractions`' `Sites/`, so the site's API asks the same rule the widget does.

*Decided in:* F127.6, F127.7, [ADR 0120](../adr/0120-nothing-is-hand-wired-from-the-framework.md).

### 2. Someone chats: one message, from start to finish

#### The frame around the chat

`ChatShell` is the whole chat: the sidebar, the phone's top bar, the messages, the message box, search, the toast
and the work panel. A site writes a small page with its addresses and fills the frame's **slots**: `Logo`, `Views`,
`Profile`, `Background`, `Empty`, `ViewContent` and `UsageLine`. An empty slot leaves no gap. With no `Empty`, a
new chat is just the message box.

The site also says how a session opens (`OpenSession`), since the toolsets it asks for are its own. The frame hands
it what it knows, the voice, the place and the time zone, as a `ChatOpening`.

A site can reach into the frame for two things: to put a draft in the message box, and to say something is coming
soon.

On a site with accounts the sidebar's foot also says where the person is. Somebody with more than one home or company
reads "You're using X." there, above the settings, with a link to switch. Whoever may open the admin finds a link to it
in the same place. The profile menu offers both too, but neither every site nor a phone draws that menu.

Someone who just changed homes or companies is told so once, on the page they land on. `ArrivalNotice`, in
`Components/Arrival/`, asks for the words after its first draw, puts them in a `Notice` and gives that the focus, so a
screen reader reads it out. In the chat it stands above the messages. It stays there until the person closes it, sends
something, or the chat has news of its own, since by then they have moved on. A page without the chat, such as the
starter's landing page, draws the same control at its top.

What the frame keeps that can be tested without drawing it is a plain class in `Shell/`: renaming a chat, this
browser's settings, choosing a language, a chat's costs. `ChatShell` holds these and only passes them on.

#### What happens when a message is sent

![Sending a message: ChatRunner opens the session the first time, applies each event to the turn, redraws the page and saves the chat](diagrams/LouisAgent.Web-diagrams-2.svg)

Follow one message through four steps.

**One runner holds the chat's life, and one player plays each turn.** `ChatRunner` holds what every chat page does
with a message. It keeps the draft and its attachments, and the page the visitor is reading when one is set, which
is sent once and then forgotten. It opens the session on the first message, adds the turn, can stop it, and puts
errors in the app's own words, through `ChatWords`, which also writes a new chat's title. The answer itself it hands
to `TurnPlayer`, which plays the stream's events into the turn and saves the chat when the stream ends, however it
ends, telling the turn's end once.

A turn can end waiting on calls the host's policy asks about. Each `approval_request` becomes a `PendingApproval` on
the turn, kept with the chat, and `TurnView` draws an `ApprovalCard` for it, the tool and what it would be called
with, and its buttons: Approve, Approve for this chat, which lets a later identical call in the chat run unasked,
and Reject. A call asked about every time gets no button for this chat, only Approve and Reject. The event says so,
with `each_time`, and the card has to remember it, since `GET .../approvals`, below, doesn't repeat the mark. So the
`PendingApproval` keeps it as `EachTime`, saved with the chat, and after a reload the card still shows two buttons.

A press goes to `ChatRunner.AnswerApprovalAsync`, which sends that one answer by its name through
`ChatApprovals` and the API's record route, and runs nothing. A refused answer, a stale button among
them, says why in the notice and the request still waits. Once the API says no request waits, the runner adds a new
turn and hands the API's continue stream to the same `TurnPlayer`, so the turn the answers send is played exactly as
a message's is. The chat page wires the buttons; a site's widget, whose visitor is never asked, doesn't.

Each request has a state, `ApprovalState`: waiting, approved, approved for this chat, rejected, or written over. The
last is what the person's new message does to a set not every request of which had its answer. The engine rejects
the whole set and says so first on the message's stream, an `approvals_written_over` event naming each request, an
answered one too. The chat marks exactly those, and only when the event arrives (`ChatApprovals.WriteOver`, from
`TurnPlayer`), so a message the API refuses, or a typed command, which cancels nothing, leaves the cards as they
were. A written-over card says "Not answered. You wrote instead." with no buttons, the state is saved with the turn
so a reload shows the same, and an answer to a request no longer waiting sends nothing.

The browser never keeps a decision of its own, though: what it saved is only what it last showed. When the chat page
opens a chat, after an answer the API refuses (a stale card), and after an answers' turn that couldn't go on, the
runner asks the API where each request stands (`GET .../approvals`) and shows every card as the API holds it
(`ChatApprovals.ShowAsTheApiHoldsAsync`). So an answer the API kept before a reload shows on its card, and a set the
API waits on again, after a failed turn or an API restart that lost a half-answered set, shows its buttons again.

The API won't say while a turn runs, since the chat is changing under it, and answers 409. That passes when the turn
ends, so the runner asks again: after a second, then two, four and eight, then every ten seconds, for up to two
minutes (`BusyBackoff`, Microsoft's Retry pattern with exponential backoff). Only that busy answer is asked again. A
chat the API let go (404) or a network that failed is asked once, and its cards stay as they are, and so do they when
the two minutes run out, until the next answer or message brings the API's word. The chat draws at once while this
goes on, and a card changes only when the API answers. One asking runs at a time: opening another chat, or a new one,
stops the asking for the one before, so a late answer never lands on the wrong chat. Leaving the chat page stops it
too: the shell's `DisposeAsync` lets the runner go, and the runner lets its approvals go, which cancel the asking and
dispose its cancellation source.

A skill the agent made in a turn comes as a `skill_drafted` event, which becomes a `DraftedSkill` on the turn, and
`TurnView` draws a `SkillCard` for it, its name and what it does, a line saying to read all of it first with
`/skills <name>`, naming its version by its short hash, and three buttons: Approve for every chat, Only this chat,
and Reject. Until one is pressed no chat can use the skill. A press goes to `ChatRunner.DecideSkillAsync`, which
sends the decision by its name, with the hash the event carried, through `ChatApprovals` to the API's decision route,
the same one the typed
`/approve` and `/reject` take, and plays no turn: the agent hears of it on the next message. Both kinds of card say a
refusal the same way, through `DecisionSent`, so a stale button or a decision taken elsewhere shows why in the
notice.

Every turn the API ends says why it stopped, a cancelled one too. So a stream that closes without that has been cut
short, and the player says so on the turn, with how long it ran, instead of passing it off as a whole answer.

While the answer streams, the player raises a redraw at most every 50 ms and always draws the last update. The last
update matters. Without it, an update that comes just after a redraw would wait for the next event, which can
be half a minute away while a tool runs. The page would sit behind and then seem to print everything at once.

**One client calls the API.** `AgentApi` is the only code that calls it. It opens a session with its toolsets,
role, place and time zone. It streams a message's events over SSE. It stops and deletes sessions, and it reads
the toolsets, the rates and the other GETs. Components never touch `HttpClient`.

**A visitor's chat carries its secret.** The API answers a chat only to whoever opened it, and a visitor, with no key
and no sign-in, proves their chat with the secret the API sent back once as the chat opened
([ADR 0138](../adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md)). `ChatSecrets`, which `ChatSettings`
holds beside the keys, keeps each chat's secret by its session. `AgentApi` asks it by each request's address, as it
asks for the key, and adds the `X-Chat-Secret` header to a call to that chat and to no other. The secret comes in
where a chat does: `CreateSessionAsync` keeps the one in the created reply, `ChatStore.Open` makes the new chat
holding it so it is saved with the chat, and the store keeps every saved chat's as it reads them back. A chat opened
with a key or by a signed-in person has none, and needs none. A chat saved with no secret, or one whose secret is
lost, gets a 404 on its next message, so the runner marks it ended: it can still be read, but not carried on. The
secret lives in `localStorage` like the chats, so a script injected into the page could read it; that is what any
chat kept in the browser risks.

**A call that isn't found may be about where the person is.** On a site with accounts a person works in one home or
company at a time, and one can be taken away from them while a page is open. The server then answers their next call
with a 404, the same as for a chat it let go. So `AgentApi` asks `IAccountAccess`, the seam part 6 tells of, which of the
two it is. If it's about the chat, everything goes on as above. If the home or company is gone, the person is on their
way to choose another, and what they wrote for the old one goes nowhere. The call isn't sent again, no other call leaves
the page (`IsChoiceGone`), and the chat takes no more messages. `TurnPlayer` takes the refused words out of the chat
before it is saved, and marks the chat as left, so the next page doesn't open it. The words aren't put back in the box
either, and the guide in the corner, which asks a question again when its talk is gone, doesn't ask this one. An admin
route is never asked about: it answers whoever runs the host, whatever home they chose.

**The stream becomes a turn.** `TurnStream` folds the API's events (thinking, text, tool calls, usage) into the
`Turn` and its `Block`s, which is what the page shows. A sub-session's events go to its `Delegation`, so a
subagent's work appears inside the turn that called it. An asked agent's answer reaches the model inside a frame, and
the card shows the agent's own words, with the frame and the line under it taken off. `WorkStatus` and `RolePhases` say what the subagent
is doing, and `SubagentAnswer` splits its turn into its work and its answer.

**The views draw the turn.** `TurnView` and `BlocksView` show one turn: the message, thinking that folds away,
text and tool cards. `DelegationCard` shows a subagent's work, live, with its cost. `MessageList`, `Composer`,
`ComposerButtons`, `ChatUsageBar` and `Notice` are the chat pieces both apps lay out, with slots for an app's
own parts.

**A budget's warning sits in the answer.** When one of the site's budgets that is the visitor's own passes a
warning, the API sends a `budget_warning` event, and `TurnStream` keeps its words on the turn, the newest in place
of an older one, while the answer's blocks go on around it. `TurnView` draws it as a `Notice` under the answer,
above a stop or an error. A finished turn keeps what it drew, so closing the notice lets it draw once more without
it. The close isn't saved with the chat: a reload shows the warning again, as it shows the turn's error.

**A budget that asks lets the chat go on.** When a turn stops at one of the site's budgets that asks to go on, the
API ends it with a `budget_ask_error`, and `TurnStream` marks the turn as asking (`AsksToGoOn`) beside its error's
words. The runner then hands the turn to `ChatAsks`, which checks quietly where the chat's ask stands, through
`BudgetAskWatch`: at once, then every 15 seconds while the chat waits for the site's owner, for up to 15 minutes.
Each answer it reads is kept on the turn (`Ask`) and the page redraws. `TurnView` draws it with `BudgetAskNotice`
under the stop's words: a Go on button, a quiet line while the site's owner hasn't answered, or the owner's no. A
finished turn keeps what it drew, so a new answer lets it draw once more. Every chat with a runner, the chat shell,
the widget, the guide's bar and the showroom's live chat, hands its `MessageList` the runner's `CarryOnAsync` as Go
on, and a recording hands none. The owner's own chat reads "go on" at once.
A visitor's reads "waiting" until the owner answers, then "go on" or "refused". An answer the API couldn't give
changes nothing and is read again next time. The answer isn't saved with the chat, since it is only true while the
chat is open, and a new turn ends the check. So when a reload takes the chat up again (`ResumeAsync`) and its last
turn asks to go on, the check starts again and reads the answer from the server. After 15 minutes the chat stops checking. An approval after that still
lets its next message go on, because the check on the server knows.

Going on takes two calls. `ChatRunner.CarryOnAsync` asks the API for the chat to go on, which grants the owner's own
chat one more of its limit and allows a visitor's once it was approved. Then it starts a turn with no words of the
person's own that carries the answer on (`carryOn` in the message's body). The stopped turn no longer offers to go
on. Refused, the chat's notice says it can't go on yet. The chat's three calls to the budgets, the visitor's day
among them, are `BudgetApi`, a client of that one area over `AgentApi`.

**A full chat offers a new one.** A visitor's chat takes a set number of messages, each of a set length, and the API
refuses one past either. The turn then keeps why (`Turn.Refusal`), which `MessageRefusals` reads from the reply, and
the runner puts the words and the files back in the box, before anything the visitor wrote since, so nothing typed is
lost. A 429 on a message, of the API's own kind (`ApiErrorKind.RateLimit`), means the chat has had its messages. The day's cap is a 429 too, but
it only ever answers the opening of a chat, where there is no turn to keep it, so it shows as a notice and never gets
the button. The guide's bar shows that notice over its box, as the corner's panel does, and stays open until the
visitor puts it away or sends again. A 429 from a proxy or a gateway in front of the API doesn't name that
kind, so it stays an error like any other.

For a full chat, `TurnView` shows the API's words with a Start a new chat button. The control is `FullChatNotice`. It
draws the button only where the chat's owner says what it does (`StartNew`), so a recording shows the words alone. On a
chat page the button also goes to a new chat's address, since the old address still names the full chat. The button
leaves the chat (`ChatRunner.StartNewChatAsync`) and sends nothing by itself: the refused words wait in the box, and the
visitor's next send opens the new chat. The refusal is saved with the turn, so a reload of a full chat still offers the
button. A chat left that way is marked (`Chat.LeftForANewOne`), so `ResumeAsync` doesn't bring it back, nor an older one
behind it.

After a message that was too long the chat goes on. The next message takes the refused one's place, and carries the
page's text again, since the refused one never delivered it (`KeptGuide.PageSentFor`).

#### An answer can hold more than words

**A card, or a set of choices.** The site pack has two tools for this, `ShowCard` and `Offer`. They draw nothing
themselves. The chat reads each call and draws it, also when the agent's work is hidden. A card is drawn as the
diagrams library's ticket, held inline with its styles kept to itself. The card hands the ticket the theme's
colours, the pane's fill for its paper, the hairline, the words' colour and the agent's violet, so it is drawn on
the theme's surface, and its own style follows the page's Dark and Light switch. An offer's choices are drawn as buttons. An
answer's cards go under its words, whatever order they were called in. An offer and a form carry the answer's words
in their own call, its `answer`, and the chat draws those words at the call's place among the answer's text, so they
read first and the cards follow them. A model sometimes writes that answer as text too, beside the call: the text after
the turn's last call that did other work, a refused call not counting, often in other words. When at least six in ten of the shorter one's words are
in the other, it is the answer said twice, and only the one with more words is drawn, the call's on a tie, so the
visitor reads it once. Otherwise both are drawn, the text first, so nothing the model wrote is lost. The rule is
`AnswerBeside`'s, in Abstractions, which the evals' transcript asks too. The guide's caption reads the same words, so its bar says what the offer said.

A click on a choice goes up to the chat that owns the runner, which sends the choice's label as the visitor's
message. Each turn is handed the next one's words as its answer, and a finished turn draws again when it gets one.
That is how a turn's cards fold to the one chosen. A failed call draws nothing: the pack's refusals start with
"Error".

**Another agent's answer.** The guide can ask another agent with `AskAgent`. The stream then gives the call that
agent's session, taken from the nested `message_start`. A window on the page can say which agent it shows. The
guide's widget hands such a window an ask to its agent, a `WindowAsk` with the secret of the guide's chat. The chat
the ask opened answers to that secret, so the window's `WatchedAsk` builds its chat holding it and the visitor
carries on there. That marks the call as shown in a window, so the guide's chat draws one line instead of the talk,
and the widget tells the window each time the stream moves on. On a narrow
screen the window is brought into view and the guide folds to its head.

The windows also hear where the guide goes on the visitor's page. When the guide shows a place on the page the
visitor is on, the widget tells the windows that place and its turn, the place itself being turn one, through
`AgentWindows.Turn`. A recorded talk that is that place plays that turn. A place on another page is gone to first,
and nothing on the page being left hears it. `GuidePlaces.TurnOf` reads the place and the turn from the address.

The showroom's live chat is such a window. It watches the ask as one turn: the visitor's words and the answer, its
blocks shared with the guide's stream, and the agent's tool calls handed on once each. Once the ask ends, it holds
a chat on that agent's own session, so the visitor carries on there.

#### Around every chat: its cost, its safety and where it is kept

**The cost is shown.** `TurnUsage` and `UsageFormat` show a turn's tokens and cost from the API's usage event.
`CurrencyState` and `CurrencySwitcher` show the cost in the browser's chosen currency, from the API's rates.

**What a model writes is made safe.** `Markdown` is the one Markdig pipeline. Raw HTML is shown as text. Links are
only `http(s)` and `mailto`. Images load only from the shops' own image hosts, or when a tool gave that exact image
in the same turn. So a model-written image can't send the chat's data elsewhere.

**Nothing is kept on the server.** `ChatStore` keeps chats in the browser's `localStorage`, each visitor's chat with
its secret, and the API key and the admin key there too. On a site with accounts a sign-in does what the two keys did:
no call carries either, and the ones from before there were accounts are taken out as soon as the page knows of them.
The sidebar's settings have a field for the API key only once it's known that there are no accounts.

#### The same chat, in a corner of any page

`ChatWidget` is a chat any page or layout drops in with one tag, `<ChatWidget Identity="…" />`. It is a button
folded in a corner and a panel with the chat's own message list and composer. It has a runner of its own, opened
as the identity named. A site with no identity of its own leaves the name out, and the session opens with none, so
the host's own agent answers; the API is sent no identity at all, never an empty name. Its chats are kept under a
key of their own, so a site's chat page never lists them. Its
words (the title, the greeting, the placeholder, the button's text and labels) are parameters. A site's frame has
a `Corner` slot made for it.

The widget knows the page. A script module beside it reads the page's address, title and main text when a message
is sent, and the runner sends them with the first message written from a page. So the guide answers about what
the visitor sees.

The widget's talk outlives the widget. Every site keeps one guide per identity for each visitor, and one for the
widgets that name none (`Widget/Door/GuideKeeper`): its runner with the chat and the session, whether its panel
is open, and the page its last message came from. A move to a page in another layout throws the widget away and
builds another, and the new one takes that guide over, so the talk carries on, even in the middle of an answer. A
reload of the page throws the whole app away, so there the widget reads the browser instead: when it starts, its
runner takes up the newest talk saved under the widget's key, unless that talk has ended or was left for a new one
(`ChatRunner.ResumeAsync`). The talk shows again, and the next question goes to the same session. The API keeps a
session only while it runs, and lets one go after four idle hours, so that session may be gone. Then the message
comes back as not found, the widget drops the old talk and asks the same question again in a new session, with the
page's words once more. The visitor gets an answer either way. What
is lost then is what the agent remembered of the old talk.

The same widget can stand four ways, and a site picks one with its `Layout`: in the corner, docked beside the page,
as a bar at the foot of the page, or in a place of a page's own. The engine underneath is the one it always was.
The runner, the door, the page that travels with a message and the tool calls stay the widget's, and only what it
draws differs. What each layout adds to the widget's classes is known in one place, `Widget/Layouts/WidgetLook`,
so the markup never works it out.

Docked, the widget is a panel in a place its page gives it, such as the docs layout's right column. It stays closed
until something asks, through the door, and its close button gives the place back. It has no minimise or maximise
buttons, since its size is its place's. It is Bootstrap's responsive offcanvas: from an extra-large screen it stands
in its place, and below that it slides in from the side, with a button in the lower-right corner to open it that is
drawn only there. That button is the agent's own way in on a narrow screen, so it shows who it is: a quiet pill on
the page's ground with the theme's line, 48 high, the agent's orb 28 across and the words the site gives it as
`ButtonText`. Whether a layout's folded button wears the orb is a question `WidgetLook.ButtonWearsMark` answers, and
only docked does; the corner's button keeps its chat glyph and its glow. A header can open the widget too, with
`OpenAgentButton`, through the door part 1 tells of. That button wears the orb before its words, 20 across, in the
button's own gap.

In place, the widget is a page's own part. A page drops a second `ChatWidget` in its markup with
`Layout="WidgetLayout.InPlace"`, inside a box it sizes itself, and the panel stands there always open, filling that
box, on a phone too. It has no round button, no close and no minimise or maximise, since its size and its place are
the page's. The theme draws it as any card. `WidgetLook.IsAlwaysOpen` and `HasCloseButton` say so, beside the
question of the window buttons.

Two widgets of one identity on one page share one kept guide, so what the visitor typed in the page's place is
there when they open the site's own widget, and the other way round. But only one of them may answer. Both hear the
same door and the same runner, so without a rule a button's question would be asked twice and the guide's page move
made twice. The kept guide holds a small line of the widgets that may answer (`Widget/Door/Answering/AnswerLine`),
and each widget joins it through `KeptGuide.Join` and holds its own place in it, an `Answerer`. The place at the top
answers, and only its widget passes the door's questions and the runner's moves on. The first widget answers, as a
lone one always has. One that comes later waits just behind it, so when the site's widget goes on a page change,
the newer one answers next. Since each place is its own object, a widget that goes takes out only its own place: an
old widget can never let a newer one go. This is the Mediator pattern, on Microsoft's in-memory state container.

![The guide in the page's place answers while it is in view. Scrolled away, the site's own guide answers again, as a small button](diagrams/LouisAgent.Web-guide-in-place.svg)

The widget in place takes the answering over while its place is on screen. Its `PlaceWatch` asks the widget's
script module to watch the panel with the browser's `IntersectionObserver`, and the module calls back when that
changes. The place counts as seen once a quarter of it shows under the site's header, below the 96 pixels the
header takes, the same rule the site's blocks reveal by. In view, its answerer takes over; scrolled away, it lets go and
steps to the back of the line, whether it answered then or only waited. So the place that took over most recently
and still shows answers, and when none shows, the site's own widget does. That holds from the start too: the
browser's watch calls back as soon as a box is watched, so a guide in place that loads below the fold lets go at
once and waits behind the site's widget until it is scrolled into view.

While the guide in place answers, the site's own widget stands as the corner's folded button, whatever layout the
site gave it, so a bar is never the guide twice on one screen. The line keeps that fold past a page change, and when
the place scrolls away the site's widget stays a small button until it is opened. `WidgetLook.On` gives every
layout but in place the corner while the guide is folded, and opening the widget, or asking it anything, unfolds it.

There is one more way the fold goes, and it is the guide's own doing. An answer can show a place, and the place may
be far down the page or on another page, so the guide's own move takes the widget in place out of sight. A visitor
left with a folded button would see the place lit and no answer beside it. So when the widget that answers lets go
or goes, its `Answerer` asks one thing first: did the guide's last answer show a place, one it has not followed
yet? If so it tells the line, the line tells the kept guide, and the guide opens as the site placed it, a bar with
its caption or a corner's open panel. One answer is followed once. Back at the place the guide folds again, and a
visitor who then scrolls away on their own, with no new answer, keeps the small button.

A click on a piece of the page asks the guide as well, and it goes the way a button's question does. Every widget
brings a click watch of its own, and the page is listened to once for them all. The watch's script keeps each
watch in the order it came and tells the newest, so the widget that hears the click may not be the one in front
of the visitor. A widget that goes, as the lit window does when the visitor follows a link to another page, hands
back the ticket it was given, and the script only takes that watch off its list. A widget can go while its
watch's start is still on its way to the page, so it keeps the start itself, waits for the ticket that comes,
and hands that one back. The widget that stays is told
the next click, and the page is let go when no watch is left. The widget that hears a click
hands the question to the line through its `Answerer`, and the widget that answers
takes it and opens, as it does for the door. The piece the visitor picked is kept with the guide, on `KeptGuide`,
and not on one widget. So its chip stands on whichever widget is drawn where the visitor is, and the next message
typed there still carries it.

A box on a page is short, and an answer that ends in choice cards can be taller than it. The message list follows
an answer to its end, as every chat does, with one stop: when the last answer ends in choice cards, the list goes no
further than that answer's first line. So in a short box the visitor reads the answer's words first, with the
cards under them, and in a box that holds the whole answer nothing changes. The rule is in the list's own script,
`MessageList.razor.js`, so every chat built on the list keeps it.

In the corner and docked, the open panel's head wears the agent's orb before its title, 22 across, with the title's
first letter on it, as the bar's orb has. `Orb.InitialOf` gives both that letter, so the bar and the head agree.
These orbs on a button and in a head stand still, with their rings hidden, since they are a mark and not an agent
at work, and a screen reader skips them, since it already hears the words and the panel's label.

The bar (`Widget/Bar/AgentBar`) is
centred at the page's foot, at most 960 wide and a full pill round a ball of 68 with 14 of room, the ball setting its
height, drawn as a bar that
floats (those two measures are named once on the bar, `--agent-ball` and `--agent-air`, and a phone sets them to 52
and 10): the theme's dock under a
field's drawing, with the shadow of what floats. Under it the page's content fades away into the bare page, a
strip the frame lays at the screen's foot, so nothing passes sharp behind the bar. In it sit the agent's orb, a line of what the agent is
doing, and the box. A press on that line lands in the box. Over the bar stands the agent's last answer, or the
whole talk when the visitor opens it.

The bar starts closed, as the orb alone, and opens only while one side needs the other. It opens while the visitor
holds it (they pressed the orb, which puts them in the box, or they are in the box), while they are writing or
have picked a piece of the page, while the guide is answering, and while an answer or the whole talk stands over the
bar. Three seconds after the visitor leaves the box, with nothing else holding it, it closes again, and a second
press on the orb closes it at once, putting away the answer that stood over it, unless the guide is still answering.
The row sits in a dock that draws in to the ball in the middle of the bar and opens out from there, one short move.
A site picks whether the bar opens on a press of the orb or under the pointer, through its areas builder,
`.BarOpens(...)`. Under the pointer, only the orb itself opens it, so reaching past it for a chip leaves things as
they are, and the pointer leaving the whole dock lets it go after the same three seconds.
A closed box is out of reach of the keyboard too, so no one tabs into words they can't see. The rule is one small
record, `BarFacts`, and its `Open`.

A site may stand something in the empty room on each side of the bar, such as its name and a note. It wraps its
widget in `BarSides` (`Widget/Bar/Sides`), giving a start and an end. They reach the bar through Blazor's cascade,
so the widget between them carries nothing for them. The bar hangs them on the edges of the dock that holds its
row, level with it, so they sit beside the orb when the bar is closed and ride out with the box as it opens, and only
on a screen at least 1440 wide. On a narrower one they stand aside rather than crowd it. The note on the right
can be the framework's `BrandNote` (`Controls/Brand`): a line with a link under it, its mark before its words.

The orb (`Widget/Orb`) is a general part of its own: a disc with five states, and the agent's mark on it, which
the bar makes the first letter of the agent's name. The disc is the theme's mark, drawn from the mark's fill, its
gloss and its ink, so it is a silver disc with no theme named, a ball of violet glass in the glass theme and a flat
violet disc in the flat one. Idle it breathes. Listening, its ring is in the visitor's colour. Thinking an arc goes
round it, showing rings go out from it, and speaking it pulses. Which state it shows is a rule, `OrbStates.Of`,
that reads only what the chat says of itself: a place the agent just showed, then whether it is streaming, then
whether the answer's words have come. Only when the agent is doing none of those does it listen, while the visitor
has words in the box or holds a piece of the page they picked. So the orb never shows a state the agent isn't in.
The ball is 68 pixels across with 14 of room on every side, which makes the bar 96 high. Its rings keep close to the
disc in every
state, and the bar's row cuts whatever glow would still reach past its edge, so the orb's light stays inside the
bar.

While the agent waits, questions stand over the bar as chips, one of them drawn bright. A site names its own once
through its areas builder, `.Suggestions(...)`, as it names its other parts, and the first it names is the bright
one. A chip asks its question through the widget, and the chips end with "or type your own", since a chip is a
shortcut and never the only way in. Before anything is asked the chips are the site's. Once there is a talk they
follow it: the agent's own ideas come first, up to three of the choices it last offered, its suggested one first and
bright, and the site's questions fill the places left, up to five chips. That rule is `AgentChips.Of`. The chips
step aside while an answer or the whole talk stands over the bar. They stay drawn then, folded to no height and out
of reach, so they ease away and back and never pop. On a phone they are one row that scrolls sideways.

While the bar is closed, the chips leave their row and take six places round the orb: the first over it, the next
two over the site's name on the left and its note on the right, the next two under them, and "or type your own"
under the orb, each on one line. The bar stands higher by a chip then, to hold that lowest one. The chips are their
own part, `BarChips` (`Widget/Bar/Chips`), which draws them and holds their styles; the bar decides what they are
and whether they show.

The bar is fixed over the page, so the page can't see how tall it stands. The bar's own module tells it, as a
variable on the page, `--bar-room`: the distance from the top of the bar, with whatever stands over its row, down
to the screen's foot, and a little air. While the bar is closed on a wide screen the chips stand round the orb and
not over the row, so there the room is measured from the chips' own top, or the row's if that is higher. A frame that holds the bar keeps that room free at its foot, so no page
ends under it. The room never drops under the resting bar's with its chips, so a page doesn't shift each time the
chips step aside, and it is never more than 45% of the screen's height, so a long answer over the bar can't take
the page away.

Every answer with something to say stands as a caption (`Widget/Bar/Caption/AgentCaption`), from its first words
on, while it is still coming in. A caption is a card 400 wide with two sides, drawn as a pane that floats. The front has the agent's
orb and name, what the answer cost, a close, the answer's words, the question the agent asked over its choices,
and the choices as pills, the suggested one bright and a choice's why as its tip. The pills wait until the answer
is whole. Under them is a way into the box, and two quiet links: to the card's other side, and to the whole talk.
Whether an answer is a caption, and what it holds, is asked of a small record beside it, `Captioned.Of(turn)`. An
answer with no words of its own says what it asked over its choices as its words. One kind of answer is no caption:
one that went wrong, asks with a form, or drew a card. A caption holds words and choices only, so such an answer
opens the whole talk by itself, where those are drawn. The close puts an answer away until the next one comes, and
the chips come back.

A choice the visitor writes in their own words is a pill that puts them in the box, and so does the way in under
the choices. Neither names the box by its id. A page can hold another chat's box with the same id, as a demo's page
holds the business's own chat, and a label that named the id reached that one. So the caption asks the bar, and the
bar asks its own box, which has a way in of its own (`Composer.FocusAsync`).

On a wide screen, from 901 wide, the caption's module decides where it stands. An answer that showed a place
stands beside it: to the right of the place where the screen has room, else to its left, else under it. The
widget's script leaves a mark (`data-lit`) on the place it lit, which stays after the spotlight fades, and says so
when it lights another, so a caption that already stands moves there. An answer that lit no place stands the same
way beside the piece of the page the visitor chose to ask about, when one is chosen. When that place has a card
beside it, the caption takes the card's place instead: where the card stands, as wide as it and with its corners,
and as tall as its own words, so a short answer leaves no empty stretch. The card is the piece of the page straight after the place, or else the one straight before it,
and it counts only while it lies flat and shows between the header and the bar. While a caption stands beside
a place or in the place of the card beside it, the place keeps a quiet ring, the spotlight's own ring left on with no dim, so the two read as one. A
caption with no place to stand beside (none lit or chosen, a place as wide as the screen, or one scrolled off)
stands at the bar's left, beside the orb, where the screen has room for it. Only where it has none does it stand
over the bar, and then the page makes room for it as the paragraph above tells. On a phone, up to 900 wide, the
caption always stays over the bar.

The caption follows its place. It is placed again when the page scrolls, when the screen changes size, when the
caption itself grows with its answer, and frame by frame for a moment after a place is lit, since a place just lit
may still be moving, as a window coming forward on a deck is. When a place is lit after the caption already stood
somewhere, it glides there over half a second, and a visitor who asked for less motion gets the move alone. The
module's mark on a caption it has stood is an attribute of its own (`data-stands`), never a class: the page writes
the caption's classes again whenever they change, as when it turns over, and that would wipe a class the module
had added.

The caption also moves as it comes and goes. While an answer is still streaming when its caption first draws, its
words come at a steady pace and not in the bursts the model sends them in. About thirty times a second the caption
asks `WordPace` (`Pacing/` in the shared `LouisAgent.SessionStream`) how much should show: about 90 letters a
second while little is waiting, and with more waiting fast enough to show it within a second, so the pace grows with
what is waiting and never jumps, and faster again once the answer is done, so the last couple of hundred
letters show in about a second and a quarter. An answer already done when its caption draws, as after a reload, shows
whole at once. So does one the server already paced: when the engine's `Agent:StreamPace` is on, the API answers the turn
with the header `Stream-Paced: on` before its first word, `AgentApi` tells the chat runner, which marks the turn
`ServerPaced`, and the caption shows its words as they come, since pacing them twice would only add lag. louis-agent.dev's
API paces, so its guide's words are paced there, once; a page on an API that doesn't pace keeps its own pacer. On its
first draw the caption grows out of the bar's orb, or swells out of the card whose place it
takes, over 380 ms on the web's spring. When the bar stops showing an answer, because the visitor put it away or the
next answer came, the caption does not vanish. It fades a few pixels lower over 200 ms and then tells the bar, which
takes it away; while it fades it takes no clicks, and the next answer may already be growing in. Which answers are
leaving is a small class of its own, `CaptionHandOver`, and the bar draws every caption in one list keyed by its
answer, so a leaving caption is the same caption told it is leaving. The growing and the fading are a module of the
framework's, `wwwroot/js/caption-motion.js`, added to whatever else moves the card, so the standing module's glide still
carries it. A visitor who asked for less motion gets none of it: the words show at once, and the caption comes and goes
without moving. When the caption goes it lets go of the page first, the place it lit and the dimming, whatever else
fails after.

The light falls on what a press brings up. A card of the page that says what it controls (`aria-controls`) is
pressed as before, and the light then falls on the thing it controls and not on the card. A dock's button says so
when its item names what it shows (`DockItem.Shows`), which is how the showroom's start gets the light on the
window that came forward and not on the dock's small button.

The whole talk (`Widget/Bar/Talk/AgentTalk`) opens from the caption's link or from the bar's total. It has a
heading and a close, every turn of the chat as the chat's own list draws them, and what the talk has cost at its
foot. Under that total stands the visitor's own day (`TalkDay`): "You've used R0.42 of your R5.00 today", in the
currency they picked, with a thin bar, or what they used alone where no limit is set. It is read from the budgets'
route by the talk's session once there is an answer and again after each, through the runner and `AgentApi`, and
shows nothing where the site keeps no budgets. On a wide screen it is a drawer fixed to the screen's right side, from under the header to the bar's foot,
420 wide, so the page stays in view beside it. On a phone it is a sheet over the bar, 70% of the screen tall. The
bar is centred by its margins rather than moved by a transform, because a transform would hold anything fixed
inside it to the bar's own box, and the drawer could not reach the screen's edge. Folding a talk that opened by
itself, for a form, puts that answer away, or it would open again at once.

The page also learns when the agent is talking. `GuideActivity` is one small object each view has, kept as an Observer
the way `GuideDoor` and `AgentWindows` are: the bar tells it whether an answer is streaming, and anything on the
page can listen. The runner says it has moved on from its stream and from its redraw timer, so the bar tells the
activity on its own dispatcher and reads the runner as it is then. That way a late timer call can't leave the
agent talking after its answer ended. A site's showroom registers it with its other shared parts, and a recorded
demo holds its play while the agent talks, as part 4 tells.

A caption turns over, on its upright axis, to show how its answer was made. Both sides are always drawn, so the
card can turn, and the one turned away takes no press and is not read aloud. "How I did that" brings the back to
the front: the tools the answer called in order, each on a row with what it was about (a shown place's address, an
offer's question), then three figures side by side. They are how long it thought, shown only from a tenth of a
second, the tokens it wrote with what it read from the cache, and what the answer cost. The exact figures are in
their tooltip. Every number is the framework's own: the turn's usage, which the API priced from the usage ledger,
written by the same `UsageFormat` the talk uses. So the back of an answer and the ledger's rows for its requests
say the same thing. The caption asks a small record for what to show, `AnswerWork.Of(turn)`, so it only draws.

The bar also carries what the talk has cost so far over how many answers it holds, in the box's end before the
send button, with the chat's usage line in its tooltip. A press opens the whole talk, whose foot says the same
total. A talk with nothing measured shows no total, rather than a cost of nothing. And a piece the visitor
selected on the page shows its chip over the bar, as it does in the corner's panel, with its close; the chip's look
stays the widget's.

Nothing the bar shows pops in or snaps from one spot to another. The chips and the caption ease, the card turns,
the total and a piece's chip rise in, and each holds still for a visitor who asked for less motion.

*Decided in:* F109.3 (the widget), F134.3 (the bar and the orb), F134.4 (the caption, its place, the drawer and the
agent's activity), F134.5 (the caption turned over, the talk's total, the piece in the bar), F115 and ADR 0104 (it knows
the page), F127.4.1 (cards), F127.4.2 and ADR 0117 (one agent asking another), FX22 (a tool's own images),
[F14](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/features/F14-display-currency.md) (currency).

### 3. Someone reads the site: public pages

The engine and an agent run without any of this: the command line, Rider, the API and MCP need no web. This part
is what turns an agent into a website.

**The frame.** `SiteShell` is a header, the page, a footer and the guide in its corner. Beside the site's name, and
outside its link, the header has a slot for the site's stage, `Stage`; `StageFlag` (`Controls/Brand`) fills it with a
small tag that opens a note on a press, the browser's own popover, so a press elsewhere or Escape closes it with no
script of ours. The tag keeps its words on one line, so on a phone a label such as "alpha-1" never breaks at its
hyphen. Beside it in `Controls/Brand`, `MarkShowcase` shows a site's mark large, the orb with its letter, and,
when asked, the name on black, white, violet and glass. The frame also adds a scroll progress
line, a way back up, and a section index on the left. A site may switch the index off with `ShowIndex="false"` and
the way up with `ShowWayUp="false"`, keeping both for later; louis-agent.dev has both off. When a site puts the guide in the corner as its bar, the
corner is no floating box, since the bar places itself, and the frame keeps the bar's room free at its foot on a
screen: the room is `--site-bar`, the name a slide, a paged section and the way up already end above, so each ends
above the bar on a wide screen as on a phone. Under the bar the page fades into a strip of itself, fixed at the
screen's foot, and the footer lies above that strip so its words can be seen. On a wide screen the footer keeps room
at its right end for a small link a site may fix in the corner (`CornerLink`), and on a phone it keeps the bar's room
under its words, so the orb never sits on them. On paper there is no bar and no room kept. The index is built from the page's bands: each band puts
itself on the frame's list as it draws.

On a phone, 720 pixels wide or less, the header is one slim row: the site's name, and a menu button at the right.
The button opens a sheet that hangs just under the header, over the page, holding the links one under the other,
then the look switch and the site's actions. A site with settings has no settings button on a phone: the menu is the
one three-line button there, and its sheet holds the settings at its foot, the look switch and what the site put in
them, so two buttons that look the same never stand side by side. The sheet wears the theme's look for what floats over the page's
words. It stays open while the visitor opens a list in it, such as the demos, and shuts when a link takes them to
a page. On a wider screen the sheet is no box of its own, so the links and the actions stand in the header's row
as before, and the button is not drawn.

In the docs layout the sheet holds the site's pages too. The site gives the frame its menu once, in the `Sidebar`
slot, and the frame draws it in two places: first in the sheet, above the links, and in the docs layout's left
column. The frame's own rules pick which is shown, beside the rule that turns the header into a sheet, so the
three change at one width: at 720 and below the sheet's copy shows and the column's is not drawn, and above it the
other way round. A copy that is not drawn is `display: none`, so a screen reader meets one menu. A site with a
sidebar and nothing else in its header still gets the menu button, since the sheet has the pages to hold.

The header puts the brand on the left and the menu with the actions on the right. A `SiteMenu` is a group in that
menu: a label in the bar that opens the links it holds on hover or on focus, with CSS only. A site may hide a group
for now with `Hidden`, which keeps it in the page with the browser's own `hidden` attribute, out of sight and out of
reach, to bring back by turning it off. The group at the end of
the bar opens its list right-aligned, so it stays on the screen. Its class names, `site-drop` and the two under it,
are its own and not the frame's. A scoped rule marks only the last part of its selector, so if the class a list
opens under were also on the frame's menu round it, a pointer anywhere in the menu would open every list.

The frame carries its own motion, as a script module beside it that is attached after every render. It moves five
things: the progress line's width, the header going compact past the top, the section index's active link, an
in-page link that lands its section centred, and a reveal that each marked block plays once when a quarter of it
enters. All of it honours the system's less-motion setting, unless the viewer switched motion on. A site marks what
moves and holds the look (the keyframes, the index, the line) in its own partials, so a site chooses its motion.

The frame's module also brings the lens, the bend a piece of real glass gives what lies behind it, kept in a module
of its own, `js/lens.js`. A theme that has one says how thick its glass is: how many pixels its wall is at the edge
and how much higher its middle stands. A theme whose wall is 0 has no lens, and the module does nothing. A pane
says in its own styles that it may wear the lens, through a value the surface tool sets on it and never hands down
to what the pane holds: a pane under the pointer, a pane picked or opened, and a pane the agent shows. Only the pane
under the pointer and the picked and shown ones wear it, so every other pane stays clear glass and the page pays for
one or two lenses, never for all of them. A picked pane keeps it while it is within 400 pixels of the screen, lit
white from inside along its edge; a shown one is lit violet. The lens itself is an SVG filter laid on what is behind
the pane: a picture of how far each point is moved, worked out at half size from Snell's law over a rounded top,
and a picture of the light on its edge. Both are worked out once for each size and kept, so putting the lens on a
pane a second time costs about a millisecond. Only Chromium runs an SVG filter on what is behind a piece, so every
other browser keeps the clear pane.

**What a page is built of.** A page is built of `Band`s, each a named section, and the framework's `SiteHero`,
`TileRow` and `Tile`, `CardDeck` and `SiteStrip`, each with the site's words. A `GuideButton` anywhere asks the
guide a question.

A page about a person, such as a CV, has its own few. A `ProfileHero` is the name, a summary, a quiet line, the ways
to reach them as buttons and their photo beside it all, above the words on a phone, with a row a site gives for
paper under both columns. A `FactStrip` holds a few `Fact`s on one of the theme's panes, each a figure big over what
it counts, four across and two on a phone. A `Timeline` holds `TimelineEntry`s, each its dates in a column of their
own beside its title, where it was and what a site says of it, with a word such as "current" under the dates while
it still runs. An entry's title is optional, and an entry with none draws no heading, as a day of what shipped has
none. A ruled one lines its entries, as jobs are, and one of close rows doesn't, as courses are. A `Panel`
is a still pane with small label words over its heading and anything under it, where a `Tile` is a selling card that
moves and takes only words. A `TagList` is a row of plain `Tag`s. Every slot of these takes a fragment, not a
string, so a site may fill it with words edited in place, and each control keeps its own layout on paper.

A tile may carry its own buttons under its words. They stand in a `ButtonRow`, which a tile asks for two even
columns, so a long button never drops to a line of its own and leaves a gap beside it. Each button fills its column,
its words wrapping inside it so its mark stays in view, and on a phone they stack one to a line. A row nobody asks
for columns, as a band's closing buttons are, keeps each button at its own width. A tile may also end with the
site's brand at its foot, at the right under its buttons, small and quiet, which is how a site signs a card with its
wordmark.

A tile can also say whether what it describes is in place. Its `Status` is done or open, and the site gives the
words for it, such as "In place" or "Not yet", so the framework names nothing. The tile draws them as a small badge
above its title, in the theme's green for done and its amber for open, two names every theme already sets, tinted
through the glow tool's wash like any painted surface. A tile with no status, or with no words for it, draws no
badge. A trust page marks every fact this way, so a gap is said plainly beside what is built (F165).

A tile can show how far a piece of work has come, too. Its `Parts` take a `PartsProgress`: how many of the work's
named parts are in, how many it names, and the words a screen reader says, such as "5 of 8 parts in", which the site
gives as it gives a status's words. The tile draws a thin bar under its words, 4 pixels high, filled from the left to
that share in the theme's mid violet, `--web-violet-2`, over a faint track. To a screen reader it's a meter, with its
least, its most, its value and those words. More parts in than planned fill the bar full, and a piece that names no
parts draws no bar.

**What we are building, on a board.** Both sites have a `/now` page that shows the work going on behind them, and
the framework draws it. The report is data in `Now/`. A `NowReport` holds the moment it was read, the busy work as
`BusyItem`s, what shipped day by day as `ShippedDay`s with their `ShippedItem`s, and the roadmap's milestones as
`Milestone`s. The milestone the busy work belongs to stands apart, as the report's `CurrentMilestone`, and the list
holds only the milestones after it. A report from a roadmap that names none has no current milestone, so that one
is optional, and the rest of the report is needed. A milestone's expected time stays in the roadmap's own words,
since it's an estimate and not a date. A milestone may also carry a short description, which is optional too.
A busy item carries its phase too, a `WorkPhase` from an open row's Phase column: now, next, later, a cleanup, a fix
or waiting, or none when its row names no phase the framework knows. The report has one wire, `NowJson.Options`:
names in camelCase, a choice such as the phase written by its wire name, `"phase": "now"`, never a number, and a
field the page doesn't know, or a needed one that's missing, is an error, so the host and the page can't drift apart without
a test seeing it. Our own library,
[LouisAgent.SiteNow](LouisAgent.SiteNow.md), fills these records from the repository on GitHub.

`NowBoard` draws a report. It's a Composite of the framework's own parts, so its look is theirs, and a theme reaches
it without the board naming one. The busy work stands in one column of `Tile`s, under a heading that names the
milestone it belongs to and when it's expected, "Busy with The engine and the API, expected around 2026-12-21", or
says only "Busy with" when the report has no current milestone. Each has an open status whose badge
says "5 of 8 parts in" when the work has parts. When it has none, the badge says its phase instead, "Now", "Next",
"Later", "A cleanup", "A fix" or "Waiting", and a piece with neither parts nor a phase draws no badge, so the board
never claims what the report doesn't say. Its headline is its title, and under it stand its id, small and quiet in
the code face, and the day it was last worked on, then the parts bar. A piece with no work lately shows its id
alone, with no day. Beside that
column, under "Shipped lately", the days stand on a `Timeline`, newest first. Each day is a list of its headlines
with their ids, and a `TagList` of chips such as "6 shipped" and "5 fixes"; one fix says "1 fix", and a count of none
has no chip. The two columns are Bootstrap's grid, side by side on a large screen and one under the other below it,
busy first. Under both, across the whole width, "Where it's going" draws the milestones after the current one as
numbered `Steps` in the roadmap's order, each its name, then when it's expected. A milestone with a description says
it first, as a sentence, and then when it's expected, with one full stop between them. It shows only when there is a
milestone ahead.

What shipped stands in a tray, a surface the themes set (part 7). Glass draws it as a card's glass, and every other
theme draws nothing, so the days sit on the page in line with the busy column.

In a band, such as the framework's Overview, the board draws only the first three busy tiles, in a row of three,
with no headings, no days and no milestones. On a page that asks for it, with `PartsHaveAddresses`, each of the
board's three parts is a place with its own address, `busy`, `shipped` and `ahead`, as in `/now/shipped`. A band's
parts claim none, since the band's own section is the place.

The board's words are a dictionary keyed by its parts, `NowPart`, with the framework's own in `NowWords.Words`. A site
may hand the board its own dictionary of the same parts, and then every phrase the board fills in, a badge, a chip or
a heading, is said in the site's words. Dates read the same in every culture: a shipped day as "22 Nov 2026", and a
day last worked on as "22 Nov".

`LiveNowBoard` is the body of a `/now` page. It asks the site's own host for the report once, as it opens, through
`NowApi` in `Now/Reading/`. That's a Gateway over the one route, `v1/site/now`, read with the wire's own options, so
every page that shows the report asks the same way. With a report, the live board draws a line that says when it was
read, its day and its time on the 24-hour clock in the visitor's own zone, then the board, each part at its own
address. While it waits, it shows the board's outline, the framework's loader in its board shape, and a screen reader
finds the page's waiting words in its place. When the host has no report, because it refused, is down or sent something that
isn't a report, the live board says so in the page's words and draws nothing else. So a report is never made up. Drawn on the server, where the client has no address to ask, it asks
nothing and shows the outline, and the browser's app fills it in. So the outline is the first thing a visitor sees,
while the app loads and then while the report is fetched. The page gives it the words it says around the
board, keyed by `LiveNowPart`, and may give the board's words too. It keeps no copy of its own: the host keeps the
report fresh.

![The live board holds the report its host gave. It hands it down to the board, which draws the busy tiles, the shipped days in their tray and the milestones; the page gives its words, and NowApi asks the host](diagrams/LouisAgent.Web-components-live-now-board.svg)

*Decided in:* F172, [ADR 0042](../adr/0042-the-web-shows-the-live-results.md),
[ADR 0107](../adr/0107-every-section-has-an-address.md),
[ADR 0125](../adr/0125-a-site-is-configured-framework-components.md),
[ADR 0132](../adr/0132-words-come-from-a-dictionary-factory.md).

A `SiteHero` is the first thing on a landing: a topic, the headline, a summary, a quiet note and the actions, each a
slot the site fills, with something alive beside the words when the site has it. A site may also open the words with
a piece of art, such as the agent's mark drawn large, and may ask for the hero centred, and then what stood beside
the words goes below them. A site may also give the hero a class of its own, which stands on its section after the
layout's, for a look of the site's own.

A hero may also stand on a ground, a picture under its words such as a street. The site names a class as the hero's
`Ground`, and its own sheet sets the picture on that class. The hero decides where the ground stands. On a wide screen
it fills the hero behind the words and what stands beside them, standing on its foot. The hero then runs edge to edge
past the page's 1280-pixel column, its words keep the site's gutter, and it leaves room under them, 24rem or 24% of
the screen's width, whichever is more, so the words stand above the ground's foot. On a narrower screen, under Bootstrap's lg
breakpoint, below 992 pixels, the hero turns to one column and the ground is a strip 16rem tall in the flow between the words and the aside, edge to edge, showing the lower half of its
picture, where a ground's foot is. Bootstrap's position classes are not responsive, so this switch is a rule in the
hero's own sheet. The ground is its own element, not the section's background, because a background could never stand
between the words and the aside on a phone. It is drawing only, so a screen reader passes over it. Running edge to edge
counts the screen's full width, scrollbar and all, so the site's frame clips its sides on a page whose hero has a
ground. The clip is no scroll container, so the sticky header still holds, and other pages still show anything that
would scroll sideways.

What stands beside the words may be a `ShopWindow`, a shop front any site can draw. It is the shop's name on a sign,
a framed window under it, and whatever the page puts inside, such as the site's guide answering, with a quiet note
under the window when the site gives one. The window holds no words of its own: the site gives the sign, a label a
screen reader calls the window by, the content and the note, and a class for a look of its own. The window is a
pane, so it wears the theme's card. Under After hours that card is lit, a bright window with a violet glow round it
and dark words inside, at night and at dusk. Under glass it is a card of glass, and under flat a plain framed card.
The sign has colours of its own, its plate and its words, which the surface tool's `sign()` reads from the two names
a theme sets for them, and it keeps a sign's small corner. Under After hours it is a deep violet plate with pale
words, and under glass and flat it is a plain tag's chip in the words of what holds
the window. Its column, gaps and padding are Bootstrap's classes in its markup. It is a Template
Method with a slot, as the hero is: the frame is fixed in the control, and the page fills the one part that differs.

Last in the words, after the buttons, a site may put an announcement. The framework draws it with
`AnnouncementStrip`: one line that is a single link, a status pill such as "Entries open", a sentence, and the words
that say where it goes. It keeps the width of its words, as a plain pill in the theme's quiet fill, with no glass. On a phone its parts wrap under each
other, so it takes a card's corner there instead of rounding into a blob. A site uses it when something new has a
page of its own, so the landing keeps to what the product does and the news is one tap away.

A headline of two short sentences can be given as `Lines` instead. Each sentence then stands on a line of its own, a
size smaller, so a wide screen never breaks the headline in the middle of a sentence and the buttons stay on the
first screen. On a narrow screen a line still wraps where it must, and the heading still reads as one sentence after
another to a screen reader.

A `Band` is one named area of a page: a section with a required id, an optional kicker and the site's classes. It
draws no style of its own. The id is required so that every area on every site is named, and the guide can send a
visitor to it. A band whose content is one piece, such as a demo that plays, sets `Paged="false"`, and the frame
then never pages it sideways. A band whose content must fill the height the page gives it, such as a guide in a
place of its own, sets `Body="BandBody.Fill"` (`Bands/Body/`): its parts then stand in one column, through
Bootstrap's `d-flex flex-column`, the head at its own height and the last part taking the rest, so no site writes a
grid's rows for it. A band may also take a mark over its topic, in its named `Mark` slot, as `CornerLink` takes one
before its words. The band knows nothing of what the mark is; it draws it as drawing only, hidden from a
screen reader, the band's own gap between its parts as its room above the topic, and sizes an orb in it to grow with the screen's width from 48 to 64, so no
breakpoint is written. The framework's Overview is where it is used: its first section opens with the orb.

A band's heading, `BandTitle`, takes its rank from where the band stands, so a page never says it by hand. The band
hands itself down to its title, and the title asks it two questions. If the band is the page's own, the one whose id
is the page's top, the title is the page's one h1, the heading a search engine and a screen reader look for first.
If the band says it is a part of a section, with `PartOf` and that section's id, the title is an h3, a part's
heading under the section's h2. Otherwise it is an h2. A part's h3 carries the framework's class `part-title` before
the site's own, since a band already holds other h3s, a tile's, a panel's or a card's, and a rule for every h3 in a
band would size those as headings of the page. The Overview of the framework's site is where parts are used today:
its five families are parts of one section. A band's heading has one shape wherever it is drawn, its weight, its
balance and its width, and a part's title shares it. That rule sits beside the h1 and h2 in its selector, not
inside their `:is()`, so it weighs one class and a tag and a site's own heading rule still wins.

Two controls lay out words a page lists. `Steps` is a few numbered steps, each a number then one quiet sentence. A
step's number is drawn by the surface tool's `step()` from six names the theme sets, its fill, its ink, its edge,
its shadow, its corner and its face, so one theme makes it a squared label and another a circle. It is drawn at
rest only, since a number is not a button. `TermList` is a list of named entries, one a row between hairlines. Both
read 64 characters wide in 17px words, so on a page they end at the same edge.

A `CardDeck` is a row of short cards that open. Each `Card` inside gives a title, a one-line summary, an optional
tag and, as its content, the story. The cards register with the deck through a cascading value (the tab-set
pattern) and draw nothing themselves. The deck draws the summaries as buttons in a row and, under the row, the open
card's story, which slides in once. One card is open at a time, a click on the open one closes it, and a phone
stacks the row.

**A diagram on a page.** `GraphView` draws a diagram from data. A page declares a `GraphSpec`: nodes with an id, a
label, a note and a column, and edges between ids, with a word when one helps. The spec is plain C# in the diagrams
library, which the docs' tool draws with too. `GraphLayout.Place` puts the columns across the width on one row
grid and orders each by its neighbours. The view asks for the rules a flow in the docs is drawn by: a box stands
level with the box that feeds it, and each arrow into a box arrives at a point of its own. It hands the arrows to
`EdgeRouter`, which draws each as a connector: right-angle bends, the lines of a gap turning on one line, back
arrows under the drawing, loops to the right, words on flat pieces with room, each gap as wide as the words that
cross it, and the bend just after a word. The view writes one SVG that scales to its box.

A word stands on its own arrow's line, on a small ground of the page's colour that hides the line behind it. A
box that names a shape is drawn in it: a decision as a diamond, data as a slanted box, a start or an end as a
pill.

The diagram plays once as it enters the screen: each arrow draws itself and each box rises, a column at a time. At
rest it is fully drawn. The SVG's text goes out as markup from the code-behind, since Razor keeps the `text` tag
for itself.

**Any kind of picture on a page.** `DiagramFigure` draws a picture of any kind the diagram engine has, cards, a flow,
a sequence, a class chart, a nested or a composite picture, from a `DiagramSource`, by the engine's own renderer, the
same SVG the docs' pictures are, with a caption under it when the page gives one. It goes into the page inline, its
styles kept to it, so it wears the page's theme and style, flat or glass, light or dark, by the engine's palette for
each ([LouisAgent.Diagrams](LouisAgent.Diagrams.md)). The engine keeps a palette for glass and flat only. It is as wide as the column it stands in. A kind a page needs
that the engine lacks is added to the engine, never drawn in the figure.

A picture drawn for a wide screen and shrunk into a phone's column would have words a quarter of their size, so the
figure asks the engine whether the picture has a narrow form. If it has, a flow or a cards picture running down,
or a sequence drawn as its steps down the page, the figure holds both drawings under its one caption: the narrow
one in Bootstrap's `d-md-none` and the wide one in `d-none d-md-block`, so below 768 the phone's is shown. The
narrow drawing is shown at its own size, never stretched, and shrinks only if the column is narrower than it. So
no picture on the framework's nine pages slides. If a picture has no narrow form, such as a class chart, the figure
holds it once in a frame that, below 768, keeps the drawing at its own size and slides sideways with a slim bar
under it. The frame can take the keyboard's focus and is named by the picture's title, so
it can be scrolled without a pointer. Both drawings are in the page from its first paint, and that is paid for in
bytes: a page's pictures come to about twice their size.

**Code and comparisons.** `CodeListing` shows code as text, never as markup, so a page that shows a program can
never run it or break on it. It is named for its file, such as `Program.cs`, or its language when it has none, and a
button copies the code exactly as shown, through the listing's own module; the button's words, Copy and Copied, are
the site's `ChatText`. Beside Copy stands Ask, which puts the listing to the site's agent through the door: the
question names the listing and carries its code in a fenced block, in the words of `ChatText.ExplainCode`. Ask is
drawn on every site, since every site has an agent. `ComparisonTable` sets things side by side: what is compared across the top, each topic a
`ComparisonRow` down the side with one cell under each column. A row whose cells don't fill the columns is refused
before anything is drawn, with which row it is and what it needs, so a cell can never stand under the wrong column.

**Slides, a flowing page, or docs.** A site lays its pages out as one of three, and a page may choose another with
one line. On slides every section is a screen tall with its content in the middle, and the page settles on one
section at a time. A section with more than a screen of content pages sideways, with a pager. A diagram scales to
fit.

A paged section keeps its heading on its first page. Its topic stays with its heading and its heading with its
summary, but the summary may end a page, and a row of tiles or a list breaks between its items, each item kept
whole. If a whole row had to go with the heading, a row taller than what was left of the page would drag the heading
and summary over to the next page, and the browser would leave the topic alone on the first.

On a page of slides the guide's bar stands as the corner's round button instead. The bar keeps its room free at the
foot of the screen, about 234 pixels on a desktop with its chips, and on a laptop's 768 pixels that left a slide
about 200 pixels for its content, so every slide paged. The frame hands its corner the layout the page is drawn in,
the page's choice or else the site's, as a cascading value, and `WidgetLook.On` tells the widget how it stands
there. When the visitor leaves the page of slides, the value changes and the bar comes back.

The docs layout, `PageLayout.Docs`, is for content a developer reads: the frame draws `DocsColumns`, three columns on
Bootstrap's grid. The site's menu, which it gives the frame in its `Sidebar` slot, is down the left. The page is in a
readable middle column. From an extra-large screen, the page's sections stand on the right as "On this page", which is
the frame's section index docked, reading the same list of the page's bands, so a page says its sections once. Docked,
it is a plain list with the theme's line down its left, and the section in view is marked on that line by a thicker
bar in the theme's violet, drawn by the surface tool's `marked`. Below 992 the columns fold, and the menu stands
above the page, until at 720 the frame moves it into the header's sheet, as told above. On a phone the docs layout
also takes two of its three side paddings away: the page's own goes from 24 to 12, which with the grid's 12 makes
24, and a section's, the frame's `--site-gutter`, goes to none. A band's room above is 48 there and below 32. So the
words are 342 wide of a 390 screen.
On a wide screen the line between the menu and the page is drawn down the page's column, which is as tall as the
page, so it reaches the footer; the menu's own column is held in view and is only as tall as the menu.

A docs page sizes its headings by their rank, in the docs layout's own sheet, so a page of slides keeps its one
size. The page's top is 74 on a desktop, a section 40 and a part 28, and on a phone, 390 wide, 40, 32 and 24. Each
has its phone size as a floor and its desktop size as a ceiling and grows with the width between, the top heading
reaching 74 at about 1540 wide and the other two their desktop sizes by about 1220. A band in the docs layout has 56
of room over it, where a page of slides gives 88.

The right column holds more than "On this page". What a site gives the frame's `Beside` slot stands there first,
such as its chat docked. And a site may give the frame an ask about the page, `AskAboutPage`, a `PageAsk` with the
button's words and the question a press puts to the agent. The columns draw it as an `AskButton` at the top of "On
this page", so it hides where that list hides. While the chat is open, it has the column: a style rule hides "On
this page" whenever the column holds an open widget, and closing the chat brings it back. The chat only says it is
open, so no state passes between the two.

**A search over the site's places.** `SiteSearch` is a button for a site's header, with Ctrl+K or Cmd+K, that opens
a window over the page in the look of the chat's own search window, whose rules the two share in `_panels.scss`. As
the visitor types two letters or more, it asks the host's `GET /v1/site/places?q=` for the places that hold the
words ([LouisAgent.Api](LouisAgent.Api.md)), at most the host's limit (eight by default), each shown by its heading and the words after it. An
answer that comes after newer words were typed is let go, and a failed search shows none. The arrow keys move, Enter
opens a place at its own address, and Escape closes. The last row always asks the site's agent the same words,
through the door, so only that row spends a model call.

A button's keys are held by one shared module, `js/shortcut.js`. It presses the button when Ctrl, or Cmd on a Mac,
comes with the button's letter, so a key and a click go the same way. `OpenAgentButton` holds Ctrl+I with it, and
the search Ctrl+K.

**Every place has its own address.** A section is `/pricing/plans`. A card is `/pricing/basic`. A page of a paged
section is `/about/team/2`. The landing's places sit under the site's home word, as in `/home/welcome`. `SiteAddresses`
is the rule. A site names `.Places(home, site)` among its areas to have its places open from their addresses: the
catch-all route that opens any place, and the layout it draws a place in, are a package of their own,
[LouisAgent.Web.Places](LouisAgent.Web.Places.md). The address bar follows the visitor. Only the pages anyone may
open have places: a page behind a sign-in (`[Authorize]`) or under `/admin` has none, and nor has a page whose route
takes a parameter, such as `/evals/run/{conversation}`.

The bar follows only where `SiteAddresses` can read the page's address. There the frame hands its module the start
of the page's places, and the section index tells its own module the bar follows, so a click on a section, a card
that opens and the section in view as the visitor scrolls each put their address in the bar. On a page it can't
read, the frame hands no start and the index says the bar doesn't follow. Its links are then the sections on this
page, `#the-turns`, which only scroll, and the bar stays on the page's own address.

**The guide knows the page, and can go to a place on it.** The guide's widget sends the page it reads with every
place by its address, and the place on the visitor's screen. The guide's page tool, `ShowPage`, takes an address.
The runner tells the widget of each tool call as it arrives, and the widget goes there.

Going there has a fixed order. The widget waits for the page to have the place, since the router draws a new page
a moment after the address changes. It scrolls the place to just under the header. Then it puts a spotlight on it:
a dim over the rest of the page and a ring round the place, in and out over four seconds. The spotlight follows the
place while it plays, so a page that is still settling, with an image loading or a block revealing, keeps it in
place. A card is opened as a visitor's click would open it, and the light falls on its whole deck, so the card and
its story are lit together. If the place never appears, the widget gives up quietly after two seconds.

**Every part is ready for an agent.** A tile with a title or a number, a deck's card, and a demo's note are **pieces**.
Each has an id, so `/home/100-adrs` opens it. Three things select a piece: a click on it, which asks the guide about it.
A card the visitor opens. And a piece the guide shows. The last two select it with nothing sent. A selected piece is
drawn pressed, a chip in the guide's box names it, and every message carries it until the chip is closed.

**Found by search.** A site lists every page in its `sitemap.xml`, one address each and no section, which a site
test writes from the pages and holds to them. A section's address opens its page, so the page is the one original a
search engine is told about (ADR 0128). A page meant for search declares a `PageHead` beside its title: its description
and any structured data, in one head, since Blazor keeps only the last one a page writes. The facts are schema.org
records (an organisation, a website, a piece of software, a breadcrumb), written as JSON-LD. The API serves each
page as HTML with its own head and words, for crawlers that run no script.

*Held by:* `SiteShellTests`, `SiteShellDocsTests`, `CardDeckTests`, `GraphLayoutTests`, `GraphViewTests`,
`DiagramFigureTests`, `CodeListingTests`, `SiteSearchTests`, `ComparisonTableTests`, `FrameworkModulesTests`,
`SiteShellMenuTests`.

*Decided in:* F110 (the frame's motion), F111 and ADR 0103 (diagrams), F113 (the deck), F117 and ADR 0105 (going to
a place), F118, F119, F121, F122, F123, F127.1, F127.7, FX73 (the menu), ADR 0106,
[ADR 0107](../adr/0107-every-section-has-an-address.md), ADR 0109,
[ADR 0110](../adr/0110-a-page-says-what-it-is-in-one-head.md),
[ADR 0121](../adr/0121-every-part-of-the-web-is-ready-for-an-agent.md), F169.5 (a phone).

### 4. Someone watches a demo: the showroom

The showroom is the area a site shows its demos in. Its code is under `Components/Site/Showroom/`, in four
folders, and this part takes them in the order a visitor meets them.

Two things hold on every showroom page. Nothing moves by a script: what moves, moves because the visitor pressed
something or because a tool call of the guide said so. The light on a place is the guide's `ShowPage`, the choices
are its `Offer`, and a window comes forward because the guide showed its address. There is no scripted tour and no
Back or Next. And the guide's box is always there: its choices are shortcuts, and a visitor can type anything at
any time.

**The frame** (`Shell/`). `ShowroomShell` is a slim bar, a rail of the demos grouped by what a visitor comes for,
and the corner beside the frame. The rail is a slim glass column of icons that stays beside the stage, about the
middle of the screen. Each demo is a link that shows its line icon in its colour. Its name is its label for a screen
reader, and a tip that slides out beside it when the pointer or the keyboard is on it. The one on screen stands on a
tint of its colour, ringed and lit. The rail never scrolls, so it draws no scrollbar: a tile and the rail's own
frame are narrower than the 84 px column the frame keeps for it. A short line stands between the groups, whose
names a screen reader still hears.
The demos stay links, so each is a page of its own that an address or a search engine opens. On a phone the rail
becomes a row of chips. The whole frame is in the colour of the demo on screen, and an open guide takes the rail's
place. Each demo names its icon, one of the framework's line icons, which the rail, the chips and the start draw.
On a page that is no demo, such as the start, the frame draws no rail and no chips, and the stage takes the whole
width: the start shows the demos itself.

**The start** (`Start/`). `ShowroomStart` is the showroom's front page, and it is a stage. Every demo it
shows is a framed window on a deck, with one forward in the light. Under the deck are the forward demo's name,
its line and its way in, and a dock with a button per demo. The stage is lit in the forward demo's colour, and
each window wears its own.

A demo's window is filled by the component the site names for it. A demo that names none gets the plain body:
its icon over its name and its line. The window's bar says the word the demo names, or the demo's own address
when it names none.

The start holds one thing, which demo is forward. The deck and the dock are both told, and each only says what
a visitor asked for, so the arrows and the buttons can't disagree. The demo the site features is forward first.

The page may name one group of the site's demos, such as the ones made for a visitor's own business. The start
then shows that group alone: its windows on the deck, its buttons on the dock, and its addresses. A demo outside
the group has no window there, so its address opens the start with the featured demo forward. The site's list
stays whole, so the rail beside a demo's page still offers every demo. With no group named, the start shows
them all.

Each demo's window has its own address under the start's, such as `/demos/restaurant-demo`. The start reads the
address it was opened at, and if it names a demo, that demo is forward from the first draw. When a visitor
brings another forward, by the dock, an arrow or a key, the start's own small module puts that demo's address
in the bar. It replaces the entry, so the back button still leaves the page. On a site whose places have no
addresses, nothing is read and nothing is written.

The guide can bring a demo forward too. When it shows a demo's address on the start, the widget's script opens
that place as a visitor's press would, and the place is the dock's button for that demo, which is a card of the
page. So the demo comes forward exactly as if the visitor had pressed it, and the guide needs no tool of its own
for it. Each button also says which window it brings forward, as the thing it controls, so the guide's light
falls on the window that came forward and its answer stands beside that, not beside the small button.

The whole stage stands on one screen. The deck is as tall as the screen leaves it once the stage's other parts
and the room the frame keeps at its foot are taken off, between a floor and 640 pixels, and it gives way smoothly
when that room changes. The floor is 290 pixels, the least at which a window still keeps its website and its chat
side by side. On a wide screen less than 1,000 tall the stage gives up its lede and a little of its sizes, and
under 820 tall the forward demo's name and its way in share one row and its line goes, since the dock's own
button names the demo. From about 770 tall the stage then needs no scroll. Where the stage stands alone, as it
does on the start, its light reaches down into the room the frame keeps, so a bar at the page's foot floats on
the stage's floor.

A window's website line is sized by the window's own width and not by the screen's, since a window can be small
on a wide screen. A window stacks its website over its chat only when it is a phone's upright one, up to 400
wide.

On a phone the start is the same page with less on it. The title stands alone, without the lede. The deck is a
row of upright windows, swiped one at a time, and a swipe brings a demo forward as an arrow does, so the name,
the dock and the address follow it. The dock shows its icons only.

The picture shows the start as its components. A box inside a box is held by it. A pin on a box's top edge is a
parameter handed down to it, or a callback it says back up. The pill is the one thing the start holds, and the
lines from it show which pins carry it.

![The start holds which demo is forward. It hands that down to the lit stage, the deck, each framed window and the dock, and hears it back from the deck and the dock. A site's page, three things it reads and two scripts stand around it](diagrams/LouisAgent.Web-components-showroom-start.svg)

**A demo's page** (`Stage/`). A demo's page stands on the same lit stage as the start, in the demo's colour, so
walking in from the start feels like the window coming forward and growing. `DemoStage` lays it out. The kicker
and the page's one h1 stand on the left, with the lede beside them on a wide screen. Under them the player takes
the stage's whole width: a business's mock website is a window already, and a page whose agent is at work puts its
player in a lit framed window with the word of where it runs.

The story, the player and what to watch share the first screen. A page whose player can grow says so (`Fills`),
and then they stand in one frame that is as tall as the screen between the showroom's bar and the guide's, and the
player takes what the other two leave. So a business's window is as high as the screen allows. A player with a
height of its own, an agent's work window, keeps it, and its offer follows it with no gap. On a screen that is wide
but not tall, a laptop's, the story takes less of the height, so the window keeps it.

Under the player, what to watch is a glass panel of chapters side by side, a line of progress over them. Each is
lit in step with the play, the newest pulsing, and each is a button that plays from its turn. Then come the notes,
which say what a custom agent could add, each one a piece a visitor can press to ask the guide about it, and the
offer. Each part is a section with its own address, so the guide's
tour stops at the same places whatever the page looks like. On a phone the title and the lede stack, and so do the
chapters.

**A business's website, as a mock** (`Mock/`). `SiteMock` is a browser bar, the business's sample brand, a page
that scrolls inside the mock, and its agent's chat. It says whose website it is in a `data-site` attribute, the
business's address, so a site's sheet can set that business's own values for the theme's names under it.

The mock is as big as its window. It names one size, between 12 and 17 px, that follows its own width or its
height, whichever asks for less. Its header and its page take that size, and everything they hold is sized in em.
So a wide window shows a big website and not a small one stretched, and on a 1920×1080 screen the hero and the
facts still fit the window. The mock fills the height the stage gives it, and is never lower than 460 px. On a
phone it is 660 px high with 14 px words, since a window that narrow gives no size to follow.

On a wide window the chat stands beside the website, in a column of its own under the browser's bar, about three
tenths of the window wide, so it covers none of the website. Folded to its head it floats over the mock's corner.
Spread out it covers the mock. On a narrow mock it sits across the bottom.

The home page opens with its hero (`MockHero`) in one of three looks: words beside a photo that fills its half, a
big heading with a framed photo beside it, or a photo across the whole page with the words set on a wash of the
brand colour. A band of facts runs under it. Then come the page's places, and every page ends with the foot
(`MockFoot`): the brand again, the menu, and the hero's facts once more, so the foot says nothing the agent
doesn't know. A site writes each page of the mock, and each registers with it. The page an address is on is the
longest page path it starts with. A visitor clicks through the menu, and a page change loads like a browser. A
card with a page of its own opens it.

The mock's header wears its brand. Its font (`MockFont`) sets three faces, `--mock-face`, `--mock-text` and
`--mock-caps`. Its header (`MockHeader`) is one of three treatments, and `MockColours.Label` is the colour of its
small capitals. The faces are the framework's own woff2 files under `wwwroot/fonts/showroom/`, each beside its
`OFL.txt`. A site lists them, so a page fetches only the faces it wears.

**A recorded session, played back.** `RecordedChat` plays a recorded session in the chat's own view. A site gives
it a `.sse` file of the stream the API sent, the question it answered, a title, the currency for the bill and an
ending. A visitor watches the agent think, call its tools and answer, then sees the ending and a play-again button.
When the site also hands it the words of a way to try the agent live, the ending holds that too, as the theme's main
button, and the site hears when it is pressed.

It reads the file with the session-stream reader and waits by each event's kind: thinking fast, the answer at
reading speed, a beat per tool. It folds the events with `TurnReplay`'s loop. Its window
keeps one height: the list gives up room for the ending. The window's look is a Sass mixin of the framework's,
which a site's own animated panels use too. A site can make the ending's guide button plain.

**The play can wait.** A recorded chat takes a `Hold`. While it is on, the play waits before its next step and
its next turn, and once it is let go it goes on from where it stood. A business's demo holds its play while the
site's guide is talking, so the visitor follows one voice at a time.

**It can wait to be started, and play one turn.** A recorded chat says when it starts with `RecordedStart`: on its
own as soon as it is on the page, or only when asked. Started when asked, its first question waits in the window
over the theme's Play button, and nothing plays until it is pressed. A page can also ask it to play one turn with
`PlayTurnAsync`. The turns before it show at once, that turn plays at its pace, and the play stops after it, with a
Play on button that plays the rest and Play it again beside it. Playing from a turn and playing one turn are the
same loop, from one turn to another. A hold keeps the window as it is until it is let go, so a turn asked for while
the guide talks starts once the guide is done, rather than the window going blank.

**A recorded talk is a place the guide can show.** A page can give the chat a place, its id on the page. The window
is then a section the guide shows by that id, and it lists its turns, by number and question, where the page doesn't
show them. The guide's view of the page reads that list the way it reads a paged section's later pages: the place
itself is the first turn, and the same address with `/2`, `/3` and so on the turns after it, each named by its
question. The guide reads the place as a recorded talk that plays a turn when shown.

**The play moves the mock.** A recorded chat tells its page each tool call as it plays. So a mock goes to the
place its agent showed: a section under the guide's spotlight, or a card pressed.

**Tried live.** The business's agent can also be live in the mock's widget, opened as its identity. It sends the
page's words, every page's places by address and the menu as links with each new page. The widget then says Live,
the hint is a question to tap, the stage's cues wait where a page has them, and no usage line shows. The mock's chat and the guide's minimise
and maximise with the same buttons.

*Held by:* `RecordedChatTests`, among them `AHeldPlay_WaitsUntilLetGo`, `RecordingPaceTests` and `TurnReplayTests`.

*Decided in:* F120 and ADR 0108 (the recorded session), F127.1, F127.2, F134.1 (the icons), F160 (a turn at a time),
[ADR 0115](../adr/0115-a-sites-showroom-is-an-area-of-the-framework.md),
[ADR 0116](../adr/0116-a-showrooms-demos-can-be-tried-live-through-the-open-door.md).

### 5. The owner looks in: the admin

**The admin is a frame its areas plug into.** `Admin(layout)` is the frame alone: `AdminShell` around the site's
layout, and the home at `/admin`. Everything inside is an area with its pages, its sidebar links and its card on
the home. The home draws each area's card in the order the site named them, in two columns, one on a phone.
"Home" is first in the sidebar.

**Above the cards, the owner can see the site as a first visit.** Reset my session puts this browser back to how a
new visitor finds the site, so the owner needn't open a private window. One press does it, with no second press to
confirm, and it runs in a fixed order. First it finds every list of chats the browser saved: the chat page's, the
guide's in the bar and the showroom's, and any list added later, since it takes every key whose name ends in
`chats`. It reads each list as the chat reads it, and ends every session in it on the API, with the same `DELETE`
the chat's own delete sends. A session the server refuses, or can't be reached for, stops none of the rest; the
server lets it expire. Only then does it forget everything the browser keeps for the site, in localStorage and in
sessionStorage, putting back one thing, the admin's key, and it reloads the page. The sessions go first so that a
reset that fails half way still has their ids. The chat's own API key is forgotten too, so on a site whose API
needs one the chat asks for it again, as on a first visit. The work is one class, `SessionReset`, with a small
module beside its button that lists and clears the keys, since C# can't list what localStorage holds; the button,
`ResetSession`, only draws and presses, and says it is resetting while it runs.

Three areas come with the framework.

**The overview**, `Overview(count => count.Tool("SendLead", "leads"))`, names the tools it counts. The API
counts every tool and names no pack. Its page at `/admin/overview` draws the API's overview in the reader's
currency: today's and the month's talks, their cost and the counted tools, the month's talks by part of the
site and by who answered, in one colour, and the latest talks, in a table that scrolls sideways on a phone. Each talk
says whether it was yours or a visitor's. When a browser holds the admin key, or its person is signed in as the
operator on a site with accounts, `AgentApi` tells the API that each session it opens is the admin's. A refusal only
loses the mark, never the chat.

**The packs**, `Packs(views => …)`, are the packs' screens and uploads, with their menu and the packs page at
`/admin/packs`.

An admin area named without the frame is refused at start-up.

**One place asks who the admin is for.** Every admin page names `AdminFrame` as its layout, so nothing of the admin
draws before the frame has asked. It asks `IAccountAccess` what stands before the admin, which part 6 explains, and
follows the answer while the page is open. On a host without accounts, and for the operator once their second step is
done, it draws the page. An operator who still has to give that step gets the sign-in the accounts brought, in the
page's place. Once they have, the page draws and its heading gets the focus. For anybody else the site says what it says
of any address it doesn't have. While the answer is on its way nothing is drawn. When no answer comes, a quiet line says
so and offers to try again, without a word about an admin. After a "Try again" that worked, the heading of what is then
drawn gets the focus too. This only decides what is drawn. The API refuses the same calls by itself.

**Every card reads the same way.** Each card reads, on a host without accounts with the key the browser keeps. When the
API refuses, the card tells the home, so the home says it once for all of them. The cards share a base class for that
(`AdminCardBase`, a Template Method), and the refusal goes through `AdminAccess` (an Observer). `AdminGate` draws what
went wrong. Only on a host without accounts it also has a box for the key, and a saved key makes every card read again.
A card that couldn't be read says that the person may not have access or that the API didn't answer, which is true with
and without accounts.

**The frame has slots.** `AdminShell` is the sidebar, the phone's top bar and the content column. A site's small
layout fills its slots: `Brand`, `Links`, `Top` and the page, plus the way back. An empty slot leaves no gap. A
framework page names `AdminFrame`, which draws inside the layout the site set. The frame's words are English on
every site.

*Decided in:* F127.8, F144, [ADR 0120](../adr/0120-nothing-is-hand-wired-from-the-framework.md).

### 6. What a site can opt into

**Accounts, through two seams.** The account pages and their client are
[LouisAgent.Web.Accounts](LouisAgent.Web.Accounts.md), a library on top of this one that a site opts into. All
this library knows of accounts is two interfaces. `IAccountMenu`, declared beside the chat's profile menu, is for what
is shown of a person: are there accounts, who is signed in, which home or company they use and whether they have more
than one, the sentence that says so (`UsingNow`), whether the way to the admin is shown (`ShowsAdmin`), the labels,
load, changed, sign out. The profile menu and the sidebar both ask it. When a site registered nothing they hold
`NoAccounts`, a Null Object, so the guest's menu draws with no branch for that case.

`IAccountAccess`, in `Access/`, is for what a person may do. The API client asks it whether their home or company is
gone, as part 2 tells. A view of something that belongs to the host itself, such as the workspace's git or its files,
asks it `MaySeeHostAsync` and draws nothing on a no, since the API would answer that person nothing. The page someone
lands on after a change asks it once for the words that say where they are now. `AddSiteAreas` registers
`NoAccountAccess` when no area brought the real one. It says yes to every view and asks nothing of the API, so a site
without accounts works as it always has.

The same interface says what stands between a person and the admin, as an `AdminDoor`. Without accounts that is a
`Key`: the pages draw, and the key is asked for once the API refuses. With accounts, who is signed in decides. The
admin is `Open` to the operator, or it waits for their `SecondStep`, and to anybody else it is `NotThere`. While
nobody knows yet it is `NotKnown`, and nothing of the admin is drawn. `AgentApi` goes by the same answer, through
`CallAccess`: a call carries a key, the admin's or the chat's, only where the door is a `Key`. A browser that still
keeps one has the door read with its first call, whichever call that is, since both have to go once there are accounts.
When the API refuses an admin call, it has the door read anew, and `AdminDoorChanged` tells the page. The component that
asks for the operator's second step comes from an area, as `SiteArea.OperatorSignIn`, and the admin finds it in
`SiteAreas`. So this library names the place and never the sign-in.

Every call to the API still says it is the app's own, with an `X-Requested-With` header. That is what lets a
signed-in person's cookie count in place of a key.

The router lists what a site opted into. The eval pages that were a library of their own were deleted with the old
evals (F126.1); the new ones are drawn as an area of the admin in F126.3.

*Decided in:* CL30, CL57, [ADR 0089](../adr/0089-the-account-client-is-a-library-a-site-opts-into.md).

### 7. How it looks and moves

**A component's styles sit beside it.** A rule that one component draws is in its `X.razor.scss`. The build scopes
it and bundles it into the site's `{site}.styles.css`, which the site links once. The globals are Sass under
`Styles/web/`: what every page shares, what a site's own pages draw too, and what a theme overrides. A site lists
them in its own `app.scss`, so it gets one CSS file in the order it chose.

**Bootstrap, the code colouring and the fonts travel with the library.** Every page is laid out with Bootstrap, and
some colour the code they show with highlight.js. Both sit under `wwwroot/lib/`, just as their makers ship them, each
with its licence beside it: Bootstrap 5.3.3, its styles and its script bundle with Popper inside, and highlight.js
11.11.2 with its PowerShell and Dockerfile grammars. A site's `index.html` links them at `_content/LouisAgent.Web/lib/`.

The words are set in Geist, code in Geist Mono and the sign-in button in Google Sans, carried under `wwwroot/fonts/`,
each family beside its licence. A site takes them with one line of its `app.scss`, for the sheet
`web/settings/_fonts.scss`. Each family comes in parts: the Latin letters, the extended Latin ones and, for code, the
signs file trees are drawn with. A browser fetches only the parts a page's letters need, and shows a fallback until
they arrive. Other alphabets have no part of their own, so they fall back to a system font.

So a page keeps its layout and its faces with no other company's server in reach, and that company never sees the
visitor. The code-review app is the exception for its two terminal fonts, which it still fetches from Google. The price
is that a newer version is ours to fetch. A test holds each file to its fingerprint, so raising a version means changing
the file and the fingerprint together, and git is told never to change the line endings under `lib/`.

**Colours go by name.** They use Bootstrap's names, or a `--web-` name where Bootstrap has none, and no rule holds
a fixed colour. `web/settings/_colours.scss` is what a site with no colours of its own gets: the Console theme,
black and white with metallic greys, plus a muted red and an amber. A site's colours come after it and win.

**A look is a theme and a style.** A theme is a set of values a site can wear, and a style is light or dark. The
framework holds only what the two sides agree on, and names no theme of its own. A theme is a `SiteTheme`: an id,
which goes into the page and into the selector of its stylesheet's blocks, and the name a person reads on a switch.
The id is checked when the theme is made, lower-case letters, digits and hyphens only, so nothing in it can break
out of the attribute or the selector. An area brings a theme in its `Theme` slot, as part 1 says. The themes
themselves, glass, flat and After hours, live above this library in [LouisAgent.Web.Themes](LouisAgent.Web.Themes.md),
and a site offers the ones it names among its areas.

The page says which look is on with two attributes on its `<html>`, `data-theme` and `data-style`. A theme's
stylesheet writes one block of values for each style, under a selector such as
`:root[data-theme="glass"][data-style="dark"]`, so the two attributes pick the block. Every site's `index.html`
writes `data-style="light"`, since a first visit is light whatever the device prefers, and it writes the theme its
areas give first: `data-theme="glass"` on the starter, `data-theme="after-hours"` on louis-agent.dev, and none on a
site that offers no theme. `SiteLook` holds the words both sides use: the two attributes, the two keys the browser
keeps a visitor's pick under, `site.theme` and `site.style`, and the default style.

**A site can let the visitor's clock pick the style.** Light is the default, but a site can say that its style
follows the visitor's own clock until they pick one: dark from five in the afternoon until eight in the morning,
light the rest of the day. It says so with one more call where it names its areas, `StyleByClock()`, which
registers a small `StyleByClock` record and nothing else, and its `index.html` says the same with a third attribute,
`data-style-by="clock"`. The file still writes `data-style="light"`, so a page that runs no script, such as a
search engine's or a link preview's, sees light. The clock is read only in the browser, by the first paint (part 7),
since the host never learns the visitor's hour. The two hours are the framework's, the same for every site, and
`SiteLook` names them beside the attribute and its word, so the tests read them from one place. louis-agent.dev
turns it on; the starter, the code review and the framework's own site don't, and open light at any hour.

**What a theme sets.** A colour can't say "glass", so beside the colours `web/settings/_surfaces.scss` names the
surfaces too. A pane, which is a card or a panel, has a fill, an edge, a rim drawn as its edge line, a light inside
its corners, a shadow, a blur and a corner. A pane that answers the pointer, such as a card you open or a tile you
pick, has a hover of its own: how far it lifts, an edge and a shadow, the last two written as shadows. A pane that
floats over the page, such as a menu's list or the way back up, has the shadow it throws. A veil, a thin sheet
laid over what is behind it such as the showroom's rail and its dock, has a fill, an edge and a blur. An inset, a piece set into the page such as the chat's card or a field,
has a fill and an edge, the page's colour and the hairline. A tray, what holds a group of things together such as
the days of what shipped on the now board, has a fill, an edge, a shadow, a blur and the room inside it. The
framework sets none of them, so such a group sits on the page, and a theme with depth may draw a card there; the
surface tool's `tray` draws it from those five names. A bar, which is the header or the footer, has a fill, an
edge and a blur. A dock, which is the agent's bar at the page's foot, has a fill, an edge and a blur of its own, a
bar's until a theme says otherwise; where the words go in it is sunk, with a fill, the shadow that sinks it and
the shadow it has while it is typed in; and a chip that floats over the page has a fill, an edge and a blur, a
pane's until a theme says otherwise. The main button has a fill and the ink on it, the second one an outline, and
both the shadow a button stands on. The mark has its disc,
its gloss and its letter. Then come the colour of you and of the agent, and five steps of violet. A code word, a
word of code in running words, has a fill, an ink and an edge, the brand's pale violet chip with deep violet words
and no line until a theme says otherwise. Beside a pane's corner stand four more corners, by what wears them: small
(6), such as a menu's row or a code word; a block (10), such as a listing of code; a window (18), such as the search
window or the agent's panel; and a pill (999), round at its ends, such as a doc link or a listing's Ask and Copy. A
field's box has a corner of its own, `--web-field-radius`, the small corner a box always had until a theme says
otherwise: a theme that draws a field as a pill sets the pill, so the ring round a field in use follows its
drawing, and a box of several lines keeps the small corner whatever the theme. A button's corner is `--web-press-radius`, the
pill a button always was until a theme says otherwise, and glass, flat and retro set the pill. The space just
above a `.btn` is drawn from `--web-press-hang`, a background that is `none` until a theme says otherwise. Only the
`.btn` family hangs: a piece drawn by the surface tool's press under a class of its own, such as the form's submit
button, the guide's door or the bar's chips, doesn't. A theme
may hang two thin lines there, written in the sheet in the current colour. That colour is the fill's on a filled
button and the words' own on an outlined one. Glass, flat and retro set `none`.

A button or a switch the keyboard is on shows a ring round it, so someone who moves with the Tab key sees where
they are. A theme may draw that ring itself, as a drawing laid just outside the piece. Where a theme draws none,
the piece keeps the plain ring a link gets: an outline in the brand's colour, two pixels clear of the piece. How
thick it is comes from `--web-plain-ring-width`, two pixels until a theme says otherwise. A theme that draws its
own ring sets 0, so the two never show together. The surface tool's `focus-drawn` says the outline in full,
because Bootstrap's own rule turns a focused button's outline off.

A card has names for its words, so a theme can light a card at night and still write on it. There are eleven, one
for each text and line colour a piece inside a card reads: `--web-pane-ink`, `--web-pane-bright`,
`--web-pane-text`, `--web-pane-soft-text`, `--web-pane-quiet-text`, `--web-pane-faint-text`, `--web-pane-link` and
`--web-pane-line`, and the three colours a status writes in. Those are `--web-pane-done-text` for what is done,
`--web-pane-ok` for what is in place and `--web-pane-warning` for what is still open, which a tile's badge writes its
words in. The card's tool, `pane`, sets the page's own names again from them inside the card, as Bootstrap's colour
modes do for one element. The card sets no colour of its own, since what holds it may give it one, as a demo's mocked
site gives its cards the business's ink. A word that no rule colours takes its colour from what the card stands in,
so on a lit card it can still be the page's pale one.

A card has names for its grounds as well. A piece inside a card often draws a small ground of its own: a status pill
or a well on the menu's colour, a chat's bubble on the page's, a room on a panel's, a field on an inset's. On a lit
card those grounds would stay the page's dark ones under the card's dark words. So there are four more names, one for
each ground such a piece reads: `--web-pane-page-fill`, `--web-pane-panel-fill`, `--web-pane-menu-fill` and
`--web-pane-inset-fill`. The same tool sets the page's `--bs-body-bg`, `--bs-secondary-bg`, `--bs-tertiary-bg` and
`--web-inset-fill` again from them inside the card, and draws no ground itself, since the card's fill is the pane's.
A float does both, its words and its grounds, only while it wears a card's fill.

A plain tag has a name for its words too. Its chip is drawn on the menu's ground, which a lit card makes light, so
the tag can't simply keep the colour of what holds it. It writes in `--web-tag-ink`, which is `currentColor` until a
theme says otherwise, and a card sets that name again from `--web-pane-tag-ink`, as it does its other words.

A colour a rule lays see-through reads a name's numbers, `rgba(var(--bs-secondary-bg-rgb), .8)`, not the name
itself, and the colours tool writes both forms from one value so they can't disagree. So a card sets the number form
again beside the plain one, wherever the page has both: the three status colours (`--web-pane-done-text-rgb`,
`-ok-rgb`, `-warning-rgb`) and the page's, a panel's and the menu's grounds (`--web-pane-page-fill-rgb`,
`-panel-fill-rgb`, `-menu-fill-rgb`). Without them a showroom cue whose turn had come, which lays a panel's ground
see-through under the card's strongest words, stood on the page's deep violet at night, dark on dark.

Last, a word placed straight in a card with no rule of its own takes the card's own words, `--web-pane-words`. The
card writes that colour inside `:where()`, so a piece's own colour still wins. In a global partial the rule weighs
nothing, and in a component's own sheet it carries only the scope's one attribute, so a piece's class beats it there
too. A colour that only comes down from what holds the card never beats a rule on the card itself, though. So a
holder with words of its own sets `--web-pane-words` too, as a demo's mocked site does in the mock tool's `wears()`,
and its cards write in the business's ink. It is `currentColor` until a theme says otherwise, the colour such a word
always had.

A card given a glass colour (a piece's `GlassLook`, written on it as `data-glass` with its share) fills itself with
that colour at the share it asks for, the rest see-through. The share is never less than the theme's
`--web-glass-least`, which is 0% until a theme says otherwise. A theme whose cards are lit sets it to 100%, so a
tinted card stays lit under the card's dark words instead of letting the page show through.

Each of the card's twenty-three names is the page's own until a theme says otherwise. Glass, flat and retro set the
page's own through one mixin of values in the themes project, `page-own`, so no card in them changes.

A step's number has its six names, the main button at rest drawn as a circle until a theme says otherwise. A shop
window's sign has two, its plate and its words, `--web-sign-fill` and `--web-sign-ink`, a plain tag's chip in the
words of what holds the window until a theme says otherwise. The line
that says the agent is working has its light, the strongest ink until a theme says otherwise. Last come
the drawings a theme may lay on a piece, one name for each part and state, such as `--web-art-pane-rest` and
`--web-art-press-hover`, which a theme sets to a drawing's address; the framework draws none, so each is `none`.
Each name is set to the look the framework draws with no theme, so a site that names none looks as it always has.
Every site lists the sheet straight after the colours, so its own values still come after both. A theme sets
every colour name and every surface name, once for each style.

**A sheet says what a piece is, and a tool draws it.** Take the chat's box you type in. Its sheet doesn't write a
background, a border or a shadow. It says the box is a pane that floats, and that it is lit while you type, and
the surface tool writes the lines from the names above. So glass makes the box a sheet of glass and flat makes it
a plain card, and the box's own sheet never changes. The tool is `web/tools/_surface.scss`, a mixin for each kind
of surface, kept in files by what they are: the panes, the presses, the marks, the lines and washes, and what
only a conversation draws. Some kinds read a theme's own names, such as a pane, a field, a bar and a small piece's
hairline. Others are plain, such as a wash of a colour or a shadow thrown in it, and take the colour from the
sheet, so they follow a theme through its colours. A kind writes its lines where it is included, so the tool adds
nothing to a stylesheet by itself.

**Depth is always the theme's.** A shadow under a piece and a blur behind it are read from a theme's names, never
written as numbers, since a theme can only switch off what asks it. A dialog over the whole page, such as the
search window, floats by the theme's floating shadow (`hovering`), and what is behind a piece is blurred by the
pane's blur, or by another of the theme's blurs it names, such as the veil's behind the search window (`frosted`).
The row a chat is typed in floats the same way, and while it is typed in it keeps a pale ring in the brand's colour
beside that shadow (`typed-in`, which the chat's other box wears through `lit` too). The send throws the press's
shadow (`press-shadow`), the same at rest and under the pointer. A visitor's message and a code block take the
small shadow, `--bs-box-shadow-sm`, and a tool row and a helper's card the raised piece's. So flat, which sets
those names to none or to its hairline, draws a line or nothing, and glass draws its own soft shadows. The line
that says the agent is working is a band of light that runs along its words, and its colour is the theme's
`--web-working-light`: a theme that sets it to the words' own grey shows plain words. And the framework lays
nothing over a page, so its ground is exactly the colour its theme says.

A few things every page shows are drawn once, in the base sheet, so the value a theme sets is the one a visitor
sees. The ring round whatever the keyboard is on is written in `base/_elements.scss` and nowhere else: a later
sheet that drew it again would win on every page. A page's small topic line above a heading is written in the
theme's purple, which each theme makes dark enough for its light page and light enough for its dark one. A quiet
control such as the search button or a listing's Ask and Copy is a chip, and a chip is drawn with the theme's chip
line and, under the pointer, its hover line, so only the second button wears the press's outline. And a word of
code in running words, on a site's page or in one of the agent's answers, is drawn by the tool's code word from
the theme's three names for it, never in Bootstrap's pink; the code inside a listing is not a code word. A code
word that would not fit its line may break anywhere, so a long path never pushes a narrow page wider than its
screen; one that fits is drawn as it was.
`LinesAndInksTests` holds the four.

A test holds every sheet to this. `SurfacesAreDrawnByTheToolsTests` reads each sheet of this library, and of the
libraries built on it, the account pages, the docs', the framework's and the packs' views, a line at a time, and a line that sets a background, a border, a shadow, a blur or an outline from a colour, a name or a
gradient counts as drawn by hand. No sheet may, and one that does fails the test. The tools themselves and the
settings are not read, since that is where the drawing lives.

The showroom's mock website is the one place that wears a business's colours and not the site's. A mock sets
`--mock-brand`, `--mock-page`, `--mock-ink` and its other colours from the business's data, and the mock website
is drawn from those. What every website has is still drawn by the surface tool: its header and foot are a bar, a
place's card is a pane and its main button is a press. For that the mock sets the names the surface tool reads to
the business's colours, on its header and on its page, and lays no drawing of a theme on them. So the pieces go
through the same tool as the rest of the library, and the agent's chat beside the website keeps the site's own
look. What only a mock has is a second tool, `web/tools/_mock.scss`: a header's ruled or doubled line, a photo
washed in the brand's colour, the browser's window and its bar, the widget's ring and glow, and the spotlight on a
place the agent shows.

**The visitor picks the look with a switch.** `LookSwitch` is two small groups of buttons: the site's themes, by
name and in the order named, when it offers two or more, and Dark and Light when it offers any. A site that offers
none gets nothing. The three frames draw it themselves, so a site writes no line for it: `SiteShell` in its
header's actions before the site's own, `ChatShell` in its settings before the site's own, and `AdminShell` at the
foot of its sidebar, above the way back. Each frame asks `SiteAreas.OffersThemes` before it makes room. On a phone
the header's actions take a row of their own between the brand and the menu, and the two groups may wrap. Each
group is the theme's group and the choice that is on is its main button, so in glass the switch wears the glass
drawings and in flat it keeps flat's plain pill and violet.

A press marks its button and asks the switch's module to pick. The module writes the theme or the style on the
page's `<html>`, so the theme's block takes over at once, and keeps the word in the browser under the key
`first-paint.js` reads, so the next page and the next visit open the same way. Nothing is sent to the host. A
theme's id is checked before it touches the page, and a style must be light or dark. Once drawn, the switch asks
the module which look the page is in, so the right buttons show pressed, and listens for the browser's storage
event, so a pick made in another tab of the same site is put on this page too and the switch follows. A theme the
browser remembers that this site doesn't offer is put back to the site's first, so a site that offers one theme
always opens in it.

![The look switch holds which theme and style are on, in two groups of buttons. Three frames draw it, it reads the site's themes and words, and its module writes a press on the page and calls back when another tab picks](diagrams/LouisAgent.Web-components-look-switch.svg)

**A script is a module beside its component**, or shared under `wwwroot/js/`. Each is imported the first time its
component draws and let go when the component is disposed. The paths are named once, in `FrameworkScripts`. A
script names a problem, and the site's `ChatText` says it. `FrameworkModulesTests` holds that rule.

One script is listed by the site itself, `first-paint.js`. It applies what the browser remembers before the first
paint, so nothing jumps: the theme and the style a visitor picked, the sidebar's width, whether it or the work panel
is hidden, and whether the page may move although the system asks for less. A remembered style is applied only
when it is `light` or `dark`, and a remembered theme only when its id is made as a theme's is. With nothing
remembered, the page keeps what its `index.html` wrote, with one exception. When the page's `<html>` says
`data-style-by="clock"` and no style is remembered, the script reads the hour on the visitor's own clock and writes
`data-style="dark"` from 17:00 until 08:00 and `light` the rest of the day. A remembered style is read first, so a
visitor's pick always wins, and the clock writes nothing into the browser's storage, so its answer never becomes a
pick: a visitor who never picks sees night in the evening and dusk by day on every visit. It sets the style only,
whatever the theme. The look switch reads what is on the page when it is drawn, so it shows the clock's style too.

*Decided in:* CL31, CL58, F151.1, [ADR 0093](../adr/0093-a-script-is-a-module-beside-its-component.md),
[ADR 0094](../adr/0094-a-components-styles-sit-beside-it.md),
[ADR 0124](../adr/0124-a-sites-look-is-a-theme-and-a-style.md).

### 8. General parts for any page

Some parts know nothing of chats, demos or admins, so any page of any site can use them.

**Line icons** (`Controls/Icons/`). `LineIconView` draws one icon as inline strokes, in the colour and at the
size of the words around it. A screen reader passes over it. The icons are the diagrams library's one set, so a
page and a diagram never hold two copies of a drawing. A site's own drawing, such as a business's mark, is a file
in the site's `wwwroot`, and `MarkImage` draws it, filling the place it is put in, which a screen reader passes over
too since the name beside it says whose it is. It takes the site's own class after its own, so a site gives one
picture a look of its own in its partial, such as a crop on a phone.

**A stage, and what stands on it** (`Controls/Staging/`). There are four parts here, and each can be used alone.

The first is the stage itself. `LitStage` puts a light from above, a pool of it on the floor and the floor's lines
behind whatever it holds. Its colour is an accent. With none, it is the colour of the place it stands in. The
colour changes slowly when it changes, and at once for a visitor who asked for less motion. A page that keeps
empty room under the stage may let the light reach down into that room, by a variable the stage reads
(`--lit-below`).

The second is the deck. `Deck` draws any items through the caller's template: one forward in the middle, the rest
behind it in depth. An arrow at each side, the keyboard's arrows, or a press on an item behind asks for another to
come forward. What an item behind holds can't be reached until it is forward. `DeckPlace` is the deck's one rule:
how far from the middle each item stands, counted the short way round.

On a wide screen the deck's items together lean a little towards the mouse while it is over the deck: at most 7
degrees sideways and 5 up or down, with the mouse at an edge, and straight again when it leaves. The deck's
module writes how far as two numbers on the deck, and the styles turn the items by them. It is only how the deck
looks, so nothing the page holds changes. A finger is not followed, and a visitor who asked for less motion gets
no lean.

On a screen up to 900 wide there is no room for depth, so the same items are a row. The styles make the row: each
item upright, most of the row's width and never wider than a phone's, with its neighbours showing at the sides
and no arrows. The browser does the swiping, and is told to stop on each item. The deck's module does the two
things styles can't. When a swipe comes to rest it says which item stands in the middle, and the deck asks the
page for that one, as an arrow would. When the page puts another item forward, it brings the row to it. On a wide
screen nothing scrolls, so of these two the module does neither. The place that uses the deck lets go of the
height it gave, since the row is as tall as its items.

The third is the window. `FramedWindow` is a bar like a browser's, with an address word, then a body. The body
can't outgrow the frame or be scrolled inside it, unless the window says it scrolls, as a whole website in it does.
A window can also hold a head under its bar and a column beside both, take a site's own classes and attributes, and
let its address load: each time it changes, the address glows and a line runs under the bar, drawn afresh so both
play again. The showroom's mocked websites are such a window, their header its head, their page its scrolling body
and their chat the column beside. The framework offers three bodies, which hold no words of their
own. `SiteBody` is a website with its chat: a photo with a name and a line over it, and one question, its answer
and one thing the agent showed. The website's words stand on its photo over a dark shade, so they are light in
every look, and the question is the chat's own bubble for a visitor's message. The thing shown is a `ShownCard`,
which the site fills with words and the body draws as a small card: a photo if the site gives one, a name in bold
and a few words. The body goes by the width of its window, not the screen's: the frame's body is a container its
content can measure. So the website's line is a share of the window's width, within limits, and in a window up to
400 wide, a phone's upright one, the website stands over its chat, and only the website's name and line and the
chat's question and answer are drawn. `WorkBody` is panes of work, each a heading over plain lines. `PlainBody` is
for a thing with nothing of its own to show yet: its icon, large, over its name and a line.

The fourth is the dock. `Dock` is a row of icon buttons drawn from `DockItem`s, with a divider where the group
changes. The current button shows its name, and the rest keep theirs for a screen reader. On a screen up to 900
wide the dock is its icons only, so it fits a phone: the current one keeps its tint and ring. Each button carries
an id, is marked as a card of the page, and says its name as the card's title, which is where the page's list for
a site's guide reads it. A button whose item names what it brings up (`DockItem.Shows`) also says it controls
that, so a site's guide lights the thing shown and not the button.

The deck and the dock share one idea: **the page owns the choice.** Which item is forward or current comes in from
the page, and the part only says what the visitor asked for.

**A loader** (`Controls/Loading/`). When a page waits for something, `Loader` shows the outline of what is coming,
so the page keeps its height and a visitor sees where the answer will land. A page writes one line: its words for
what it is waiting for, and a shape from `LoaderShape`. *Lines* is a heading bar over a few lines of words, for a list
or a paragraph. *Window* is a heading bar over one card's outline, for a card or a tile. *Board* is a window beside
lines, in Bootstrap's two columns that stack on a phone, which is the now board's shape. The shapes are named on the
one control, a skeleton, so every page that waits draws the same outline the same way, and a new kind of wait is a
new shape here rather than an outline copied onto a page.

The page's words sit in the loader out of sight, so a screen reader reads them where they stand, and the outline is
hidden from it. The loader is no live region, which a screen reader would speak aloud: its words are there from the
first paint, and a live region speaks only of what changes after that. Each piece of the outline is a fine line in the theme's violet
round a faint fill of it, drawn through the surface tool, and a window takes the theme's own card corner, square in
After hours and round in flat and glass. The control reads only names every theme already sets, so no theme sets
anything for it. For a visitor who allows motion, each piece's light rises and falls twice, one after another down
its column, and the whole outline is still and lit again by four seconds. WCAG 2.2.2 asks for a way to pause motion
that runs longer than five seconds, so motion that ends sooner needs none. With motion turned down, nothing moves.

*Decided in:* F188, [ADR 0125](../adr/0125-a-site-is-configured-framework-components.md),
[ADR 0124](../adr/0124-a-sites-look-is-a-theme-and-a-style.md).

**Paper** (`Controls/Paper/`, `Paper/`). `PaperLink` is a link as it is printed: its QR code, its words and its
address written short. A link on paper can't be clicked, so this is drawn in its place when the page is printed,
and not on a screen. The code is the link as well, so a PDF read on a screen can still be clicked. A
`PrintableLink` is both at once, the link on a screen and its code in its place on paper.

A page that prints as itself stands in a `PaperSheet`. On a screen it changes nothing. On paper the framework's
paper stylesheet, `Styles/web/paper/_sheet.scss`, which a site lists among its styles with its colours in
`Styles/web/settings/_paper.scss`, makes it an A4 sheet: black and near-black ink on white, set on the page's root
so a sheet's margins print white too, the site's frame, its
corner and the guide left off, no button since paper can't press one, and the page's number at each sheet's foot.
The sheet sets only what belongs to the whole page, its bands and its headings, and each control's own layout on
paper sits beside it.

**The controls** (`Controls/`). The one place a raw HTML element may stand (ADR 0125): every page and view, a site's,
an area's and a pack's, is these controls given words and data, and the theme styles each one, so a page holds no
look of its own and could be put together by an agent. The fields (`Controls/Fields/`) are a label over a box and a
quiet line of help under it, in the theme's field look from `web/base/fields`: `TextField`, a line or a text area
whose kind (`TextKind`) tells the browser it holds an email, a password, a one-time code or a search, and which
hands back what is typed as it is typed; `NumberField`, `ChoiceField` (a choice among an enum's members, each in the
words it is given) and `CheckField`, whose boxes are Blazor's own `InputNumber`, `InputSelect` and `InputCheckbox`,
so reading what was typed is Microsoft's. A choice field's open list is the theme's where the browser can hand it
over: the select stays the browser's own, with its keys, and `web/base/fields` asks for `appearance: base-select` on
the select and its list together, inside an `@supports`, then draws the list as a float on the menu's colour with the
chosen item tinted and ticked. A browser that can't hand it over keeps its own list. A field that can't be changed
shows quiet words and a pointer that says no. `DataTable` (`Controls/Tables/`) draws rows in the admin's table look, its
columns declaring themselves inside it as `Column`s, each a text or other controls, and a quiet line when there are
no rows. `Figures` and `Figure` stand values over their names; `QuietLine` says something softly, and sets one part of
it in bold (`Bold`) where its words have a `{0}`, such as an email; `Notice` (`Controls/Labels/`) is a line a person can
close, named by its own words for a screen reader, with a name for its button (`CloseLabel`), a place for layout classes
(`Class`) and a way for the page to give it the focus (`FocusAsync`); `Panel` (`Controls/Cards/`)
is the theme's pane with label words over its heading, the one panel every page uses; `PageTop` is a page's title,
its line and its actions, apart from `Meta/PageHead`, which says what a page is to a search; `ActionButton` and
`ActionLink` are the theme's quiet button, one doing, one going.

The rest follow the same idea, a shape a page repeats drawn once. Words in running text are `Prose/`'s: a
`Sentence`, a part's summary among them, an `ItemList` of `ListItem`s, a `Quote`, and `TextPiece` and `PartGroup`,
a piece of a line or a block named by its part so a test finds what it holds, with no look of their own. A link
is `Links/`'s `PlainLink`, `ChipLink`, `Breadcrumbs` or `TurnLinks`, and a button that stays on the page is
`Actions/Buttons/`'s `PressButton`, drawn by the same `ButtonKind` as `LinkButton`, both asking `ButtonKinds` for
its classes. It can be off for a while (`Disabled`), such as while its press is on its way. A browser takes the focus
from a button that is turned off, so the one that was pressed takes it back once it is on again. In `Rows/`, `RowLink` makes the whole row a link and `RowButton` makes it a button, and the two share one
look. A button row has its heading, a second line if you give it one, and whatever you put at its end, such as a count
or an arrow. A screen reader reads all of it as the button's name, so an arrow that is only decoration should hide
itself with `aria-hidden`. A long name wraps, breaking a word if it has to, and the end keeps its place, taking half
the row at the most. The row is at least 52 px high, and a press calls `OnClick` once. A disabled row does nothing and
is written in the theme's quiet words rather than faded, so a row that waits can still say why. It takes the focus back
as a `PressButton` does, and a page can also put the focus on a row itself (`FocusAsync`), as when the row that was
pressed is gone. A row can be the `Current` one, the one the person is on now, which it shows and a screen reader says.
`RowList` stands rows one under the next as a list, which a screen reader counts, for a place that would otherwise put
space between them, such as a card. The same folder holds
`SignedRow` and `ToneText`, words in the colour of what they mean, a status a screen reader reads out when asked. A
check that met or missed is `Checks/`'s `CheckLine`, its tick in the framework's green (`--web-ok`) and its cross in
the red (`--bs-danger`), never Bootstrap's success, which is a visitor's messages. A choice of a few is `Switches/`'s
`ChoicePills` or `LinkSwitch`, and a field takes any values (`ChoiceField`), an enum's members by default. A
workspace tool draws with `Workspace/` (`SplitView`, `FileView`, `CodeView`, `DiffLines`) and `Explorer/` (a tree of
folders and files, a side pane). Counts over days are `Charts/`'s `TrendBars`, and what has been used against a limit
is its `UseMeter`, words over a thin bar a screen reader reads as a meter.

A business's website is drawn from them too, which is what the showroom's mock kit became: `BrandBar`, a brand's
mark, name and tagline with what follows it; `MenuButtons`, a row of pages as buttons; `FactList`; `PhotoHero`;
`PhotoSection` and `PhotoCard`; `PageView`, a page within a page, hidden while another shows; `PriceList`;
`ChatPanel`, a chat's panel with its window buttons; `ChatColumn` with a `PromptButton` to tap; and the
`FramedWindow` around them. Each takes a site's own class, and a one-off look is that class styled in a global
partial led by it, so it outweighs the control's plain scoped look: the mock's look lives in
`Styles/web/showroom/`, forwarded by each site that shows the showroom (ADR 0125).

The test `PagesHoldNoHtmlTests` finds every page and view outside `Controls/` that holds an HTML tag; its list of
those still waiting is empty, so one that grows a tag fails.

**Editing** (`Components/Editing/`). Pieces for a page a person edits. The framework decides nothing about how a
site edits its pages. There is a group of fields under a heading, words as chips, and list edits that each give a new
list. `Inline/` is for a page edited where it stands: click the words, a box with a tick and a
cross, Enter keeps and Escape drops.

*Decided in:* F134.1 (icons and the stage), FX154 (paper), F142 (editing).


![The framework's web: a site's pages in the chat's and the admin's frames, and the API they call](diagrams/LouisAgent.Web-diagrams.svg)

![The types: shells for a site's frames, one runner for a chat's turn over the agent API, the chats kept in the browser and an address for every place](diagrams/LouisAgent.Web-interface.svg)

## Structure

This section is for looking a file up, not for reading through. Each row is a folder and what is in it.

| Path | What's in it |
|---|---|
| `Api/` | `AgentApi`, `AgentApiException` (an error with its status). The events are the session-stream reader's `SessionEvent`s (`LouisAgent.SessionStream`). `Api/Budgets/`: `BudgetApi`, a chat's calls to the site's budgets (its visitor's day, its ask, going on) |
| `Access/` | `IAccountAccess`, what the web asks of accounts about what a person may do, and `NoAccountAccess`, the answers when a site has none; `AdminDoor`, what stands between a person and the admin; `CallAccess`, which key a call carries and what a refusal says of the person |
| `Api/AskedToolset.cs`, `Api/ScriptLanguage.cs` | The browser side's own copies of the names it uses (it cannot reference core); a test in `api.tests` checks them against core's, so they cannot drift (ADR 0043) |
| `Chats/` | The records (`Chat`, `Turn`, `Block`, `BlockKind`, `Attachment`), the stream's folding (`TurnStream`, `Delegation`, `WorkStatus`, `RolePhases`, `SubagentAnswer`) and `ChatRunner`. `Chats/Playing/`: `TurnPlayer`, a stream of events played into a turn, the same for every way a turn starts, and `MessageRefusal` with `MessageRefusals`, why the API refused a message. `Chats/Files/`: `AttachmentReader`, the files a person picked, read into the next message. `Chats/Approvals/`: `PendingApproval` with its `ApprovalState`, `ApprovalAnswer`, `DecisionSent` and `ChatApprovals`, a turn's requests for approval and the answers sent to them, and in `Skills/` `DraftedSkill` and `SkillAnswer`, the skills made and the decisions sent; the calls are `Api/Approvals/ApprovalApi`, the cards `Controls/Turns/Approvals/ApprovalCard` and `SkillCard`, its words `Text/Approvals/ApprovalText` on `ChatText`. `Chats/Asks/`: `ChatAsks` and `BudgetAskWatch`, a stopped chat's ask checked and going on. `Chats/Words/`: `ChatWords`, a new chat's title and an error in the app's words |
| `Chats/Calls/` | `CardCall`, `OfferCall`, `Offered`, `OfferChoice`, `CardsLast`, `CallWords` (the answer an offer or a form carries): the tool calls the chat draws (F127.4.1); `Windows/`: `WatchedAsk`, an ask shown in its agent's window, and `WindowAsk`, the ask handed to that window with its chat's secret |
| `Components/` | `CurrencySwitcher`, its C# in its `.razor.cs`. The turn's views, `TurnView`, `BlocksView` and `DelegationCard`, are controls in `Controls/Turns/`, `DrawnCard` is in `Controls/Graphs/` and `OfferCards` in `Controls/Questions/` |
| `Components/Areas/` | `SiteAreasServices` (`AddSiteAreas`), `SiteAreasBuilder`, `SiteArea` and `SiteAreas`: how a site names its areas (F127.6); `PerViewServices`, which registers a part one per view and refuses a site's own that isn't |
| `Components/Areas/Themes/` | `SiteTheme`, a theme's id and name; `SiteStyle`, light or dark; `SiteLook`, the attributes, the remembered keys, the default style and the clock's attribute and hours both sides share; `StyleByClock`, what a site registers when its style follows the visitor's clock |
| `Controls/Site/Looks/` | `LookSwitch`, the switch a visitor picks the look with, and its module `LookSwitch.razor.js`; `PageLook`, the look the module reads off the page (F151.3) |
| `Controls/History/` | `Timeline` and `TimelineEntry`, entries newest first with their dates in a column of their own, ruled or close rows, an entry's title optional (FX191) |
| `Now/`, `Now/Reading/`, `Now/Phases/` | The now report's records, `NowReport`, `BusyItem`, `ShippedDay`, `ShippedItem` and `Milestone`, with `NowJson`, their wire's one options object; `NowApi`, how a page asks its host for the report; `WorkPhase`, a busy item's phase (F172) |
| `Controls/Loading/` | `Loader`, the outline of what is coming while a page waits, in a `LoaderShape`: `Lines`, `Window` or `Board` (F188) |
| `Controls/Now/`, `Controls/Tiles/PartsProgress.cs` | `NowBoard`, a report drawn as busy tiles, shipped days in a tray and the milestones; `LiveNowBoard`, a `/now` page's body that asks the host and draws it; `NowWords` and `LiveNowWords`, their words and sayings, keyed by `NowPart` and `LiveNowPart` in `Parts/`; `PartsProgress`, a tile's parts bar (F172) |
| `Controls/Facts/` | `FactStrip` and `Fact`, a few figures over what they count on one of the theme's panes (FX191) |
| `Controls/Hero/`, `Controls/Cards/`, `Controls/Labels/` | Beside `SiteHero`, `CardDeck` and `Tag`: `ProfileHero`, a person's hero beside their photo; `ShopWindow`, a shop's lit window with its sign over it and a slot inside; `Panel`, a still pane with label words and a heading, the one panel every page uses; `TagList`, a row of plain tags (FX191) |
| `Controls/Code/`, `Controls/Tables/`, `Controls/Site/Docs/` | `CodeListing`, code shown as text with a button that asks the site's agent about it and one that copies it, and its module; `ComparisonTable` and `ComparisonRow`, topics against columns; `DocsColumns`, the docs layout's three columns, and `PageAsk`, what a page offers to ask about itself |
| `Controls/Site/Search/` | `SiteSearch`, a site's search window over its own places, with the agent asked last |
| `Controls/Widget/Layouts/`, `Widget/Door/` | `WidgetLook`, what each `WidgetLayout` adds to the widget; `GuideDoor`, the door, `OpenAgentButton`, a header's button that opens the chat with Ctrl+I, and `GuideKeeper`, the guide a site keeps across layouts |
| `Controls/Widget/Door/Answering/` | `AnswerLine`, the widgets of one guide in line to answer, `Answerer`, one widget's place in it, and `PlaceWatch`, which tells the guide in place's answerer when its place is on screen |
| `Controls/Site/Addresses/` | `SiteAddresses`, the rule that writes a place's address and reads one back; the catch-all that opens a place is in [LouisAgent.Web.Places](LouisAgent.Web.Places.md) (F164.1) |
| `Controls/Graphs/` | `GraphView`, a flow drawn from a `GraphSpec`; `DiagramFigure`, any kind of the diagram engine's pictures drawn inline by its own renderer (F164.1) |
| `Components/Admin/`, `Components/Frames/`, `Layout/` | `AdminGate`; `AdminCardBase` and `AdminAccess`, every area's card on the home and the one ask for a refused key (F144), the card itself the control `Controls/Cards/AdminCard` and the admin's frame `Controls/Frames/AdminShell`; `Admin/Reset/`, Reset my session, `SessionReset` and its button `ResetSession` with its module (F153); `SiteFrames`, the site's two layouts; `AdminFrame`, the layout every admin page names, which asks what stands before the admin and hands over to the site's |
| `Components/Arrival/` | `ArrivalNotice`, the words that say once where a person is after they changed homes or companies, for any page they land on |
| `Components/Chat/Header/Menu/` | `IAccountMenu`, what the profile menu asks of accounts, and `NoAccounts`, the answer when a site has none (CL30); the real side is in [LouisAgent.Web.Accounts](LouisAgent.Web.Accounts.md) |
| `Components/Packs/`, `Components/Screens/` | `PackViews` and `IScreenView`, which component draws a screen; `PackMenu`, the packs area's sidebar links (the packs page, then a link per screen); `PackOffer`, what the packs offer, which the menu, the packs page and `PacksCard` read (F144); in `Table/`, `ScreenTable`, the default, with its cells; in `Acting/`, `ScreenActionButton`; in `Forms/`, `ScreenForm` and `ScreenRowsEditor` ([ADR 0086](../adr/0086-a-packs-screens-are-described.md)) |
| `Pages/` | `FrameworkPages`, the list a site's router takes; in `Admin/`, `Screen`, the one page every pack's screen opens on, `ScreenRow`, a row's form, and `Imports`, the Uploads page; `AdminHome`, the admin's home, `Overview` and `Packs` |
| `Components/Imports/` | `ImportCard`, an upload by default, which reads a file no bigger than the upload size `GET /v1/limits` answers, and `ImportForm`, the rules of when a preview or a save may run |
| `Components/Chat/` | `MessageList` and `ChatUsageBar`; the rest a chat is drawn with are controls: `Composer` and `ComposerButtons` in `Controls/Compose/`, `Notice` in `Controls/Labels/`, `Toast` in `Controls/Text/` |
| `Components/Chat/Shell/` | `ChatShell`, the whole frame, with `ChatOpening` and `ChatShellEmpty`, the two records it hands a site, and `ChatHandoff`, how a screen's button opens the chat with a draft |
| `Components/Chat/Sidebar/`, `Header/`, `Search/` | `ChatSidebar`, `ChatListItem`, `ChatMenu`, `LocationPicker`, `MotionToggle`; `ChatHeader`, `CreditsMenu`, `LanguageMenu`, `ProfileMenu`; `ChatSearch` |
| `Components/Chat/Composing/`, `Turns/`, `Panels/` | `MessageBox`, `ComposerTools`; `UserActions`, `AnswerActions`; `WorkPanel`, `WorkItem`, `WorkStep` |
| `Shell/` | The frame's state as plain classes: `ChatRenaming`, `ChatPreferences` (with `Location/`: `LocatedPlace`, `LocationProblem`), `ChatLanguages`, `ChatCosts`, `ModelNames` |
| `Search/`, `Content/` | `ChatFinder`, which matches the search; `Source` and `Sources`, a turn's sources |
| `Styles/web/` | The globals: `settings/_colours.scss` and `settings/_surfaces.scss` (the names a theme sets, F151.1), `tools/` (`_colours.scss`, both forms of a colour from one value; `_mock.scss`, how a mocked business's website is drawn in the business's own colours; `_surface.scss`, which hands on the files of `tools/surface/` under one name (the panes, the presses, the marks, the lines and washes, and what only a conversation draws, such as what you said and the line that says the agent is working), a mixin for each kind of surface, a pane, an inset set into the page, a field, a bar, a press, a quiet press, a chip, a tag, a well and a switch's group, a pane that lifts, is open or floats, a slab, a tint, an accent line, a marker and a progress line, the agent's mark with its rings, a bar that floats, a field lit from outside, a wash of a piece's own ink, a visitor's tag, a press that must be seen and the light that crosses it, a piece's own line and its colour under the pointer, a ring, a badge, a line in the brand's two colours, a pane lit while it is typed in, a veil, a panel, a chat bubble, a rule along one side, a hairline, an outline and a track, a word of code in running words, and the picked and showing drawings laid on a piece, each drawing its piece from the names a theme sets, its drawing over its fill, F151.4; `_window.scss`, `_chat-card.scss`, `_field.scss` and `_pressed.scss` draw through it; `_glow.scss`, the showroom's light in the one colour a demo has, with a mark for each piece it lights, which reads no theme's name; `_screen-answer.scss`, a mixin two screen components include), and the shared rules by concern in `base/`, `layout/`, `chat/` and `paper/` (the printed sheet, FX191); a component's own rules sit beside it (`Controls/Frames/AdminShell.razor.scss`, `Controls/Sidebars/Sidebar.razor.scss`, CL58) |
| `Controls/` | The one place a raw element stands (ADR 0125), a folder per shape: `Fields/` (`TextField` and its `TextKind`, `NumberField`, `ChoiceField`, `CheckField`, `PasswordField`), `Forms/`, `Tables/`, `Figures/`, `Text/`, `Prose/` (`Sentence`, `ItemList`, `ListItem`, `Quote`, `TextPiece`, `PartGroup`), `Lists/`, `Layout/` (`PageTop`, `Grid`), `Actions/` (`ActionButton`, `ActionLink`, `LinkButton`, `ButtonKind`, `ButtonRow`; `Buttons/`: `PressButton`, `ButtonKinds`), `Links/`, `Rows/`, `Checks/`, `Switches/`, `Charts/` (`TrendBars`, `UseMeter`), `Inputs/`, `Labels/`, `Questions/`, `Turns/`, `Recorded/`, `Workspace/`, `Explorer/`, `Frames/`, `Shells/`, `Sidebars/`, `Search/`, `Editing/`, `Widget/` (with `Bar/Talk/`: `AgentTalk`, `TalkDay`), and the site's shapes: `Bands/`, `Brand/` (`BrandBar`), `Cards/` (`PhotoCard`), `Sections/` (`PhotoSection`, `PageView`), `Hero/` (`PhotoHero`), `Menu/` (`MenuButtons`), `Facts/` (`FactList`), `Prices/`, `Compose/` (`ChatColumn`, `PromptButton`), `Icons/`, `Staging/`, `Paper/`, `Code/`, `History/`, `Loading/`, `Marks/`, `Now/`, `Showcase/`, `Strip/`, `Ticker/`, `Tiles/`, `Trails/`, `Graphs/`, `Site/`; the fields' look is the global `web/base/fields`. What stays in `Components/Site/` is built for one feature: the showroom and its mock kit, which draws with these controls |
| `Components/Editing/`, `Controls/Editing/` | Pieces for a page a person edits (F142). The framework decides nothing about how a site edits its pages. louis-agent.dev builds its CV's editor from them ([ADR 0122](../adr/0122-the-sites-cv-is-edited-on-its-own-page.md), the site's own). The controls in `Controls/Editing/` are `FieldGroup` (a few fields under a heading; the fields themselves are the controls'), `TagInput` (words as chips), and for a page edited where it stands `InlineEdit` (click the words, a box with a tick and a cross, Enter keeps, Escape drops, and plain words when nobody listens), `InlineForm` (the same for an item of several fields), `ItemTools` and `ItemAdd` (move, remove, open and add for a list on the page). The plain classes stay in `Components/Editing/`: `ListEdits` (add, take out, replace, move, each a new list), `EditedItem` (an item with the way to hand back a changed copy), and in `Inline/`, `PartChanges`, which gives a part a listener exactly when the whole has one |
| `Controls/Icons/` | `LineIconView`, a line icon from the framework's one set; `MarkImage`, a site's own drawing from its file (part 8) |
| `Styles/web/showroom/` | The mocked websites' look on the controls, one partial per part (`window`, `head`, `hero`, `places`, `pages`, `menu`, `foot`, `widget`, `live`), each led by the mock's own class |
| `Controls/Staging/` | `LitStage`. `Decks/`: `Deck`, `DeckPlace`. `Windows/`: `FramedWindow`, `SiteBody`, `ShownCard`, `WorkBody`, `PlainBody`, `WorkPane`. `Docks/`: `Dock`, `DockItem` (part 8) |
| `Controls/Paper/`, `Paper/` | What a page needs when it is printed (FX154): `PaperLink`, a link as it is printed, its QR code with its words and its address written short, drawn on paper only, in the ink of the page that prints it, and still a link in a PDF read on a screen; `PrintableLink`, the link on a screen and its code on paper; `PaperSheet`, a page that prints as itself, set by `Styles/web/paper/_sheet.scss`; `QrImage`, a code as a picture; `QrDrawing`, a code as data (the one place that names Net.Codecrete.QrCodeGenerator), and `PaperAddress`, an address written short |
| `Scripts/` | `JsModule`, the proxy that imports a module once and lets it go; `FrameworkScripts`, the modules' paths named once; `ChatModules`, the frame's three modules on one runtime (CL31) |
| `wwwroot/js/` | `first-paint.js` (the one script a site lists), `preferences.js`, `dialogs.js`, `download.js`, `shortcut.js` (shared modules); a module beside its component sits with it (`Components/Chat/Shell/ChatShell.razor.js`, `Components/Chat/MessageList.razor.js`, `Controls/Turns/TurnView.razor.js`) |
| `wwwroot/lib/` | `bootstrap/` and `highlight/`: the files carried from their makers, unchanged, each with its licence (part 7) |
| `wwwroot/fonts/` | `geist/`, `geist-mono/`, `google-sans/` and the showroom's faces under `showroom/`, each family beside its `OFL.txt`; other alphabets fall back to a system font (part 7) |
| `Text/` | `ChatText` (the components' words, English by default), `TalkText` (the whole talk's words and the visitor's day, held as `ChatText.Talk`), `StepMarks` (a work step's mark), `ToolArgs` (a tool call's input on one line), `Markdown` |
| `Usage/` | `TurnUsage`, `UsageFormat`, `CurrencyState`, `CurrencyChoice`, `RatesTable`, `RatesDisplay` |
| `Storage/` | `ChatStore`, `ChatSettings`, `ChatSecrets` (each visitor's chat's secret, by its session) |

## Configuration

There's nothing to set. It calls the API on the same origin as the app. When the API asks for a key, it's typed into
the app and kept in that browser.

## Extending it

The steps are in [Change the framework's web](../guides/change-the-web.md). In short: a piece belongs here when it
would be the same on every site. A new API call goes in `AgentApi`. A component's words go in `ChatText`, with English
as the default, and in a site's own copy where it speaks another language. A `.razor` holds markup only, and the logic goes in a plain class with tests.
Then rebuild the image of each app that uses it.

*Decided in:* [ADR 0034](../adr/0034-code-a-person-can-maintain.md).

## Tests

The tests are in `src/tests/web/LouisAgent.Web.Tests`, on NUnit, with bUnit for the components, in folders that
mirror the library's.

The chat's logic has `ChatRunnerTests`, `TurnStreamTests`, `DelegationTests`, `WorkStatusTests` and
`SubagentAnswerTests`. `Chats/Playing/` holds a refused message: `MessageRefusalsTests` why it was refused,
`RefusedMessageTests` what goes back in the box, `StartNewChatTests` leaving a full chat and reloading, and
`ChoiceGoneMessageTests` that words written for a home or company that is gone are sent once and stay nowhere.
`ChoiceGoneCallsTests`, in `Access/`, hold which calls are asked about, and that none leaves the page after it.
`AdminCallsTests`, beside them, hold which call carries which key, and that a refused admin call has the door read anew.
`OperatorSignInTests`, in the accounts' `Components/Operators/`, hold what the admin draws for each answer,
`AdminFrameTests`, in `Layout/`, the layout it draws in, and `AdminGateTests` where a key is asked for.
`ArrivalNoticeTests`, `ChatArrivalTests` and `SidebarSwitchTests` hold what a page says of where a person is.
`FullChatTests` in `Controls/Widget/Door/Full/` holds the same in the guide's widget: the button, the day's cap, a
proxy's 429 and a reload. Its views have `TurnViewTests`, `BlocksViewTests`, `DelegationCardTests` and
`CurrencySwitcherTests`, and `DrawnCardTests` in `Controls/Graphs/` and `OfferCardsTests` in `Controls/Questions/`. The frames have
`AdminShellTests`, `ChatShellTests`, a test for each part of the chat's frame, and `Pages/Admin/`. Then there are
`MarkdownTests`, `ToolArgsTests` and `UsageFormatTests`, and `RazorHasNoCodeTests`, which fails on a `@code` block in
a `.razor`.

The widget's layouts have `ChatWidgetDockedTests` in `Controls/Widget/Layouts/`, which hold the docked panel closed
until asked, opened by the door and closed again, with no window buttons, and its round button only below an
extra-large screen. `ChatWidgetInPlaceTests` holds the guide in place always open with no buttons, and two widgets
of one identity answering a door's question and a page move exactly once, through a widget's going and its
replacing, and the module's watch read from its script. `AnswererTests` hold the line on its own,
`PlaceWatchTests` the watch's callback and its start and stop, and
`ChatWidgetBackAsAButtonTests` the site's widget folding to a button and staying one, and
`PickedPieceWithTwoGuidesTests` a pick either widget's watch hears being answered where the visitor is.
`PieceWatchScriptTests` run the click watch's script as it ships, with two widgets watching and one going. The door's
header button has `OpenAgentButtonTests`, and the site's search `SiteSearchTests`, which draw the places found, open
one, and ask the agent from the last row.

The now board has its own. `NowReportTests`, in `Now/`, hold a report going to JSON and back unchanged, its days as
ISO days and its read time in UTC, and an unknown field refused. In `Controls/Now/`, `NowBoardTests` hold a tile for
each busy piece, the busy heading naming the current milestone, the shipped days newest first in one tray under
their title with their chips, the milestones ahead in order, only the first three tiles in a band, each part's address only when the page asks and never in a band, the
framework's words or a site's, and the board against its golden, `NowBoard.html`. `LiveNowBoardTests` hold the report
its host serves drawn with no loader left, a page's board words reaching the board, no report said so with no
board and no link, the board's outline on the server with nothing asked, and the read line in the visitor's zone. In
`Controls/Loading/`, `LoaderTests` hold its words once, out of sight, with no role, and its outline hidden, what each shape
draws, and each shape against its golden, and `LoaderStylesTests` hold the outline in the theme's violet, motion only
where the visitor allows it, and the light still before five seconds. `NowWordsTests` hold every part's words and a day's
chips. `TilePartsProgressTests`, in `Controls/Tiles/`, hold the bar filled to its share, none without parts, and full
past the plan, and `TimelineTests` an entry with no title drawing no heading.

A look's contract has `SiteThemeTests` and `SiteStyleTests` in `Components/Areas/Themes/`, `ThemeSheetTests`,
`SurfaceNamesTests` (the tray's five names among them) and `ThePagesGroundTests` (nothing laid over a page) in `Rules/Styles/Themes/`,
`DepthIsTheThemesTests` in `Rules/Styles/Surfaces/Depth/` (every shadow and blur of the windows and a talk read from
a theme's name, and the working line's light), `APressesCornerIsTheThemesTests` and `APressHangsFromTheThemeTests` in `Rules/Styles/Surfaces/Presses/` (a button reads the theme's corner and its hang, and each theme sets both), `ACardSetsItsOwnTextTests`, `ACardSetsItsOwnGroundsTests` and `APieceOnItsOwnGroundHasWordsTests` in `Rules/Styles/Surfaces/Panes/` (a card sets its words and grounds again from the theme's names, and a piece that draws a ground of its own writes in the body's words), and `SitesSayTheirLookTests` in
`Rules/Sites/`. The first paint's tests are in `Rules/Sites/FirstPaint/`. `FirstPaintLookTests` reads the script,
taking its words from `SiteLook`, so the script and the C# can't drift apart. `FirstPaintClockTests` runs it: the
script as it ships, in Jint, a JavaScript engine for .NET, against `FirstPaintPage`, a fake page with only what the
script touches (its `<html>`'s attributes, the browser's storage, which notes every word written, and the
visitor's clock), with the clock held still by `HeldClock` on a clock that reads UTC, so a test's hour is the
script's hour on any machine. It holds 20:00 dark and 10:00 light, the edges either side of 17:00 and 08:00, a
remembered pick winning at night and by day, a page without the clock staying light at night, and nothing kept. `TypeAndEdgesTests`, in `Rules/Styles/TypeAndEdges/`, holds a docs page's type and edges as the
sheets write them: the three heading sizes and the part's title in the base rule, each corner reading its name and
writing no number, a step's number drawn by `step()`, a list of terms as wide as a list of steps, the page turn in
the gutter and the menu's line on the page's column. `BandTitleTests` holds a part's h3. The switch has `LookSwitchTests`, which draws it with no, one and two themes, presses it and pins
its markup, and `LookSwitchScriptTests`, which holds its module to `SiteLook` the same way; `SiteShellTests`,
`ChatShellTests` and `AdminShellTests` hold where each frame puts it.

`src/tests/web/LouisAgent.Web.Testing` holds the fakes
the web test projects share. It also holds `ThemeSheet`, which says which names a theme's block for one style leaves
unset, and `IndexLook`, which each site's own tests use to hold its `index.html` to the look its areas give, the
clock included; `IndexLookTests`, in `Testing/`, holds how it reads a page and the areas.

The same project can build a site's services without a browser, in two ways. On a website the browser's page is the
whole program, so there is one script runner, the part that runs the page's JavaScript, and one page address for all of
it. A web view, the part of an app that shows web pages, has a script runner and an address for each view.
`SiteServices` takes the areas a site names and builds either one, `BuildForWebsite` or `BuildForWebView`. In both, the
connection to the API is one per view, as every site registers it, and is answered by the fixture. .NET's own checks
are on, so a service kept for the whole program that takes one kept per view is refused, and the refusal names both.
Those checks can't look inside a service that is registered with a factory, so the helper then opens a view and asks for
every service once, which runs each factory. It still sees only what the areas register, not what a site's
`Program.cs` adds beside them, nor what a component asks for by itself. `SiteServicesTests`, in `Testing/`, holds the
difference: a program-wide service that takes the script runner is fine on a website and refused in a web view.

`BothHostsBuildTests`, in `Components/Areas/`, names every area this project has and builds both ways. It holds that two
views share none of what remembers something, and that a key, a chat's secret or a chat one view holds in memory is in
no other, open beside it or opened after it ended. It also holds that a key one view saved is read by another on the
same storage. `SiteAreasTests`, beside it, registers each part that is one per view for the whole program first and
holds that the site is refused by that part's name, and that a site's own settings, one per view, are kept. Each of
the four websites has a `SiteBuildsInBothHostsTests` in its own test project, which builds the areas that site really
names.

What is kept for the whole program is a named list, so whoever adds to it stops to ask whether two people may share
it. `WhatTheWholeProgramSharesTests`, in `Rules/`, holds it. It reads the C# of the web libraries, the packs' views
and every site, and each line that registers a singleton must be on its list, by its file and its words. What a
package registers inside its own call isn't in our source, so the test doesn't see it.

A few tests keep the library fit to travel. `NoBrowserOnlyPackageTests`, in `Rules/`, reads every project of the shared
web and the packs' views, and what each one restored, so the browser-only package can't come back by name or through
another. `AgentApiStreamTests`, in `Api/`, holds that a turn's first event reaches the caller while the reply is still
open. `SitesCarryTheirLayoutTests`, in `Rules/Sites/`, holds that no site's page or Sass fetches from another server but
the code-review app's two terminal fonts, that each address of ours a page names is a file here, that every site takes
the fonts' sheet, and that each carried file has its fingerprint and its licence.

*Decided in:* CL57.

## Limits

Some things are left out on purpose. There's no landing page, because that's what makes a site itself. There's no
NuGet package for the framework or the template, since the template works inside this repo until packages exist.
There's no screen served as an MCP App, because no plan names one. Bulk selection, and field kinds such as dropdowns
or dates, wait until a second screen needs them. And a view can't be swapped without a rebuild, since a custom
component is built in, though a description isn't.

`Chats/` holds sixteen files at its top, well over the "about six" of
[ADR 0034](../adr/0034-code-a-person-can-maintain.md), with the records and the stream's folding side by side.

`UsageFormat` repeats core's `UsageText` number rules, so a change to one must be made in both (see
[LouisAgent.CodeReview](../../../demos/louis-agent/docs/projects/LouisAgent.CodeReview.md)).

## Related docs

[LouisAgent.CodeReview](../../../demos/louis-agent/docs/projects/LouisAgent.CodeReview.md) · [LouisAgent.Puls](https://github.com/bosbevk/louis-agent/blob/puls-moved-out/demos/puls/docs/projects/LouisAgent.Puls.md) · [LouisAgent.Api](LouisAgent.Api.md)

---
[Projects](README.md) · Previous: [LouisAgent.CodeReview](../../../demos/louis-agent/docs/projects/LouisAgent.CodeReview.md) · Next: [LouisAgent.Mcp](LouisAgent.Mcp.md)
