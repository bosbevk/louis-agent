# LouisAgent.Packs.Site — design

> **Explanation.** How an agent takes a visitor to a place on the site (F117), shows them a card it draws, offers
> them choices as cards (F127.4.1) and asks them with a form (F127.4.3): tools checked here, acted on and drawn by the
> web's widget. **Elsewhere:** the guide that calls it in
> [LouisAgent.Identities.Guide](../../../src/docs/projects/LouisAgent.Identities.Guide.md); the widget
> that hears it in [LouisAgent.Web](../../../src/docs/projects/LouisAgent.Web.md); how a pack is shaped in
> [Build a pack](../../../src/docs/guides/build-a-pack.md).

> **Kind:** library (`net11.0`) · **Path:** `packs/tools/LouisAgent.Packs.Site/` · **References:**
> `LouisAgent.Abstractions` only · **Used by:** `LouisAgent.Coding.Catalog`, for the guide

![The site pack: ShowPage, ShowCard and Offer, and the widget that acts on them](diagrams/LouisAgent.Packs.Site.svg)

## Purpose

A guide in a site's corner that can only say where a page is ("the Identities page shows the levels") leaves the
visitor to find it. So, a tool where it improves the prompt (ADR 0080): the guide calls `ShowPage` with the page,
and an area after `#` when there is one, and the visitor's browser goes there, scrolled to the area and with the area
lit up for a moment.

An agent that lists choices in words makes the visitor type one back, and a booking read back as a sentence is easy
to miss a wrong date in. So the agent draws: `ShowCard` shows what it gathered as a ticket, and `Offer` puts two to
four choices as cards the visitor clicks.

What the visitor must write, a name, a way to reach them, a job told in their own words, is hard to gather one
question at a time, and an answer typed into the wrong chat is lost. So the agent asks with a form: `AskFor` draws a
box per field, and the filled form comes back as the visitor's message.

## How it works

### 1. Moving the page

`Tools/SiteTools.ShowPage(path)` takes a path on this site and answers that the page is shown, and that the model
should say one line about it. The path must have one leading slash, and no scheme, no host, no climb out and no space.
Each word is lower-case letters, digits and dashes, and may start with a digit, for a piece such as `/home/100-adrs`;
a last word that's a number is a paged section's page. Anything else is refused, with the reason. The tool moves
nothing itself, and its texts are `Messages/SiteToolMessage`.

`SiteTools.FindPlace(words)` searches every place on every page of the site, its sections, cards and pieces, through
`IPackContext.Places`, and lists the best five as `address  heading (kind)`. So the guide can show a place from any
page. The places come from the host that serves the site, which builds them from its own rendered pages. A host that
serves none hands over a Null Object, and the tool then says there's no site to search.

*Decided in:* F127.7, [ADR 0121](../../../src/docs/adr/0121-every-part-of-the-web-is-ready-for-an-agent.md).

### 2. Cards, choices and forms

`Tools/CardTools.ShowCard(kicker, title, rows, subtitle?, status?, note?)` shows a read-only ticket: one to six rows,
each an icon by name, a label and a value, and a status in a tone. `Offer(answer, question, choices)` gives the
visitor the agent's whole answer with two to four choices under it, each with a label of up to 40 characters and a
why of up to 80, with one suggested at most. Both check what the agent wrote (`Tools/Cards/CardCheck`, `OfferCheck`)
and answer *shown* or *offered*. A refusal starts with "Error", so the stream marks the call failed, the widget draws
nothing, and the model fixes what the reason names.

`AskFor(answer, question, fields)` gives the whole answer with a form of one to four fields under it, each with a
label of up to 30 characters (no label twice) and a kind from `Tools/Forms/FieldKind`: Name, Phone, Email, Text for
one line, or LongText for a box that grows. `FormCheck` checks it. `Offer` and `AskFor` are marked `[EndsTurn]`: once
one works, the engine ends the turn, so the agent waits for the pick or the form, and an answer that ended that way
owes nothing to the guide's closing choices.

Both carry the answer itself, in their first parameter, `answer`, which is the name `EndsTurnAttribute.Answer` gives
it. The agent writes nothing outside the call, and the visitor reads that answer over the cards or the form, exactly
as it was written. That holds on every model, which text written before a tool call doesn't: Anthropic's Sonnet 5.5,
Opus 5.5 and Fable models send a longer note before a call back as a thinking block, empty or summarised. So both
checks refuse an empty answer first, and the call ends nothing until it has one. Each message's holes are a record in
`Messages/Holes/`, named by `[Holes]`, the offer's refusals in `Holes/Offers/`.

The checks are a tested duplicate. The diagrams library under `src/web/` reads and draws the ticket, and a pack
references no web, so `CardCheck` holds the library's rules (the icons, the tones, the rows) and `CardCheckTests`
holds them equal to the library's. A card this pack calls shown is a card the widget draws.

*Decided in:* FX138, FX139, F127.4.3, ADR 0086, ADR 0119.

### 3. One toolset, and its guide

`SitePack` has the one toolset, `site`, always on, with both tool classes in it and its guide,
`skills/site/SKILL.md`. The guide says when to move the page, and when to show a card: before anything goes on the
visitor's behalf. It says when to offer: for a decision, and at every stop of a walkthrough (the next stop, another
section, or stop here). It says when to ask with a form: for whatever the visitor must write, never for a choice that
only says to type. And it says never to act on an answer before it comes back.

### 4. The widget acts and draws

The tools only say; the widget in `LouisAgent.Web` does. The runner raises `ToolCalled` for every tool call as it
arrives in the turn's stream. On `ShowPage`, the widget navigates to the path and, once the page has rendered, scrolls
the area into view and gives it the class `area-shown` for a few seconds, which the web's styles draw as a glow that
fades. A site may restyle it.

`CardCall` reads a ShowCard call into the library's ticket (through `TicketCard.FromCall`), and `DrawnCard` puts its
SVG in the chat. `OfferCall` reads an Offer call, its answer among it, and `OfferCards` draws the buttons. Both draw
even with the work hidden, under the answer's words, which the chat draws from the call's own answer. A click sends
the label as the visitor's message, and once answered the cards fold to the one chosen.

`AskForCall` reads an AskFor call into the web's own `AskedKind`, a tested duplicate of `FieldKind` with both sides'
tests holding the same names. `FormCard` draws a box per field, suited to its kind, with Send ready once each is
filled. `FormAnswer` sends the form as one message, each field by its label (`Name: John · Phone: 066 391 2470`), and
reads it back, so the form folds to what was sent. A form is the only choice its answer draws (`FormAlone`). Its whole
look (the card, the labels, the boxes and Send) reads `--web-form-*` values (`web/tools/_themed.scss`), so a site
makes its own by setting them. No site sets them today, so every window draws the plain form.

### 5. The guide knows the areas

The page block a message carries ends with the page's areas as `#id heading`, read by the widget's module from every
section with an id, and the site's test holds that every section of every page has one. The pieces are listed too,
marked `(piece, selects)`. The guide's guide says that showing a piece presses it for the visitor, that a message
naming a selected piece is about that piece, and to find a place on another page with `FindPlace` before showing it.

*Decided in:* F115, F127.7, ADR 0104.

![How it works: the tool says, the widget hears the call, and the visitor's own browser moves](diagrams/LouisAgent.Packs.Site-flow.svg)

![A booking: only the visitor's click books, the agent shows a card and offers, and sends nothing before](diagrams/LouisAgent.Packs.Site-sequence.svg)

![The types: one pack, tools that move and draw nothing, their checks, and the web's readers](diagrams/LouisAgent.Packs.Site-interface.svg)

## What its tools do to the world

Almost nothing, and nothing outside the visitor's own page. `FindPlace` reads the site's places, and `ShowCard`,
`Offer`, `ShowReceipt` and `AskFor` show something in the chat, so each `[ToolEffect]` says read-only, idempotent and
closed-world. `ShowPage` moves the visitor's browser to another page of the same site: it changes what they see, so it
isn't read-only, but it destroys nothing, a second call lands on the same page, and it reaches nothing beyond the
site, so it is idempotent and closed-world. A form's answer reaches the owner only through the leads pack's tool,
which says so itself.

## What the audit keeps readable

One field. The audit record keeps each argument of a call as a keyed hash unless the tool marks it
`[ReadableInAudit]`, and this pack marks only `ShowPage`'s `path`, the page of the site the visitor was taken to.
Every field of `ShowCard`, `Offer`, `ShowReceipt`, `AskFor` and `FindPlace` is the agent's words to a visitor, so it
stays hashed: the titles, the words, the rows, the choices, the form's fields and a card's `status`. The pack runs
mostly in visitors' turns, where every value is hashed, marked or not, so even the page's path is kept readable only
in an operator's turn. What a pack may mark is in
[Build a pack](../../../src/docs/guides/build-a-pack.md#say-what-the-audit-may-keep-readable).

## Rules it keeps

References `LouisAgent.Abstractions` only, names no identity and no other pack (ADR 0027); stays convertible to MCP: text and
records of plain data in, text out (ADR 0028). An MCP client that calls it gets the text and moves nothing, which is
right: the tool says what should be shown, the client decides whether it can. Arguments as data (ADR 0004): the path
is checked, never run; the browser only ever receives a path of its own site.

## Tests

`packs/tests/LouisAgent.Packs.Site.Tests`: the pack's shape and guide, a site path shown, a path with an area shown,
another host, a scheme, a climb out, a space, an empty path and a bad area refused with the reason; a card shown, an
unknown icon or tone and a card without rows refused (`ShowCardTests`); the card rules held equal to the library's
(`CardCheckTests`); good choices offered, and no answer, too few, too many, a long label or why, two suggested and the
same label twice refused (`OfferTests`); a good form asked, ending the turn, a kind bound by name, and no answer, no
field, five, a long or repeated label and an unknown kind refused (`AskForTests`); the answer each takes first, under
the engine's name, and a description that asks for the whole answer in the call (both); every message's holes record equal to its template
(`SitePackTests`). The widget's side is in `LouisAgent.Web.Tests` (`ChatRunnerTests`, `ChatWidgetTests`,
`DrawnCardTests`, `OfferCardsTests`, `FormCardTests`, `FormAnswerTests`).

---
[Packs' docs](../README.md) · Related: [LouisAgent.Packs.Leads](LouisAgent.Packs.Leads.md) · [LouisAgent.Packs.Docs](LouisAgent.Packs.Docs.md)
