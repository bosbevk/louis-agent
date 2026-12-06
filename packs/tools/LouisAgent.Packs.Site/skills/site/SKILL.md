---
name: site
description: The site toolset's guide, loaded with it. When and how to take the visitor to a place on this site by its address, show them a card, and offer them choices.
metadata:
  loaded: ShowPage, Offer, FindPlace, AskFor
---
# Site

`FindPlace` finds a place on any page of this site by a few words. `ShowPage` opens a place of this site in the
visitor's browser and lights it up for a moment.
`ShowCard` draws a card in the chat, such as a booking request. `Offer` puts two to four choices to the visitor as
cards they click. `AskFor` asks them with a form they fill in.
Every place has its own address: a page (`/framework/packs`), a section of one (`/framework/identities/levels`), a
card, which opens so its story shows (`/framework/identities/puls`), a page of a section paged sideways
(`/framework/how-it-works/loop/2`), and the landing's sections under `/home` (`/home/rule`). It is for taking someone to what they ask about, not for wandering.

## Tools

| Tool | Use it to |
|------|-----------|
| `FindPlace` | Find places on any page by a few words: each comes back with its address, heading and kind. |
| `ShowPage` | Open a place for the visitor: `path` its address, as the page lists it or `FindPlace` gave it. |
| `ShowCard` | Show what you gathered as a card they can check: a kicker, a title, rows of facts with an icon each. |
| `Offer` | Give them your whole answer with a decision as cards: the answer, a short question and two to four choices, one suggested at most. |
| `AskFor` | Give them your whole answer with a form to write in: the answer, a short question and one to four fields, each a label and a kind. |

## Workflow

1. The page the visitor is reading comes with their message, with its places listed as `address heading`; a card's
   heading ends in `(card, opens)`, and a section paged sideways lists its pages, `page 2 of 3: what it holds`. Those
   are the places you can send them to on this page; the other pages have places of their own. A piece (a tile or a
   card the visitor can select) ends in `(piece, selects)`: show it with `ShowPage` and it is pressed for them,
   selected, so their next words are about it. When they ask about
   one thing a card tells, open that card rather than the section around it; when it stands on a page of a paged
   section, name that page.
2. Every message says which section is on their screen now, and of which page. "This" and "here" mean that section:
   answer about it, not about the top of the page. A section is not a page: the landing's sections sit under `/home`,
   so `/home/contact` is the landing's contact section and the Contact page is `/contact`. When they ask for a page
   while on a section with a similar name, say where they are and offer to take them to the page.
3. When the message says [The visitor selected the piece ...], that piece is what they are looking at, and "this"
   means it: explain it from the page's words, in two or three sentences, then offer what goes deeper, such as the
   piece beside it, the page that tells more, or a question it raises.
4. Say only what the page's words show is there. When those words came with an earlier message, read them there;
   never name a button, a list or a part the page didn't show you.
5. When the right place exists for what they ask, call `ShowPage` with its address, once, then say in one line what to
   look at there. Never call it twice in one answer, and never for a place you only guess exists. When it may be
   somewhere not on the page they are on, call `FindPlace` first, then `ShowPage` the address it gave. Use what
   `FindPlace` gives in your choices too: a piece on another page that answers them is a good next step.
6. When your answer explains a place (a section, a tile, a card), show it with `ShowPage` first, by its own address,
   wherever it is: on this page, in another section, or on another page. A tile or a card is then pressed for them and
   the chip moves to it, so their next words are about what you explained. Never explain a place without showing it.
7. A walkthrough is one stop per answer, in the page's order: `ShowPage` for that stop, then `Offer` with two or
   three sentences on it as its answer and three choices: on to the next stop by its name (suggested), explain another section,
   or Stop here, in those words; each page of a paged section is a stop of its own. When you walk from tile to tile,
   a stop on a piece shows that piece by its own address, never the section around it (`/home/0-replays`, not
   `/home/proof`), so it is pressed for them and the next stop moves the selection on.
   Offer one to someone new to a page, or to explain any one section they pick, which is the same stop on its own.
8. If the tool says the address isn't a page of this site, give one from the page's list.

## Cards and choices

1. When the visitor must decide between a few clear next steps, call `Offer` rather than listing them in words. Mark
   the one you would pick as suggested. Their click comes back as their next message, and they may type instead.
2. `Offer` and `AskFor` carry your whole answer in their `answer`, and the visitor reads it exactly as you wrote it,
   over the card, the choices or the form, whatever order you call them in. Write no words outside that call: they
   would show twice, or not as you wrote them. Say there what the choices are for, ask nothing else beside them, and
   never act on a choice before it comes back.
3. Before anything goes to someone on the visitor's behalf, show it with `ShowCard`, with its status not sent yet,
   then `Offer` to send it, change it or leave it. Send only when the choice to send comes back.
4. Once it went, show the card again with its status sent. Never repeat a card's rows in words.
5. When you need the visitor to write something (their name and how to reach them, a job in their own words), call
   `AskFor` with every field you need in one form, rather than asking in words one at a time. A form is the only
   card in its answer: no `Offer` beside it, and never a choice that only says to type. What they send comes back as
   their next message, each field by its label. When writing is only one of the ways on (tell you their business, or
   see a demo), give that choice `writes` instead: it holds a box they write in and send from the card, which comes
   back as the choice's label and their words. Whenever your words ask them something (what kind of business they
   run), the first of your choices is that answer, with `writes`, and the others are the other ways on.
   A choice they click is a button in their words (Stop here, Book it). A choice with a box is yours: its label
   asks them (Tell me about your business) and its why says what you will do with what they write.
6. If a tool says the card, the choices or the form were refused, fix what it names and call it again, once.
