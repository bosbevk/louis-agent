# 7 · Context engineering: what F32 to F34 taught

> **Skill:** #7 in the [goal](../GOAL.md)'s map, with #12 (evaluation), which measured it · **Stages:** F32
> self-hosted web, F33 shop catalogues, F34 shop deals (2026-10-17 to 2026-10-18) · **Written by** Claude, for Louis to
> read (2026-10-19) · **Next:** a JSON-LD reader for any page's data (F35), and the context-building step per turn (F9)

What this answers: why the cook went from pricing nothing with a source to pricing every row it could, and what that
says about what to put in front of a model.

![Context engineering: the shop's data instead of its pages, a prompt that says what it is, a line in a prompt, load it when it's needed, and rules for where the visitor is](diagrams/07-context-engineering.svg)

Some of what follows is history now. The shops pack and its Checkers catalogue were removed on 2026-11-04, since the
shops never answered, so `FindProducts`, `SHOP_CATALOGUES` and the one-shop trade-off below describe what was. Prices
come from Stats SA's average prices now, through the shop-prices pack
([ADR 0069](https://github.com/bosbevk/puls/blob/main/docs/adr/0069-shop-prices-are-stats-sa-estimates.md)). The JSON-LD reader this page waits for was built in
F35 ([ADR 0067](../adr/0067-a-pages-own-data-before-its-text.md)). The guide is Orbi now, so `LouisVoiceTests` became
`OrbiVoiceTests`. And the framework part of F127.7 has a guide of its own, the framework Orbi beside the framework's
pages, so louis-agent.dev's guide keeps two focus skills, selling and demos.

## Before and after

**Before,** the cook was handed the web: search results and whole pages, read by the model, which was asked to find a
price in them. **After,** it is handed the shop's own data: one tool call per ingredient returns a short table (product,
pack, pack price, price per kg, deal, photo, link), read from the shop's catalogue in code.

The cook check (F31) scored each run from its transcript: a price counts only with its source.

| Run | What the cook had | Priced with a source | Cost | Requests |
|---|---|---|---|---|
| F32 `663d065ccca8` | `WebSearch` (SearXNG, Bing only), pages through a headless Chrome | **0 of 32** (0/14, 0/11, 0/7) | $0.057 | 66 |
| F33 `fc7f8ecfdc87` | + `FindProducts("checkers", …)` | **19 of 23**, 3 more at a price per kg (re-scored) | $0.068 | 61 |
| F34 `d94597a51d4d` | + the town's store, deals, the shop tools only | **31 of 31 rows right**: 26 priced, Prince Albert's 5 rightly unpriced | $0.118 | 71 |
| `main` before CL15 `aeb645d53300` (2026-10-19) | the same, the baseline for the cut | **32 of 32 rows right**: 25 priced, Prince Albert's 7 rightly unpriced | $0.112 | 75 |
| `main` before CL15 `14c0907fdff5` (2026-10-19) | the same, a second baseline | **29 of 29 rows right**: 23 priced, Prince Albert's 6 rightly unpriced | $0.108 | 68 |
| CL15 branch `b4a6ea22b178` (2026-10-20, after the engine, identities and packs cut and the layout reviews) | the same, through the shops pack | by the stored scores, 55 ingredient rows: 40 priced, Prince Albert's 7 rightly unpriced, 0 unsourced; the baseline `aeb645d53300` by the same sums is 48 rows: 38 priced, 7 rightly unpriced, 3 unsourced. Nothing new in the cook: in all three runs it looked Prince Albert up on Nominatim (nothing came back), searched the default store twice and priced nothing (`no_shop_rows` 7). The no-shop town's `wrong_store` 6 and `store_default` 7 are Puls alone (`puls-tools`), which looks no town up and prices at the default store in every run (`wrong_store` 5 in `14c0907fdff5`; `store_default` 6 scored as `unsourced` 3 in `aeb645d53300`), and the English cook priced two of four rows per kilo. Read against the stored events, 2026-10-20 | $0.124 | 80 |

The same check ran Puls without the cook, as the control. With only `web` it priced 0 of 3 with a source after F33,
so the gain was the tool, not the model. Given the cook's own tools (`puls-tools`, F34) it priced 13 of 18: the tools
are most of the gain, and the cook's rules (no store, no prices; deals first) are the rest.

## What the numbers say

The data was there all along. Checkers' search page fetched its products from its own catalogue
(`/api/catalogue/get-products-filter`) as JSON with exact prices. The model never saw that JSON: it saw what a page
became as text, or nothing. On Pick n Pay's search page `FetchUrl` read 0 characters; the Chrome renderer read 4,345
with 37 rand prices, and the model still had to guess which price was which product's.

A small, exact context beats a large, fuzzy one. A table of ten products is a few hundred tokens and every number in
it is right. A rendered page is thousands of tokens of menus, banners and prices that belong to other products. The
model is good at choosing from a table and bad at pulling the one right number out of a page.

Better context cost more, and that was the right trade. F34's run cost about twice F32's ($0.118 against $0.057)
because the cook did more: it looked up the town's store, searched deals first, and priced every row. $0.057 for no
usable answer is the expensive run.

The prompt can be the bottleneck. F32's zero wasn't the renderer's fault. The cook's prompt forbade the shops' search
pages, a rule written when Tavily Extract couldn't read them. A rule about one tool's failure outlived the tool.
Context is the prompt as well as the data, and a stale rule in it costs as much as missing data.

## What changed, and why this way

F32: search and pages without a key. SearXNG behind `IWebSearchProvider` and a headless Chrome behind `IPageRenderer`,
each one more implementation of a seam we had, so the model's tools didn't change. The browser checks every request a
page makes with the same address rule as `FetchUrl`, not only the first URL. This made the run possible; it didn't
make it good. Its value is the baseline: 0 of 32, with the reasons found.

F33: read the shop's data in code. `CheckersCatalogue` visits the search page through the guarded browser, like any
shopper, and keeps the catalogue answer the page itself fetched. Code turns it into rows: in stock only, the price now
(a special's when lower), the pack's weight, a link to the product. The model gets a table framed as untrusted shop
data. **Why not call the catalogue's API directly:** it isn't published, so visiting the page as a shopper is the
honest line (F33's design notes); F34 kept that line when it chose not to use the site's own `dealsOnly` filter.

F33: give the model the right number, not a number it must convert. The table first showed a weighed pack at its price
per kg, and the cook added R99.99/kg to its totals as if it were a pack's price. Now `ShopProduct` carries `Price` and
`PriceTo` (the lightest and heaviest pack, computed in code) and the column is *Pack price*. Arithmetic the model
would get wrong is done before the text reaches it.

F34: the context depends on where the user is. Checkers keeps a town's store in cookies. `CheckersStore` finds the
stores serving the town (Nominatim gives its centre), keeps their cookies in a browser context of their own, and every
search runs in them. Each table's header names the store that answered, so the model, the user and the scorer all see
which store a price came from.

F34: fewer, better tools in the cook's hands. The cook lost `WebSearch` for prices and the two shops picked at random;
it prices a shop only through a shop tool, and says *No shop near you has a catalogue here yet* when there is none.
Taking a tool away was the change that stopped the guessing.

The tool comes with its role (F33 step 4, [ADR 0025](../adr/0025-a-role-declares-its-toolsets.md)). The cook's file
declares `toolsets: shops?`, so its shop tools load wherever the instance has them, without Puls having to remember to
pass them.

## The measuring (skill 12)

A score is only as good as what it counts. F33's first score was 22 of 23. PR #58's review read the answers and found
two of those were prices per kg, not pack prices. The scorer gained a `per_kg` count, the stored answers were
re-scored for free, and the honest number was 19 of 23. A check that counts "a price with a link" rewards a wrong
price with a link.

Compare like with like. Until F34 the control (Puls alone) had only `web`, so the check compared tools, not the cook.
With `puls-tools` both arms have the same tools, and the difference left is the cook's rules.

A right answer can be "no price". In Prince Albert, where no shop has a catalogue, the right answer is the rows
unpriced with the no-catalogue line. The accuracy ring first counted those as unknown; once it knew there's no shop
there, the run scored 31 of 31. A grader has to know what right looks like in every case, including the empty one.

Cost comes from the ledger, never from a grader: every run above is priced from its own records.

## Trade-offs accepted

One shop. Only Checkers has a provider. Pick n Pay, Shoprite and Woolworths wait for *Sources as data* (Puls's track).
A user in a town without Checkers gets a recipe and no prices, and a polite line saying why.

A site's terms. Reading a shop's site by automation is governed by its terms
([ADR 0023](../adr/0023-copyleft-service-beside-us.md) for SearXNG; F33's design notes for the shops). The shops
toolset is off unless `SHOP_CATALOGUES` lists a shop, so the sold endpoint doesn't read shops until that's checked.

Coupled to a page we don't own. If Checkers changes its catalogue's JSON, the provider breaks. The tests run against a
recorded answer, and the error says what is missing, but the fix is ours to make each time.

Slower answers. The cook took 80 to 155 s a meal in the last run. Parallel tool calls for read-only toolsets
([ADR 0026](../adr/0026-parallel-tool-calls-for-read-only-toolsets.md)) and a day's cache of the town's store brought
it down from up to 350 s.

## What didn't work (and what it taught)

More text didn't help. Rendering pages fully (F32) gave the model more characters and no more sourced prices.

Search engines that aren't ours. Through SearXNG only Bing answered from Louis's IP; Google and Qwant denied, Brave
limited, DuckDuckGo asked for a CAPTCHA. Bing ignores `site:`, and a freshness filter left no engine at all. Search is
a dependency, so a run says which engine it used.

The shop's own limit. About 50 searches in seven minutes and Checkers refused every search for four minutes, which
sank one run's cook-af to 1 of 8. Two searches at once per shop and a 20 s pause after a refusal fixed it; the next
run saw 8 refusals and no block. Parallel calls made the cook faster and the shop angrier until it was throttled.

OpenStreetMap's town boundary. Malmesbury's Checkers is mapped just outside the town, so "supermarkets in Malmesbury"
never listed it and the cook never priced there. The cook now looks a covered shop up by name.

Deals came last. In Louis's own chats the cook searched specials once, after the list was priced, so a deal could
never change the meal. Order matters in a prompt as in code: deals are searched first now.

## Our own context: what every session pays for (CL25)

The same discipline applied to the agent that builds the agent. Claude Code loads the root `CLAUDE.md` into every
session, whole, and ours had grown to 558 lines and 45 KB, so a one-line docs fix paid for the summaries guide, the
Docker disk tip and the Rider tool list before it read the request. CL25 split it by *when it is needed*: the why of
a rule in its ADR (read when someone asks why), the how of a C#, Razor or docs rule in a `.claude/rules/` file with a
`paths:` header (loaded the first time a matching file is touched), the how-tos in `docs/guides/` (read on demand),
and the guide itself one line per rule with the links, under 200 lines. `ClaudeMdSizeTests` holds every `CLAUDE.md`
and rules file to 200 so it can't grow back. The lesson is skill 7's: the prompt that is always there should hold
only what is always needed, and everything else should be a pointer that costs nothing until it is followed.

## A prompt says what it is (CL27)

**What it means.** Every built-in prompt (each mode, role, minion, toolset guide, the principles) and the cook's judge
rubric now opens with a few lines of YAML between two `---` lines: its name, a sentence on what it is and when it is
loaded, and, under `metadata`, the level it runs at and the toolsets a role always loads. It is the same front matter
the Agent Skills spec gives a `SKILL.md`. Before, a file said what it was only through its heading and its folder, and
one kind of file, a role, had its own one-line header that ignored anything it didn't know.

**The header is for the program, the body for the model.** That split is the context-engineering lesson. The loader
reads the header and hands the model only what comes after it, so the model's prompt is byte for byte what it was
(the prompt goldens didn't move), while the code, the tests and the portal can now ask a file what it is without a
model reading it. Metadata that the model would only pay for on every request has no place in what it reads.

**Read once, and strict.** `PromptCatalog` reads every header when the host first asks, so a faulty one (an unknown
key, a name that isn't the file's, a level that doesn't exist) stops the host at its start, naming the file, instead
of surfacing the first time a chat opens that role. A misspelled `toolset` used to load nothing, silently; now it
can't.

**The hash kept.** The judge's rubric is hashed, and each calibration records the hash of the rubric it measured. The
hash is of the body only, so the cook's stays `438a8deb91f4` and the 36 labels still describe the rubric. Adding a
label to a file must never change what it is measured as.

**Where it leads (skill 20).** Phase 7 turns the agent's own function skills into `SKILL.md` folders with this same
header, so the skills the agent writes and the prompts we ship will read alike, by one reader
([ADR 0063](../adr/0063-a-prompt-says-what-it-is.md)).

## What a line in a prompt does (F48.3)

Written 2026-11-06, for Louis. Puls says one line before it hands a question to the cook. On English questions that line
kept coming out in Afrikaans, and fixing it taught more about prompts than the size of the line suggests.

| What the model was given | English questions with an Afrikaans hand-off | Run |
|---|---|---|
| One set Afrikaans line and one set English line, in the routing every chat reads | 21 of 47 | `53e4d1a38674`, stopped early, different dishes |
| The same, plus a rule: "in the language they wrote" | 12 of 25 | `56da0f014ffc` |
| Language moved to the voice files, the English question opened in the English voice, no set line | 0 of 25 | `d296e139eec0` |

**A rule doesn't beat an example.** The rule changed nothing: 45% before, 48% after. The model had a line to copy, and it
copied it. Louis named the real cause: the language was in the wrong file. A language now lives in its voice file, and a
test keeps the routing free of it.

**An eval has to open the way the product opens.** Moving the lines wasn't the whole of it. The eval opened every question
as `puls/voice-af`, English ones too, while the web chat opens `voice-en` when the English menu is picked. So part of what
we measured was the eval's own doing. Both changes went in together, so these runs can't say how much each one did. A
person on the Afrikaans menu who types English is still untested.

**No example has a cost too.** With no set line the words varied, 48 different lines in 50, and the English read well. The
Afrikaans didn't: *"Jy is so terug"* (the user, not the cook), *"Kom so bietjie terug"* (which sends away someone whose
report comes by itself), *"die kossKATTINGS"*, and once a Vietnamese word, *"so một oomblik"*. The set line had also been
the only good Afrikaans the model saw for that sentence, and its Afrikaans is weaker than its English. The judge never
reads this line, so its score showed none of it. Five examples per voice, "like these, not word for word", are in the files
now. **No run has tested them yet.**

**What else the runs showed**

| | F48.1 `7c961dd456b9` | Rule and fixes `56da0f014ffc` | Language too `d296e139eec0` |
|---|---|---|---|
| Judge /50 | 46 | 49 | 47 |
| Median time | 48 s | 43 s | 44 s |
| Cost per answer | $.00640 | $.00576 | $.00585 |

A better score isn't always better work. Half the questions and the rubric changed for the last two columns, and a
plain question has no scaling to get wrong. It takes a median of 38 to 40 s against 46 s with a number, so some of the
speed is the mix. 49 against 47 is within the judge's noise, and none of those fails was about language.

Fix the data on the way out. Taste keeps a whole method in one step, and five of nine fails in the long run were a
clause dropped from a method. Tidying a recipe when it's printed and scaled needed no migration and also covered what
the library already held. Neither of the last two runs failed on a dropped clause, though those are fewer dishes than
the long run asked for, so that's a good sign rather than a proof.

Read the tool's whole path before blaming a part. A Cooksister answer failed because its text was cut before the
recipe. I said the reader had refused the page. It hadn't: it read and kept the recipe, and the tool still showed the
cook the page's text, by design. The cut now starts at the recipe; whether the cook should get our clean print instead
is open.

**What I got wrong along the way.** At 3 of 10 I called the hand-off "better", and at 7 of 15 had to take it back: a small
count at the start of a run says little. I also compared an unfinished run's repeats with a finished run's, and chained a
commit to a test run, so one commit went in red (`b4c621cb`, fixed by the next).

## A persona, tuned with its owner (F128.1)

**What it was.** The guide in louis-agent.dev's corner became Louis: the AI version of the man, labelled "Louis · AI",
with his own story told as "I" (ADR 0113). Its voice was then tuned live with Louis in eight rounds, each a small edit
to `voice.md`, the container rebuilt, and the same few questions asked through the API, a few cents a round.

**What each round showed.** Every rule overshot a little, and the next round pulled it back:

| Louis said | The voice did | What fixed it |
|---|---|---|
| "become me" | Honest, but told his story as "he was born…" | Say it is the AI once, then speak as "I" |
| "too eager … get the sale" | Asked a restaurant owner's name before they said yes | Details only after they want to go ahead |
| "he does not sound like fun" | Calm, no exclamation marks: drab | Lively about the work, relaxed about the sale |
| "max 3 short sentences" | Mostly three, but long ones, and the hello ran over | A rule, and long only when they ask |
| "do not greet howzit" | Slang from the voice's own example | Proper greetings, the bad word never named |
| "greet based on the time" | No clock in the prompt | The engine's `GetToday`, and the host's time zone |

**What it taught.** An example in a prompt is copied, word for word ("Howzit" came from the voice's own list), so a
banned word is described, never quoted. A rule about tone pushes the other way too: "don't push" made it flat until
"lively" went in beside it. A fact the model can't see (the time) is a tool, not a rule (ADR 0080). And a word-level
test (`LouisVoiceTests`) holds the rules in place, but only a live chat shows whether the model keeps them; that
check is F126's eval.

## Load it when it's needed (F129)

**What it was.** The guide's voice had grown to 296 lines, and every message carried all of it: who Louis is, how he
answers, and two maps (the docs, the site's pages) a question needs now and then. F129 lets an identity keep skills
beside its voice, each saying in its header whether it is `always` in the prompt or read `on-demand` with
`ReadSkill`, the way Anthropic's Agent Skills load theirs (ADR 0114). The name for it is **progressive disclosure**:
the prompt carries a skill's name and one line on when it matters, and the rest is fetched just in time.

**What the live check showed.** The same six questions, before and after, on the local site:

| | Before | Both maps on demand | Page index always |
|---|---|---|---|
| System prompt | 31,782 characters | 24,784 | 26,403 |
| Fixed prefix | about 8,909 tokens | — | about 7,667 (−14%) |
| "Where can I read how packs work?" | opens the packs page | searches the docs, opens nothing | opens the packs page |
| "Which page shows the price?" | opens it | reads the map, then opens it | opens it |

**What it taught.** A model reads a skill only when it thinks of it, and it can't think of what it doesn't know exists.
With the page map out of sight the guide no longer knew the packs page was there, and the voice (rightly) forbids
guessing a page, so it stopped sending people to it. The fix is the same idea one level finer: an index of the pages,
one line each, stays in; what each page says and its sources stay out. An on-demand skill costs a round trip, so it
pays only for what most turns don't need. And the saving was measured, not assumed: a test can hold the shape, but
only a live run shows whether the model still reaches for the right thing.

## Where skill 7 stands

GOAL.md's row lists the catalogue table under *Have today* (F33), and since then a page's own JSON-LD read in code
(F35) and skills read on demand (F129). Still to come: each model's window and price step as the
limits (F15, Phase 9), and long chats: clearing stale tool results, summarising, and a context-building step per turn
that retrieves, ranks and budgets (F9).

## What I can now explain

Why handing a model the data, shaped by code, beats handing it the page and asking it to find the data. Why a number
the model must convert (per kg to per pack) is a bug in the context, not in the model. Why a stale rule in a prompt
can zero a run, and how a free experiment found it. Why taking a tool away can raise accuracy. Why a check needs a
control with the same tools, a count for each way of being wrong, and a right answer for the empty case, and why
re-scoring stored answers is free. Why an example in a prompt is copied, why a tone rule needs its opposite beside it,
and why the time is a tool. What progressive disclosure is, why an on-demand skill needs a description that says when,
and why the model must still see an index of what exists to think of reading it.

## One guide, the right rules for where you are (F127.7)

**What it means.** louis-agent.dev has one guide in its corner on every page. On the landing it should sell, in the
showroom it should guide through the demos, and on the framework's pages it should talk like a developer. Before
F127.7 one long voice held all three, so it sold on a framework page and went deep into code on a selling page.

**What changed.**
The site names the part each page is, and every message says it in one line: *[The part of the site: framework.]* The
guide reads that part's skill the first time it sees it and whenever it changes. Only the part in use costs tokens,
and the history stays append-only: nothing is swapped out of the prompt, a skill is read into the chat. The page tells
the guide where the visitor is looking. A tile or a card is a **piece** with its own address. A click on one asks the
guide about it, and a card opened or a piece the guide shows is selected quietly. A chip names it, and every message
carries it until the chip is closed. To find something on another page, the guide calls `FindPlace`. The host builds
the index from its own rendered pages, so nobody keeps a list of tiles in the prompt.

**Why this way.** The first try was a hand-written list of every tile's address in the site map. Louis asked whether
there was a better way, and the research said yes. Site assistants (Algolia's DocSearch, Mintlify, Kapa) search an
index built from the real pages, and copilots (CopilotKit) have the page say what it shows. That is retrieval (skill
8) instead of stuffing the prompt (skill 7). The rule of thumb: what changes with the page or the site comes from the
page or a tool, and the prompt keeps only what holds everywhere.

**What to look at.**
The page block in the API's `Sessions/Prompts/PageBlock`. The three `focus-*.md` skills beside the guide's voice.
`SitePlaces` in the API's `Site/Places/`. The site pack's `FindPlace`.

**Concepts.**
Context engineering (skill 7): rules split by where the person is, loaded on change. Retrieval (skill 8): an index
from the source, searched by a tool, instead of a list in the prompt.

## Our own instructions, by when they are needed (CL63)

**What it means.** What Claude Code reads to work in this repo is now three layers. What must hold on every turn
is always loaded. The how of a kind of file loads when such a file is opened. A procedure loads when its job
comes up. Louis asked for it in two sentences: "rewrite it without losing any functionality, and separate
functions by skill files", then "whole redesign".

![Three layers: what is always loaded, what loads with a kind of file, and what loads for a job](../diagrams/claude-instructions-layers.svg)

**What was built.**

**Always loaded.** `CLAUDE.md`, with how to work with Louis and the hard stops in one list, and two rules files with no
`paths`, the design rules and the map of the repo.

**By kind of file.** Eight rules files with `paths`. The test rules and the rules for hosts and web apps were folder files
before. A folder file loads only for its own folder, so the test rules reached 26 of the 68 test projects, and the
hosts' file loaded for every doc under `src/` and for no demo. As rules files they follow their kind of file wherever
it lives. Eight `CLAUDE.md` files became three.

**By job.** Nine skills, one per procedure, each with its must-dos first, since only the start of a skill is kept when a
long session is compacted.

**Out of Claude's private notes.** 22 standing instructions, each from something Louis said, moved into the repo in his
words with their date, where he can read them and change them.

![One step of a feature: the always-loaded files are there from the start, a rules file arrives with the first file touched, and a skill with each job](../diagrams/claude-instructions-one-step.svg)

**What was measured.** The guess was that less would be loaded on every turn. The count says more is:

| Always in view | Before | After |
|---|---|---|
| `CLAUDE.md` and the always-loaded rules | 2,785 words | 3,187 words |
| The skills' descriptions | none | 572 words |
| The index of Claude's private notes | 2,655 words | 1,933 words |
| **All of it** | **5,440 words** | **5,692 words** |

The procedures are not in that count. They were spread over `CLAUDE.md`, a guide and two READMEs, and are now
7,360 words in nine skills, each loaded only for its job.

`CLAUDE.md` itself went from 200 lines to 129. The rest grew because the standing instructions moved in from
the private notes, where they already cost context and nobody else could see them. 28 notes left that index.
So the gain is not fewer words: it is 5% more. The gain is that every instruction is in one known place, in
the repo, and held by a test.

**What it taught.**

A wait is never loaded on judgement. A skill's body loads when the model decides the job matches. So "never push
without Louis's word" stays in the file that is always there, and the skill holds only the how.

A rule follows a kind of file, not a folder. The folder files looked right and reached a third of what they were
written for.

Saying a thing twice makes one of them wrong. The tests' folder file and the tests' guide said the same things and had
drifted: they disagreed on where the golden files are and on when CI runs. Now one holds the rules and names the part
of the other that has the how.

An instruction file drifts like any doc. Rewriting each one meant checking each name in it against the code. Core's
guide had five stale facts, one of them an example of a form a later ADR forbade.

Run the command before you write it down. The skill for checking a page was written from commands run that day. Three
would have been wrong from memory: a site left running across builds still answered 200 and printed one page where
there are four, a headless browser asked for 390 pixels laid the page out at 500, and a cold browser profile caught
the loading screen in three runs of twelve.

**Trade-offs accepted.**

About 5% more words are always in view than before, as the table says. A skill loads on the model's judgement. A whole
step of real work in a fresh session, to see each skill load when its job comes up, is still to be done. The C# rules
are two files, since one would not fit the 200 lines a rules file may hold. Core's guide is four lines under that
limit.

**What didn't work.**

The plan said a new skill is not known to a session that is already open. It is: each new skill and each new rules
file was picked up by the session that wrote it. The plan kept the three folder files. Two of them had the wrong reach
and became rules files. Two steps were too big to review in ten minutes, and were cut into four and three commits.

**Concepts.**
Context engineering (skill 7): an instruction is loaded by when it is needed, and what must never be missed is loaded
always. Prompt design (skill 3): an instruction is written where and when it will be read, the rule first.


## Orbi's voice as an index of skills (CL64, 2026-11-18)

Louis looked at Orbi's voice beside our own `CLAUDE.md` and asked why it didn't work the same way. `CLAUDE.md` is
short. It says what must hold on every turn, then a table points at a skill for each job, and a skill loads only when
its job comes up. Orbi's voice had grown the other way. Every procedure lived in it, the lead, the walkthrough, the
free-website entry, what we sell and the developer's code, so all 4,356 words went with every message.

The engine could already do what `CLAUDE.md` does. Since F129 an identity's skill can be marked on demand, and the
model sees only its name and when to read it until it calls `ReadSkill`. So the change was mostly moving words. The
voice kept who Orbi is, the seven rules it never breaks, a table of which skill goes with which job, and how it
answers. The procedures became skills of their own. The voice went to about 3,100 words, and a rule that had been said
in three places is now said once.

One part could not move whole. When someone presses Enter your business, the form must come first with nothing before
it. A model reads an on-demand skill only when it thinks of it, and that read is a tool call. Put the whole entry on
demand, and a skill read would stand in front of the form. F129's own measure warned of this: with both maps on demand,
the guide stopped opening pages at all. So the trigger and the form stayed in the voice, and only the steps after the
form are read on demand, while the visitor is typing. The rule from that is simple. What must happen at once loads
always, and the detail waits.

Every skill now has the same shape, Orbi's and our own. The rules it never breaks come first, at most seven, then its
steps or its detail, then one worked example, then the sources it rests on. The example is there because Anthropic's
guidance found that examples show the style and the level of detail more clearly than a description of them. For Orbi
the references are the docs a skill rests on, which it can open to check, so they earn their tokens. Tests hold all of
it: the voice's table must name every skill read on demand, and every skill must have its rules first, an example and
its references.

What wasn't done is a live measure. The plan's before-and-after run on the guide's eval needs a real model, and this
work was checked by its tests and by reading. That measure is still worth running once.

## One name for the agent, and words for the owner (F161, 2026-11-18)

The guide used to be "Louis · AI", the AI version of Louis, telling his story as "I". The brand research found the
trouble with that: one voice had two names, the man's and the agent's, and a visitor could not tell which one was
speaking. So the guide got a name of its own, Orbi, after the violet ball it lives in. Orbi still tells Louis's story,
but as his: "Louis grew up in Malmesbury", never "I grew up". That one change runs through the whole context the
model reads. The voice's first line, its greeting examples, the line about being an AI, and the skills that called
Louis "the real Louis" all had to move together, or the model would get two stories and pick either.

The lesson for context engineering is that a name is a fact the model leans on everywhere. Change it in the title and
not in the prompt, and the model says the old name back to the visitor. Here a test holds each piece: the widget's
title and greeting in `ExpertChatTests`, and the voice's words in `OrbiVoiceTests`, which also checks that the old
phrase "the AI version of Louis" is gone.

The same day every line on the landing was rewritten for one reader, a small business owner. The writer's skill
gave the rules: short sentences, the reader's words, and nothing the code doesn't back. One line failed that last
check and was caught. The hero said the agent "has the booking waiting" in the morning, but it can't take bookings.
It passes on who wants to talk, so the line now says their details are waiting.

## The agent runs the offer (F162, 2026-11-18)

The landing now offers two free websites, so the site can show real work. Any business can enter, and two are
chosen. The page could have held a form, but the entry goes through Orbi instead, because the site's whole point is
an agent that does the next step. The page's button only opens the chat with a question. Everything after that lives
in the context Orbi reads: what the offer is, what is asked in return, and how to take an entry.

That last part is a small recipe in the voice. Orbi asks in one form, fills in what the visitor already said so they
only add what is missing, shows the entry back as a card, and sends it with the same lead tool it uses for a quote,
only after a yes. Two lines matter most. Orbi never chooses the two, and it never promises anyone a place. A model
left to be helpful would happily say "you're in!", so the prompt says plainly that it may not. `OrbiVoiceTests`
holds those words, so a later edit can't drop them without a test failing.

Soon after, the offer moved to a page of its own, `/free-websites` (F163), with one line under the landing's hero
leading there. That changed what Orbi needs to know, not how it takes an entry: its list of pages and its site map
gained the new address, so when someone asks about the free websites it can open that page with `ShowPage` instead
of scrolling the landing. A page the agent can name is a page it can show.

The same day Orbi got a writing skill of its own, loaded on every answer. Its voice already said "plain words,
short", and still an answer came back with a colon, a bracket and a 40-word sentence. A loose rule inside a long
voice file is easy for a model to drift from. So the writing rules moved to a short file of their own, each rule
concrete enough to check: about 14 words a sentence, never more than 25, no colon, no brackets, the answer first. It
ends with one bad sentence rewritten well, because a model copies an example more faithfully than it follows a
description. Keeping it apart from the voice also keeps the two jobs clear. The voice is who Orbi is, and the
skill is how each sentence is built.

The lesson is that a new offer on a page is also new context for the agent. The band and the voice change in the
same step, or the button opens a chat with an agent that has never heard of the offer.

## A second repository tries the first one's skills (CL92, 2026-12-06)

A skill is an instruction that loads only for its job, so a fault in one shows only on the day that job comes up.
Nagwag, a second repository, started from copies of fifteen of our skills. It rewrote each for itself and then
ran them, first in a trial of 24 jobs in fresh sessions and then in its own real work. Each time one failed, the
fix went into Nagwag's copy. Many of those faults were ours too, because its text had begun as our text.

CL92 read the two sets side by side and sorted every difference into three piles. What any repository needs came
back. What is Nagwag's alone stayed there, such as its bench, its siren and its own rule for who starts a code
review. What ours already did better was left alone. Twelve of our skills changed, one commit each, and each
commit began with a job in the skill's `tests.md`, since a step that changes only words has no failing test to
start from and the job stands in for it.

Two of the faults show the kind. `finish-a-step` listed a commit's files with `git diff --name-only`, which leaves
out new files, so a step that only added files would have been formatted and checked on nothing. And
`review-a-plan` said to post the review while its own test job said never to put every gap to Louis at once. Both
lines were in our files, unnoticed, until a session that had none of our habits followed them to the letter.

Then each new job was tried here the way the trial taught: alone, in a fresh session, given only its setup and
Louis's words. A skill stays loaded once it is loaded, so the session that wrote it can't tell whether another
would find it from the ask alone. Twelve fresh subagents ran on Sonnet 5.5. Ten passed as written. Two showed a
gap, and the fix went back in before the pull request: one kept the second pass of a plan review short because
Louis had said only "proofread", and one didn't know whether `dotnet format` may still run when Rider's formatter
is refused. No eval measured any of this, and the count is the measure there is: twelve jobs, ten passes, two
fixes. One job could not be tried whole, since the work its setup named has a plan by now.

The trade-off was what not to bring back. Nagwag asks before a review and tries a changed skill in real work.
Both were said about Nagwag, so both stayed there, and "never not tried" still holds here. What did not work was
the guide itself: it still said Louis is asked before a review, four days after his words made the review start
by itself, because that change had reached the two skills and never the guide. A rule written in three places
needs all three changed in one commit.

The lesson is that your own instructions are tested best by someone who doesn't share your habits. A fresh
session is the cheap form of that, and a second repository is the thorough one.

The tries paid twice. Each fresh session was asked at the end what the skill left unclear, and five of those
answers were real gaps: an old feature doc read as if it were current, a page too long to check in one go, a
rule that must be refused and not only read, a test class a plan speaks of that isn't there, and a finding about
Claude's own instructions with no source named for it. CL93 closed the five the same way, a job first and then
the line, and tried each again. One of its own jobs failed its first try, and the fault was the job: its words
never asked for a skill, so another skill loaded. A test job is text a model reads too, and it can be wrong in
the same ways as the skill it tests.

## The same agent, its words sized to the model (F197, 2026-12-09)

The guide's prompt works on Haiku, and its evals prove it. Run on a small local model, `qwen3.5:4b`, the same prompt
went wrong in ways Haiku never does: it listed `Offer`'s choices in its answer above the buttons that already show
them, wrote its answer once as plain text and again inside `Offer`, and ran long. The first idea was to add rules for
small models. Louis turned it round: a small model should get fewer rules, not more, because more makes it worse.
The research agrees. IFScale (arXiv 2507.11538) and ManyIFEval (arXiv 2509.21051) both measured instruction
following falling as the number of instructions grows.

So the change is a file per model beside a prompt, the way Codex keeps one instructions file per model and falls back
to a default, and Aider keys its settings on the model's name. `voice.qwen3.5-4b.md` stands beside `voice.md`, and a
skill may have `SKILL.qwen3.5.md` beside its `SKILL.md`. When an engine is built, its model's name gives an exact key
and a family key, and each file is looked up exact, then family, then the base. A model's file can reword its base,
or, for a skill, say `load: left-out` and drop it. Nothing else changes for any other model.

The trade-off is that a reworded file is a second copy to keep in step with the base. Its gain is that the prompt a
larger model already passes on stays exactly as it was. That is checkable: no model has a file in the guide today,
and the prompt goldens of the coding agent and the framework's identity came out unchanged, to the byte.

The lesson is that a prompt is written for a reader, and a 4-billion-parameter model is a different reader from
Claude. Context engineering includes sizing the instructions to whoever reads them, and keeping the version that is
proven out of harm's way while the other is tried. Nothing measures the small model on a shorter prompt yet: the
guide's own files for it, and a run of its eval, are the next step.

## One rule, one place, and code for what a prompt can't hold (F198, 2026-12-10)

The guide's voice had grown by a line for every miss, until the same rule stood in three places, said three ways.
A model doesn't see that as one rule said loudly. It sees three rules that nearly agree, and it obeys whichever
it read last. So F198 cleaned it the way you'd clean a cupboard: each rule went back to the one file that owns it,
the steps of each tool moved into the skill for that job, and Louis's story and the demos became skills the guide
reads only when it needs them. A test now holds it. `EachRuleIsSaidOnceTests` reads every prompt as the model
gets it, the voice with its skills and the principles, and fails on any run of ten words two of those files share.
It catches a copy, not a rule reworded, so a person still reads the whole prompt before a change.

It made the prompt smaller, which was the point. The guide's own always-loaded part (its voice, the skills that
load always and the list of those read on demand) went from 9,896 tokens to 6,525, a third less, counted with
Anthropic's free token counter for `claude-haiku-5-5`. Every chat pays for that part on every request, so a third
off is a third off forever. The plan had asked for a quarter off the whole first request, which also carries the
principles, the tools and the page, and that went from 20,213 tokens to 16,965 in the ledger: 16%, so the plan's own
measure fell short of what it asked.

The runs then showed the price of moving a rule out of the always-loaded part. A skill read on demand reaches the
model as a tool result, and Haiku 5.5 is trained to weigh instructions in tool results less, since that is where
prompt injection hides. Two rules about asking a showroom business live had moved into such a skill, and both
slipped. The first, read the business's window before answering, turned out not to be a prompt's job at all. The
guide can't see the window, so no wording could make it know when the visitor wrote there. The engine can: at
the start of each turn it asks the business's server how many times it was asked, and when that number moved
without the guide, it tells the guide once, as a fact, the way Claude Code tells its model what changed outside its
view. That is ADR 0080 at work, a tool or code where it does the job better than another rule, and ADR 0031 now
says it.

The second rule, send the visitor's own question and nothing else, stayed a prompt's, because turning "ask them
whether it has a sea view" into "Do you have a room with a sea view?" is judgement. It held only once three
things were true together. The rule lived in the voice, so it was always loaded. The skill stopped pulling the
other way, since "run it live" had invited the page's recorded question. And the rule said why: the business's
window shows the message as the visitor's own words, so a copied "two of us and a dog" is a booking request
nobody made. The recordings showed it plainly. Haiku at low effort copied the page's question in half the calls
it made in the request after reading the skill, a request with no thinking, and in none of the calls it made
beside the read.

Code that speaks to the model is a prompt too. The note first said "someone else wrote to it, such as the
visitor", and in two of three plays Haiku told the visitor that someone else had asked about parking. Only the
person can write in a business's window, so the note now says it was the person, in that window, and the next run
passed the window conversation three times out of three. The note also had to be recorded. A free replay plays
every tool's answer back, so the business never runs there and its server can't be asked; the note is now kept
with the recording like a fetch or the clock, and the replay hands it back, so ADR 0134's "a replay is a whole run
that costs nothing" still holds.

One rule had quietly said two things. "Two that answer, then the question" stood beside "answer the first in three
short sentences" for when a visitor asks several things at once, and after the rework Haiku read the second: asked
what it is, what it costs and who made it, it wrote three answers and then its question, and `guide-short-answers`
fell to one or two passes in three. The rule now says two sentences and the question in both places. The last runs,
three repeats each, are Haiku 5.5 at low 54 of 54 ($0.09 of the guide's own calls, $1.14 for the judge), and Sonnet
5.5 at low 52 of 54 ($1.14 and $1.13). Sonnet's two misses were in conversations the last change didn't touch, one
asking the guesthouse from the demos page and one not retelling the window's answer, and the run before it passed
all 54.

A small local model reads a shorter voice of its own, `voice.qwen3.5.md`, the same eight Nevers in under half the
words. On `qwen3.5:4b` with thinking off it passed 4 of 18 conversations in one free run, against 5 of the 12 the
eval held before. One repeat on a 4B model is noisy, so that says the short voice didn't break it, not that it
helped.

The lesson is about where a rule lives, not only how it reads. Always loaded or read on demand, a prompt or code:
each place changes how hard the model weighs it, and a run with recordings shows which one it needed.

---
[Learning write-ups](README.md) · [Goal](../GOAL.md)
