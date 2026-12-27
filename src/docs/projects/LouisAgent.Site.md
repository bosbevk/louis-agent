# LouisAgent.Site — design

> **Kind:** web app (Blazor WebAssembly), and its host `LouisAgent.SiteApi` · **Path:** `src/site/` · **References:**
> `LouisAgent.Web`, `LouisAgent.Web.Themes`, `LouisAgent.Web.Places`, the public evals
> (`LouisAgent.Web.Evals.Public`), the guide (`LouisAgent.Identities.Guide`); the
> host also the framework's API, core's web, telemetry, Anthropic and Ollama, `LouisAgent.SiteNow`, the showroom's identities
> (`LouisAgent.Identities.Showroom`), and the docs, leads and site packs · **Runs:** louis-agent.dev, the review copy
> on 127.0.0.1:5080, and Rider's run profile on 127.0.0.1:5083
> **Also shows:** `component`, `sequence`

![louis-agent.dev, and its parts: the pages, the guide, the showroom, the CV, its own host and its image](diagrams/LouisAgent.Site.svg)

## Purpose

This is louis-agent.dev, the website that sells websites with agents. It says what Louis sells, lets a visitor watch
three made-up businesses' agents at work and try them, and carries his CV. The guide, Orbi, stands as a bar at the
foot of every page and answers questions from the docs. The framework's own pages aren't here: they're the
framework's site, [LouisAgent.SiteFramework](LouisAgent.SiteFramework.md), meant for framework.louis-agent.dev.

It's the visitor area of a business, built on the framework's web just the way a customer's site would be. A portal
comes later. It lives beside the framework, in `src/`, and it's the one place in `src/` that uses packs and an
identity. Nothing else in `src/` references it, and `SiteBoundaryTests` holds that.

The rest of this doc follows a visitor. First the host that serves the site, how it draws a page for a search engine,
its admin and its image. Then what the site is made of, the landing page, the offer and the pages about trust. Then
the showroom, the guide in it, and how every claim is held to the repo. It ends with the CV, then the files, the
settings and the tests, to look things up.

*Decided in:* F124, [ADR 0111](../adr/0111-the-frameworks-website-lives-in-src-site.md), F127.

## How it works

![LouisAgent.Site: How it runs](diagrams/LouisAgent.Site-how-it-runs.svg)

### 1. A host of a few lines

The host is `src/site/LouisAgent.SiteApi/Program.cs`, and it's short. It writes no catalogue: it adds each agent with
one line from the agent's own package, the guide first with `AddGuide()`, so the guide is the default, then the
showroom's three businesses, the restaurant, the law practice and the guesthouse. Each Add method brings its
identity and asks for its packs by type, so the three packs the agents share, the docs, the leads and the site, are
held once. The docs and the leads packs take settings, so the program builds their instances first and adds them.

The program serves four things. It serves the site's pages as HTML. It serves the API the guide's chat runs on,
behind the key check. It serves the CV's two routes, which part 18 tells. And it serves the report the *What's new*
page reads, what we are building, with one line, `SiteNow(...)`, from
[LouisAgent.SiteNow](LouisAgent.SiteNow.md), which part 10 tells. Nothing else: no accounts, no eval
studio, and no coding agent with a shell. `SiteAgentsTests` holds both sides of that.

The key check has an open door. `Api:Door:Identities` names the guide and the three businesses, so a visitor talks to
any of them without a key. The door counts sessions per address per day across all four: 50 on a PC and 20 in Azure
(`Api:Door:SessionsPerDay`). Each of a visitor's chats takes 50 messages (`Api:Door:MessagesPerChat`), each up to
24,000 characters, the page it carries and what is attached counted with its words (`Api:Door:MessageCharacters`).
Both are the API's defaults, in every environment.
The guide asks a business on the same container, through `Agent:AgentPeers`, which names the host itself.

The host permanently redirects `/doctors-practice-demo` to the guesthouse demo and `/pricing` to the contact
page. These moves preserve section addresses and query strings. The old comparison page at
`/csharp-ai-agent-framework` and its four former sitemap sections all redirect to
`https://framework.louis-agent.dev/comparison`, which collects their comparison in one place. They preserve the
query string. `MovedPages` defines these redirects and `MovedPagesTests` checks them. This mapping runs in the business
site's host. The framework's fallback still returns 404 for addresses it cannot match, as described in
[ADR 0128](../adr/0128-a-site-names-one-address-per-page.md).

*Decided in:* F121.

### 2. Drawing a page for a search engine

When the host draws a page itself, the page asks for a few services, and they're one named list:
`SitePageServices`. It holds the chat's words, an HTTP client, the saved CV, and the site's addresses and areas, the
way the site's own program registers them. Because the areas are there, the showroom's start has its demos in the HTML
a search engine reads.

`PagesForACrawlerTests` draws every page with that list. So a page that can no longer be drawn there fails a test,
instead of quietly going out as the plain shell. The host draws each page once, at its own route and without its
layout, and serves that for every place on the page.

![A visitor opens a page and asks: the page comes prerendered, and the guide's answer streams from the same host](diagrams/LouisAgent.Site-sequence.svg)

### 3. Its admin

The site's admin is the framework's, named in `LouisAgentDevAreas`, with the site's own `Layout/AdminLayout`.

`/admin/overview` shows the guide's talks today and this month, and their cost in rand. It shows the leads, which are
the guide's `SendLead` calls. It shows the parts of the site and the demo businesses the talks were on. And it shows
the latest talks, each marked as yours when your browser held the admin key, or as a visitor's. It reads all of that
from the turn log and the ledger in the log folder. It sits behind `Api:Admin:Key`, or `Api:ApiKey` when that's
not set, and nothing public links there (`SiteAdminTests`).

The site adds one area of its own to the admin, where Louis edits his CV (part 20).

*Decided in:* F127.8.

### 4. Its image

The image, `src/site/docker/Dockerfile`, is the ASP.NET runtime with the host, the docs the guide reads (laid out like
the repo, without the films), and the site's own price and rate tables. So in Azure, the file share only has to keep
the logs and the saved CV.

`src/site/docker/docker-compose.yml` runs it as the service `site`, on 127.0.0.1:5080 by default (`SITE_PORT`). It
keeps the logs in `src/site/logs` and the CV in `src/site/data` on the PC. Its chats are kept in the MongoDB of the
service `sessions-mongo` beside it, so restarting the site leaves a conversation where it was; a release that changes how a chat is stored drops
them first ([the steps](../guides/deploy-the-sites.md#a-release-that-changes-how-a-chat-is-stored)). `src/site/config/`
holds its settings, and
`src/site/deploy/azure/louis-agent-app.yaml` is the Container App louis-agent.dev runs. `SiteImageTests` holds the
image.

The script that releases it, `deploy.ps1`, sits beside that yaml and releases the framework's own site too, one app
at a time. A merge runs it through `.github/workflows/deploy-sites.yml`, unless all the merge changed is under
`.claude/`, which no image holds. A change to the docs does release, since the guide answers from the copy in the
image, and the workflow's *Run workflow* button releases at any time. The tests in the site's `Deploy/` folder hold
the script, both apps' yaml and the workflows. The how-to is [Deploy the sites](../guides/deploy-the-sites.md).

Every release leaves its image in the registry, so there is always an older version to go back to. `deploy.ps1 images`
prints which of a site's images would stay if the old ones were cleared away, and which would go. The version online
stays, the ten newest besides it by the registry's own time, and any that is under an hour old or locked, each with
the parts it is made of. On its own it only asks Azure and deletes nothing. When an answer fails, comes back empty or
half, or doesn't fit the others, it stops with an error and prints no list, since a list made from half an answer
would look right and be wrong.

Some of what the registry holds has no tag and is no part of a version that stays. It may be left over from a deletion
that was cut off, or it may be all that shows of a newer version that both lists leave out. So it goes only when it was
made, and last changed, before the tenth newest version besides the one online was made, and while there are fewer than
ten such versions none of it goes. The list says of one that stays that it may be a hidden version's. Two cases are
left open, both for a hidden version. One older than those ten is not protected, and a newer one made of the same image
as an older version can still lose that image.

`deploy.ps1 images -Delete` prints the same list and then deletes what would go, for good. Time passes between a list
and a deletion, so just before the first one the script looks once more. If something on the list should stay by now,
because somebody put it back online or locked it, or if it is gone already, the run stops with nothing deleted. What
became old since the list is left for the next run, so nothing goes that wasn't printed first. Then they go one at a
time, the versions before the parts they are made of, and each is named as it goes. The first one Azure refuses ends
the run with an error that says which it was and how many went before it, and the next run takes the rest. Nobody is
asked for a yes, since a workflow has nobody to ask; `-Delete -WhatIf` says how many would go and deletes nothing.

The registry holds the images of other products too, so one small function, `Remove-Manifest`, does all the deleting
and trusts nobody. Just before each deletion it checks that the repository is one of the two in the script's own table
and that the digest, the fingerprint that names one image, is a whole one. The command it uses can take one image and
never a whole repository. It is in `images.ps1` beside the script, with the functions that make the list, and the
script loads that file for this verb alone, so no release rests on it. `ImagesVerbTests` holds the list and
`ImagesDeletionTests` the deleting, both against a stand-in for Azure's command line.

After a merge's release has succeeded, and from its own *Run workflow* button on `main`,
`.github/workflows/clean-up-images.yml` runs that verb for both sites, in a run of its own so that a release never
waits for it or fails with it. It is off until the repository variable `IMAGES_CLEAN_UP` says `list`, which prints the
lists into the run's summary, or `delete`, which deletes them too.

### 5. What the site is made of

The whole site is named in one place, `LouisAgentDevAreas.Name`. It turns on the showroom with the site's three
demos. It names the part of the site each page is, so the guide knows how to lead: it sells on every page, and
guides on `/demos` and on each demo's page. It gives the guide's bar its four chips, and opens the bar when the
pointer is on it. It turns on the admin with the overview counting leads, and adds the CV's area. It shows the
guide's eval in public, with `.PublicEvals("guide", EvalsSite)`, handing in its own name with the page's, "How an AI
agent is tested", since the site names each page for what the visitor gets, so the tab reads "How an AI agent is
tested · louis-agent" like the rest of its pages, and every visitor can read at `/evals` how the guide is tested
and one real run of it (part 8 tells what that page shows). It gives every place on the pages its own address. It offers the framework's three themes, After hours first, so After hours is
what a first visit gets, then glass, then flat, which a visitor picks on the look switch and the browser remembers.
And it names its style by the visitor's clock, `StyleByClock()`: until a visitor picks a style, the page opens dark,
the street at night, from five in the afternoon until eight in the morning, and light, at dusk, by day. Its
`index.html` says the same on its `<html>`, `data-theme="after-hours" data-style="light" data-style-by="clock"`, and
the site's `IndexLookTests` holds the page to the areas.

That one method is the site's Composition Root, the one place where it says which parts it uses. The browser's
program and the host both hand it to `AddSiteAreas`, and the tests hand it there too, so all of them draw what the
site draws.

The site has one style of its own, the street its landing stands on. `Styles/app.scss` lists the framework's Sass,
the showroom's mocked websites' look from it (`web/showroom/`), the sheets of glass, flat and After hours, the
framework's paper sheets for the CV's print, and `landing/street`. That partial says which picture the hero's ground
shows in each style, where across the picture its gap lands, and how wide and tall the lit window is. Where the street
stands, behind the hero or as a strip on a phone, is the framework hero's. Its pages hold no HTML (ADR 0125): the three showroom websites are the mock kit and the framework's
prose controls, and each business's mark is an SVG file in `wwwroot/images/showroom/`, drawn by `MarkImage`.

### 6. Every place has an address

Every page is built from `Band`s, one per section, each with an id in words. So every place on the site has its own
address, and the guide can take a visitor straight there. The site names its places among its areas, with
`.Places(Home, typeof(App).Assembly)`, the landing's under the word `home`, as in `/home/welcome`. The router draws a
place opened afresh in its own page's layout ([LouisAgent.Web.Places](LouisAgent.Web.Places.md)). The sitemap lists
the pages, one address each, the public Evals page at `/evals` among them, and a test writes it from the pages. A section's address answers its page, and names the
page as the original, so a search engine isn't handed a copy of the page at every section (ADR 0128).

A grid where each item had a summary and a story is a deck of cards that open.

![The home page holds its bands in order, from the hero to the contact strip, inside the site's layout](diagrams/LouisAgent.Site-components-home.svg)

*Decided in:* F117, [ADR 0107](../adr/0107-every-section-has-an-address.md), F113, F164.1.

### 7. The framework's pages are on their own site

The framework's pages are no longer on louis-agent.dev. They're written new as the framework's pages package and
served by the framework's own site ([LouisAgent.SiteFramework](LouisAgent.SiteFramework.md)), so this site sells
and that one teaches. What stays here is `/framework/theme`, the theme's component guide, which the landing and the
themes link to.

The old framework addresses answer with nothing, and no page of this site links to them: `SiteLinksTests` holds every
link on the site to a place on it. The CV's four "now" cards, which prove its claims, lead to their places on
framework.louis-agent.dev. `CvContentTests` reads each of those places by the address rule over the pages in that
site's sitemap, so a page renamed there fails a test here.

The films aren't on the site any more either, which leaves their export tool stuck (see *Limits and plans*).

*Decided in:* F164.1, F164.3.

### 8. The landing: selling first, the framework as proof

The site sells first, and the framework is the proof, told on the framework's own site. The menu reads Home, Demos,
Framework, Theme, Evals, What's new, Work with us and Contact. Home is there so every page has a plain way back to the landing, since
the name in the corner doesn't look like a link. Demos opens a short menu: all demos, then each of the three
businesses. Framework leads to framework.louis-agent.dev. Theme leads to `/framework/theme`, where every button,
switch and card the site is built from stands working, to press and try, in the look the visitor picked.

Evals leads to `/evals`, the framework's public Evals page, by the name that page's own words give it. It explains
how an AI agent is tested here, then shows one real run of the guide's eval as it came out, misses included, and
each conversation opens on a page of its own, turn by turn, with the judge's reasons. The run is a file the site
publishes with its own files, `wwwroot/evals/guide.json`, copied from a run on this PC, with
`wwwroot/evals/guide.note.json` beside it saying the commit the run was made on and why it was picked. The live site
runs no evals, so nothing there changes it: a new run is published by copying a new file and deploying the site
([Run an eval](../guides/run-an-eval.md#publish-a-run) says how, and what to read in it first). How the page reads
the file and draws the run is in [LouisAgent.Web.Evals.Public](LouisAgent.Web.Evals.Public.md).

At the
header's end a three-line button opens the settings, a thin glass bar under the header that holds the look switches
alone. The CV is reached from the Work with us page's band about who builds it.

`/` is one page that moves, and it tells one story to one reader, the owner of a small business, with one next step:
to ask for a website. It has six sections, in this order. The street after closing time, with the guide answering
in the one lit window. The morning after, when the request is waiting. The demos, three businesses with their agents
at work. How it works, in three steps. Where it runs. And the next step, in a second lit window. Each section is a
framework control with an id in words, so each has its own address, and the page's markup only configures them
(ADR 0125). `LandingStoryTests` holds the six in that order, with their words.

The hero is a small-town main street after closing time. Every shop has CLOSED on its door, and one window is lit,
the guesthouse's, where the site's guide is answering. The street is the hero's ground, a picture under its words:
the street at night in the dark style and at dusk in the light one. The site hands the framework's `SiteHero` its
class `landing-street` as the hero's `Ground`, and the street's partial says which picture that class shows. On a
wide screen it runs edge to edge behind the whole hero, the words stand in the sky above the rooftops, and the
lit window stands beside them over the gap in the street where the guesthouse is. On a phone the street is a strip
under the words, with the lit gap in the middle of it, and the window comes next as the visitor scrolls. The
strip shows the lower half of the street, which is drawn 16 by 9, so on a tablet wider than the picture at that
height the street grows to the strip's width instead, and the page is never bare at its sides.

The words open on the headline "Your doors close at five. Your website doesn't.", one sentence to a line. It opens
on the owner's problem rather than on what we sell. A line under it says what changes for them: the question asked at
11 at night is answered, and the person's details wait for them in the morning. Two buttons follow. "Ask for yours"
goes to the contact page, and "Watch one work" goes to the demos, so they see it before they ask.

The window is the framework's `ShopWindow` with "Seemeeu Guesthouse" on its sign. Inside it stands the site's guide in
place, always open, and under it the first thing the guesthouse demo's guest asks, a sea-view room for the weekend
with their dog, read from `SiteWindowTalks.Seemeeu` so the demo and the landing say the same words. The guide in the
window and the bar at the foot of the page are one guide: what a visitor types in one is there in the other, and
while the window is in view it answers and the bar stands folded as a small button. The agent's mark in its four
states is on the theme page, `/framework/theme`, beside the looks.

Under the hero comes the morning after, "In the morning, the request is waiting.", with the line "Who asked, what
for and how to reach them, sent once they said yes." It's the same street by day, every sign turned to OPEN and the
guesthouse back in its place, a file drawn by the framework's `MarkImage`. On a wide screen the whole street shows.
On a narrower screen, under the hero's own breakpoint, Bootstrap's lg breakpoint, below 992 pixels, the whole street would be a strip too thin to read its signs,
so the picture stands about 13rem tall and is cropped around the guesthouse, by the site's class `landing-morning`
in the street's partial. Under the picture a panel holds the guesthouse's booking request as three facts: who asked, what for and how to reach them. A fact is as wide as its
longest word, and the guest's address is one long word, so the band carries the site's class `landing-morning-band`
and the street's partial lets a fact there break anywhere it has to. On a phone the address breaks inside the panel
instead of running past its edge, and on a wide screen, where it fits, nothing changes. The facts are the request the
guesthouse demo sends once its guest says yes, Marike Botha and the garden room for Friday and Saturday night for two
and a dog, so the guest in the window at night is the one whose request waits in the morning. They are the words
the demo's agent sends, word for word, and a test reads them from the demo's own recording of that turn, so the
landing and the demo can't drift apart. The three facts are
`LandingWords.Morning`, a dictionary keyed by `MorningFact` (ADR 0132), so the section's markup only configures the
framework's band, panel and facts.

Then come the demos, "Three businesses. Watch their agents work.", with the line "The businesses are made up. The
agents are real. Watch a recorded run, then try one yourself." Three photographs are fanned out on the framework's
`ShotFan`, the law practice, the guesthouse and the restaurant, each in a glass window with its business's made-up
address in the bar. Each photograph is that business's own website as its demo page draws it, its header, its hero
and its facts, so a visitor sees the kind of site they would get before they open the demo. The one a visitor
picks, or the guide shows, comes to the front, and pressing it opens the demo's page, where its agent answers a
visitor from its recorded talk, draws the request and sends it on a yes. The three are `LandingWords.Demos`, a
dictionary keyed by `LandingDemo` (ADR 0132), each the framework's `Shot`, so the section's markup only configures
the band and the fan.

Next comes how it works, "Three steps, and you try it first." Three tiles stand in a row, each a small drawing over
its sentence. A sheet being filled in says "You tell us your hours, your prices and your rules." The lit window says
"We build the site and its agent, and you test it before you pay." A sign that reads YOURS says "It goes live, and it
is yours." The second step keeps the Work with us page's promise that nothing is paid until the owner has tested the
site. Each drawing is a file in `images/landing/` drawn by the framework's `MarkImage` inside the framework's `Tile`,
with the site's class `landing-step`, which lets it keep its own shape in the tile. The steps are
`LandingWords.HowItWorks`, a dictionary keyed by `HowStep` (ADR 0132), each a `DrawnStep`, its drawing and its
sentence. The three drawings, like the three streets, are SVG files kept in the repo as they are. The script they
were drawn with isn't in the repo, so a changed picture is a new file.

Where it runs comes next, "Your data stays in South Africa.", with the line that we host it in Azure's South African
region and a bigger business can run it on its own servers instead. Three tiles say it: we host it, in one sealed
box that sees only what the owner hands it; or on your own servers, with a model of its own; and your data, which
stays where it's put. The last tile has a button to the privacy page, "What this site keeps".

The landing ends on the next step, "Ask for a website like this one.", with the line that each business is quoted
after a short call. Its two buttons stand in a second lit window, the framework's `ShopWindow` again with "Seemeeu
Guesthouse" on its sign, so the page closes on the same lit guesthouse it opened on. "Leave your details" asks Orbi
to take the visitor's details, and "Write to us" leads to the contact page. The window carries the site's class
`landing-ask-window`, which gives it the street's window's width in the street's partial. It stands in line with
the words on their left, and when its buttons wrap on a phone they get more room between them, so a button's
hanging strings don't touch the one above. The framework itself has no band on the landing: its pages are on its
own site.

*Decided in:* F165, F145.1, [ADR 0112](../adr/0112-the-site-sells-first.md), F128.1,
[ADR 0100](../adr/0100-the-site-tells-the-whole-architecture.md), F110, F185.3,
[ADR 0125](../adr/0125-a-site-is-configured-framework-components.md),
[ADR 0132](../adr/0132-words-come-from-a-dictionary-factory.md).

### 9. What the site sells, and how to reach Louis

The guide answers questions about buying from this part, so it holds the site's public offer in full.

What we sell today is web hosting with an AI agent, for small businesses. That's a website for a person or a small
local company, hosted and kept running by Louis, with an agent in its corner like the site's own guide. The agent
knows the business: its hours, prices, services and story, from files the owner can read and change. It answers
customers day and night, and points them to the right place or person. Every answer it gives is measured, so the owner
sees what it costs. Every agent runs in its own closed Docker container, which sees only what it's handed.

Every quote is made on request. What a website with an agent costs depends on the size of the site and how much the
agent has to know, so no price is published. Each one is quoted after a short call, and asked for on the Contact page
or by leaving details with the guide. The same holds for a custom agent, the framework or a licence. No page names a
price, which is why the old `/pricing` address goes to `/contact`.

Your first files can be written with you. An agent is a few Markdown files: its voice, its roles, and what it knows
about the business. For a fee, Louis can write a customer's first Markdown files with them, so the agent starts out
sounding like them. That price comes from the short call too.

A bigger business can get a custom agent. That's an identity that knows it, and packs that reach its own systems, such
as a mailbox, a spreadsheet or an accounting package, hosted and measured, with every change checked by evals.

To reach Louis, mail louis.marais@live.com, or use WhatsApp on 066 391 2470 (WhatsApp Business). The Contact page
(`/contact`) has two ways in side by side, a website with an agent and a custom agent. Each one's mail button opens
with a subject already filled in, and each one's WhatsApp button opens a chat with a first line written. Under them
are a plain mail button, a WhatsApp button and a LinkedIn button. The WhatsApp buttons open a chat at
`https://wa.me/27663912470`, with WhatsApp's own mark, green and words, as its brand guidelines ask. Say what the agent
should do, which systems it needs to reach, and where it should run.

How a job with a client goes has a page of its own, *Work with us* at `/work-with-us`, in the menu just before
Contact. It is the slideshow Louis hands a client, told in the site's "we", and it is the one page of the site laid
out as slides: the page asks for `PageLayout.Slides` with one line, and the frame makes every section a screen and
settles on one at a time. On that page the guide's bar stands as the corner's round button, so a slide has the whole
screen. Its nine sections go in the order of a first meeting: what we build, who builds it, where to see it working,
the seven steps from the discovery call to the handover, how the price is paid in two halves of 50%, what the client
gets at the end, what keeps costing after go-live, and the next step, which leaves details with the guide or goes to
Contact. Like the rest of the site it names no price. Its words are lists keyed by an enum of their parts in
`Content/WorkWithUs`, and the site's small `WorkTiles` draws one list as a row of tiles.

*Decided in:* FX72, [ADR 0102](../adr/0102-third-party-marks-follow-their-owners-guidelines.md); the Work with us
page in F177, FX246 and FX247.

### 10. Privacy and trust

`/privacy` tells a visitor what happens to what they type, in the order they meet it. Their messages go to Anthropic,
whose model writes the answers, in the United States, and the site keeps the chat in Microsoft Azure for 30 days
after the last message, photos and PDFs never. Their details reach
Louis by mail, through Resend, and only when they press Send it. Their address counts their chats for a day, also in
memory. What's written down is the cost, the page and the tools of each answer, never their words, and the timing of
each step goes to Azure's monitoring, also without their words. The look they pick stays in their own browser.

The page then sets out their rights under POPIA, says who answers for the site, and links the Information Regulator.
Every page's footer links to it, the landing's data tile does too, and the guide points to it before it sends a
visitor's details.

`/trust` sits beside it, for a business owner who wants the technical facts before trusting the site with their
business. It has five parts, each at its own address. They're where it runs, their data, what the agent may do, and
what happens if something breaks. The last is a reviewer's checklist of what a business should ask for before it pays. Every fact is a tile
that says In place or Not yet, so a gap is named rather than hidden. The companies that handle data for the site,
Azure, Anthropic, Resend, Cloudflare and GitHub, are in a table with what each sees and where.

The facts are data in `Content/Trust/`, and every one in place names the file of the repo that shows it, which a test
opens. So the page can only say what the code does. One `FactBand` draws each part from its list. The footer links
Trust right after Privacy, and the guide sends someone who asks about security or backups there.

Right after Trust, the footer links *What's new* at `/now`, and the menu has it too, between Evals and Work with us.
It shows the work going on behind the site as it happens: what we're working on and how far each piece is, what we
finished in the last three weeks, day by day, and what comes next. It is the project's public work log. The page is the framework's
live now board under the page's heading, and the board asks the site's own host for the report, which the host made
from the public work feed and the commits on GitHub. When the host has no report, the page says the live update is
unavailable and to check back shortly. Its words are the site's own, in
`Content/Now/`: `NowPageWords` for the page, and `NowBoardWords` for the board's headings in the site's plainer
words, such as "What we're working on" and "Just finished", while the board still shows each piece's id. How the
board works is in [LouisAgent.Web](LouisAgent.Web.md), and how the report is read and kept in
[LouisAgent.SiteNow](LouisAgent.SiteNow.md).

### 11. The showroom's three businesses

`/demos` shows the showroom's three businesses first, with the guesthouse leading. Their pages are
`/guesthouse-demo`, `/restaurant-demo` and `/law-practice-demo`. The guesthouse took the doctor's practice's place,
and the old address redirects there.

Each is one `BusinessDemo`: a made-up business's conversation, recorded by `src/site/recordings/record-showroom.sh`,
and played the way its customer would see it. It plays on a full mock of the business's own website, in a look of its
own, written in `Components/Showroom/Websites/` as its scene and its places. When the recording's agent calls
`ShowPage`, the mock goes to that place ([LouisAgent.Identities.Showroom](LouisAgent.Identities.Showroom.md)).

Each website has three pages a visitor can click through; Wills and estates is a fourth, opened from its card. Each
business wears a brand of its own, with marks, faces and headers from mockup 0.

A business's website keeps that one look whatever theme and style the page around it wears, and its agent's corner is
the business's too. Its colours are its demo page's data, a `MockColours`. They're its brand, the words on the brand, its page
and its ink, and a colour for its small capitals when the brand has one of its own. Each must be six hex digits. The
framework's mock tool sets them on the mock. It also points the theme's names that the mock's card, bar and main
button read at those colours, and lays no drawing of a theme's on them. So the mocks need no styles of the site's
own.

Once the recording ends, *Try it yourself* puts the visitor in a live chat with the business's agent, in the same
place. The page names its identity and a first question.

A website's places are the ones its recording was sent with its first question, kept in `src/site/recordings/pages/`,
and a test holds the two lists equal. Its home page's words were sent too. So a website can gain a photo without
anything else changing, and new words, a new section or a new card mean recording the conversation again.

The photos are in `wwwroot/images/showroom/`, each a WebP the site serves itself. They're third-party, from Pexels
under its licence, chosen with no recognisable person or brand in them. The three hero photos are recorded here with
where they came from. Two of them are cut from the bottom of the original, which takes a real business's sign and a
flag out of the stoep, and a painting of people out of the study. Where the other photos came from isn't recorded in
the repo.

Three of the files are not photos from Pexels but pictures of the demos' own websites, which the landing's demos
show: `koringland-site.webp`, `seemeeu-site.webp` and `wheatfield-site.webp`. Each is the mock website's header,
hero and facts, without its agent's column, taken from its demo page in a browser window of 1440 by 1100 at twice the
pixels, and saved as WebP at 1200 by 760. That shape, 1.58 wide to 1 tall, sits between the fan's window on a
wide screen (1.70) and on a phone (1.46), and the fan fills its window with the middle of the picture, so the
business's name in its header shows at both sizes. A change to a demo's website shows on the
landing only once its picture is taken again.

| Photo | What it shows | Its page on Pexels |
|---|---|---|
| `seemeeu-lounge.webp` | A lounge that opens onto the sea | [14746032](https://www.pexels.com/photo/hotel-room-with-view-on-the-sea-14746032/) |
| `wheatfield-stoep.webp` | A stoep's tables in the late sun | [19648312](https://www.pexels.com/photo/patio-of-a-restaurant-19648312/) |
| `koringland-desk.webp` | A study, a desk under a lamp | [12900435](https://www.pexels.com/photo/stack-of-books-on-wooden-table-12900435/) |

*Decided in:* F128.2, F127.1, F127.2,
[ADR 0116](../adr/0116-a-showrooms-demos-can-be-tried-live-through-the-open-door.md).

### 12. A demo's page: nothing beside the agent

A demo's page holds its heading, a few words on the scene, and the business's website with its agent at work. There
is nothing else on the stage: no list of what to watch, no notes on what a custom agent could add, and no offer bar,
because those took the eye off the agent. The framework's stage still has those slots, and `BusinessDemo` leaves them
empty. The demo pages wear the site's showroom frame, `Layout/ShowroomLayout`, whose one offer, "Ask for yours", is the
framework's `LinkButton`.

The conversation doesn't play on its own. Its first question waits in the business's window over a Play the
conversation button, so the guide in the bar, or the visitor, starts it. The window is a place of its own on the page,
`the-conversation`. So `/guesthouse-demo/the-conversation` is its first turn, and `/the-conversation/2` to `/4` the
turns after it, and each demo's conversation is in the sitemap. When the guide shows one of those turns,
`BusinessDemo` hears it through the framework's `AgentWindows` and plays that turn, which stops after it with Play on.
A visitor already talking to the business live keeps their talk: a turn the guide shows then plays nothing.

When the recording ends, the chat's own ending holds two buttons. *Try it yourself* is the theme's main button, drawn
by the framework's `RecordedChat` from the words the page hands it, and *Play it again* plays the talk from its start.
The guide in the bar is the one that explains what the visitor is seeing.

*Decided in:* F127.1, FX194, FX195, F160.

### 13. The windows on the demos' start

On `/demos`, the start only shows the three businesses, each as a window. A window is a still look at the business's
website, with one moment of its recorded talk: the first question its demo plays, one whole sentence of the agent's
recorded answer, and the place the agent showed.

The windows are in `Components/Showroom/Windows/`, one small component per business, and `SiteWindowTalks` holds the
three talks. Because the talk and the website's words are written a second time there, `WindowWordsTests` holds each
to its source. The talk is held to the demo's page and its recording. The website's name, line, note, photo and menu,
and the name of the place shown, are held to the demo's own mock website. The chat's title, the words in its box and
the few words under the place's name belong to the window alone.

A window holds no HTML of its own. It's the framework's `SiteBody` given its words, and the place shown is a
`ShownCard` the window fills in its code-behind and the framework draws. The showroom's frame is the same.
`ShowroomLayoutTests` holds the frame and the three windows to framework controls only.

### 14. The guide in the showroom

The guide stands as the bar at the page's foot everywhere, the showroom included. Its chips are "Walk me through this
page", "Which demo is like my business?", "How do I get one?" and "Tell me about the framework". The first is the
bright one, and it's true on the start and on every demo's page, since the same four stand on all of them.

A walk of the start goes from its top to each business's window in turn. When the guide shows a demo, its window comes
forward, and on a wide screen the guide's answer stands beside it. A window on the start is a picture of its demo, so
no business answers there, and the guide doesn't offer to ask one live on the start. At each window it offers to open
the demo instead.

Chosen, it takes the visitor to the demo's own page and meets them there with two questions to put to the business,
then a walk of the page, then a stop. The walk explains the screen at the demo, then plays the conversation a turn at
a time, one stop an answer. At each turn it says what to watch for, from the line for that turn in
`demos/louis-agent/docs/demos.md`, and shows the turn, which waits for the guide to finish and then plays. After the
last turn it asks whether the visitor wants to try it, and on a yes asks the business for them.

A question pressed there is asked of the business, which answers in its own window on that page, and the guide keeps
the demo itself on screen while it does. The guide's rules for this are in its skills, `focus-demos` for the showroom
and `live-demo` for asking a business, and `GuideSkillsTests` holds them.

While the guide talks, a business's recorded demo holds its play, and goes on once the guide is done, so the visitor
follows one voice at a time. Each answer turns over to show how it was made and what it cost, and the bar carries the
talk's total. Each of a demo's "could also" notes is a piece a visitor presses to ask about.

*Decided in:* F134.

### 15. Every claim held to the repo, and the guide on every page

The pages are written from the docs the guide reads. Every number comes from the ledger or an eval run, and each claim
is held to the repo by a test. No page links to the repository. The landing's `PageHead` carries the site's facts for
search engines (`Content/SiteFacts.cs`).

Beside the site's name in the header stands its stage, a small "beta-1" flag. It's a quiet grey tag with a slow violet
dot before the words, which reads as a status: built, and still being polished. The dot holds still for a visitor who
asked for less motion. A press on it opens a short note, that this is version beta-1 and it works while it's still
being polished, with a way to the contact page. A press anywhere else closes it.

Orbi at the foot of the page is the guide's identity. Every layout places the same tag, `ExpertChat`, which is the
framework's widget as its bar. The bar is the mark, a box that opens out of it when the visitor or the guide needs
the other, and the site's four chips over it. So the visitor meets one guide on the site's pages and in the showroom alike. No page
has a button of its own to start a tour: the first chip asks for a walk through the page in view. The widget is titled
"Orbi · AI", and hides its work (`ShowWork="false"`). Its bar opens under the pointer on its orb, and its fourth chip
leads into the framework.

The landing puts the same guide in a place of its own, the guesthouse's lit window, with `WindowGuide`: the
framework's widget in place, by the same identity, always open in the box the page gives it. Both tags read their
title, greeting and placeholder from `GuideWords`, so the bar and the window can never say different things.

On a screen wide enough, Louis's LinkedIn stands in the screen's bottom-right corner as a small link, the framework's
`CornerLink`. The address comes from `SiteFacts`, which also tells search engines about it. The footer names the
site, links LinkedIn, Privacy, Trust and What's new, and closes with the slogan.

*Decided in:* F123, [ADR 0113](../adr/0113-the-guide-is-louis-and-says-it-is-the-ai.md).

### 16. The slogan, and the one rule

The slogan is *The website that answers.* It sits under the brand in the header (the frame's `Tagline` slot) and in
the footer. It's the one line the site says about itself, and it says what the site is when the name doesn't. The home
page is for a small business owner, so the line is written for them, not for a developer.

The tab and the link preview speak to the same owner. The page's title is "louis-agent · the website that answers".
Its description says what it does for their business in two short sentences. A shared link shows the hero's own line,
"Your doors close at five. Your website doesn't." Developers find the framework from the framework's pages.

The startup runs on one rule, first principles. Every decision starts from
what's certainly true and builds up from there, not from what everyone else does. Measure before you assume. Write
down why. Adopt what's proven, and build only what nobody has. The decision records (`src/docs/adr/`) are the rule at
work: each one says what was true, what was chosen, and why.

*Decided in:* FX79, the brand research of 2026-11-18, FX81.

### 17. The CV is data

Louis's CV is a page at `/cv`, and it's data, not markup. The page being its own editor is this site's decision. The
rule that keeps the editor out of the public pages is the framework's.

`Content/cv.json` is in the [JSON Resume](https://jsonresume.org/schema) shape, with two parts of our own: `facts`
(the row of figures) and `now` (the proof-of-work band). `Resumes/` holds its records and the strict `ResumeReader`,
so a misspelt field is an error, not a silent gap. `ResumePrivacy` names what a public page mustn't hold: an ID
number, a salary, a birth date or a street address.

*Decided in:* [ADR 0122](../adr/0122-the-sites-cv-is-edited-on-its-own-page.md),
[ADR 0120](../adr/0120-nothing-is-hand-wired-from-the-framework.md).

### 18. Where the CV is kept

The site's host (`LouisAgent.SiteApi`, `Resumes/`) serves it at `GET v1/site/cv`, open to anyone, and keeps an
edited copy through `PUT v1/admin/cv`. That copy is `cv.json`, in the folder the site's own `Site:DataFolder` names: `/data` on
the share in Azure, `src/site/data` on a PC. The built-in file is the starting copy and the fallback. A save is
refused when it doesn't read strictly, or when it holds something private.

The admin reads its copy on its own route too (`GET v1/admin/cv`), behind the same key as the save, so the editor and
its card don't open without it.

*Decided in:* FX153.

### 19. The CV's page

`Pages/About/CvPage` draws `Components/Cv/ResumeView`, with a band per part. The CV has no styles of its own, as
nothing on this site does: each part is the framework's controls given the CV's words. Who he is stands in a
`ProfileHero` beside his photo, and the few numbers in a `FactStrip`. What he builds now and his skills are in
`Panel`s, a job's stack and a skill group in a `TagList`, and the jobs and the schooling in a `Timeline`, the dates
in a column of their own.

In the browser, the page asks the API (`ApiResumeSource`). When the host draws it for a search engine, it reads the
saved file directly. That's `IResumeSource`, a Strategy picked by where the page runs.

### 20. The editor is the page

`Admin/ResumeEditor`, at `/admin/resume`, draws the very same view, with someone listening for changes. So you click
its words and retype them where they stand. Its lists move, lose and gain items, and anything the page draws as a
composed line opens a small form.

Edits go into a `ResumeDraft`, and reach the site when you Save. `Admin/Forms/OffPageForm` holds the four things the
page never draws. The area, `ResumeArea`, brings its link and its card to the framework's admin frame.

### 21. Save as PDF

`ResumePrint` opens the browser's print dialog. On paper, the CV is its desktop layout set for A4, in near-black ink,
with the page's number at each sheet's foot. The view stands in the framework's `PaperSheet`, which sets the sheet,
and each control keeps its own layout on paper beside it.

Every link becomes a QR code, the framework's `PaperLink`. The ways to reach him are a row of codes under the hero,
and a panel's link is a `PrintableLink`: the link on a screen, and its code on paper.

*Decided in:* FX154, FX191.

These are the types involved:

![The types: the site holds its words, demos and CV, on the framework's shell, its places through the places package](diagrams/LouisAgent.Site-interface.svg)

## Structure

The place to look a file up. The site is `src/site/LouisAgent.Site/`, and its host `src/site/LouisAgent.SiteApi/`.

| Path | What's in it |
|---|---|
| `Pages/` | The site's pages: the home page, contact and Work with us; under `About/`, the CV, the privacy page, the trust page and What's new (`NowPage`); under `Framework/`, the theme's component guide; under `Agents/`, the showroom's start and, under `Showroom/`, the three businesses' demos, whose recordings are in `wwwroot/recordings/showroom/` |
| `Errors/NotFound.razor` | The page for an address the site has no page for, outside `Pages/` so the page rules don't count it |
| `Layout/` | `SiteLayout`, the site's frame on the framework's `SiteShell` and the router's default; `ShowroomLayout`, the demos' frame on `ShowroomShell`; `AdminLayout`, the admin's |
| `Components/` | `Cv/` (the CV's view, its parts and its print), `Guide/` (`ExpertChat`, the framework's `ChatWidget` with the guide as the bar, and the corner's LinkedIn; `WindowGuide`, the same guide in place; `GuideWords`, the words both say), `Landing/` (the hero on its street, the contact strip, who builds it, which the Work with us page shows, and under `Offer/` the landing's other sections: the morning after, the demos, how it works and where it runs), `Showroom/` (`SiteDemos`, a business's demo, each business's mock website in `Websites/`, and the three windows on the start in `Windows/`), `Trust/` (`FactBand`, one part of the trust page), `WorkWithUs/` (`WorkTiles`, one list of the Work with us page as tiles) |
| `Resumes/` | The CV's records by concern (`Basics/`, `History/`, `Skills/`, `Privacy/`), `ResumeReader`, `ResumeDates`, where a page gets it (`Sources/`) and the editor's draft (`Drafts/`) |
| `Admin/` | The site's own area of the admin: `ResumeArea`, its link and card, `ResumeEditor` at `/admin/resume`, the page inside it (`ResumeSheet`) and `Forms/OffPageForm`; outside `Pages/`, so the page rules don't count it |
| `Content/` | `SiteFacts`, the site's facts for search engines; `Cv` and `cv.json`, the CV the site is built with; `Trust/` (`TrustFact`, `TrustFacts`, `DataHandlers`), what the trust page says; `WorkWithUs/` (`WorkWithUsWords`, `WorkTile`, `PaymentShare`, and their parts' enums in `Parts/`), what the Work with us page says; `Landing/` (`LandingWords`, `DrawnStep`, and its parts' enums in `Parts/`), what the landing's lists say; `Now/` (`NowPageWords`, `NowBoardWords`, and the page's parts' enum in `Parts/`), what What's new says |
| `LouisAgentDevAreas.cs` | The site's areas: the showroom, the focuses, the guide's chips, the bar opening under the pointer, the admin and the CV's area, the public evals with the guide's run, its places, and glass, flat and After hours |
| `Styles/app.scss` | The framework's Sass, the three themes, the paper sheets and the landing's street, `landing/_street.scss` ([ADR 0085](../adr/0085-styles-are-written-in-sass.md)); the build makes `wwwroot/css/app.css` |
| `wwwroot/` | `index.html` with its link card, the brand, the icons, the showroom's photos and the demos' website pictures, the landing's streets and step drawings in `images/landing/`, the recordings, the guide's published run and its note in `evals/`, `sitemap.xml` and `robots.txt`; the CSS is built, and isn't in git |
| `LouisAgent.SiteApi/Program.cs` | The host |
| `LouisAgent.Agents.Guide/`, `LouisAgent.Agents.Showroom/` | What the host runs: `AddGuide()` and the three businesses' Add methods, each an identity and the packs it asks for |
| `LouisAgent.SiteApi/SitePageServices.cs` | What a page the host draws asks for |
| `LouisAgent.SiteApi/MovedPages.cs` | Permanent redirects from old page addresses |
| `LouisAgent.SiteApi/Resumes/` | The CV's store and its routes, and the source a page drawn on the host reads |
| `src/site/recordings/` | `record-showroom.sh`, which records the three demos, and `pages/`, the places each was sent |
| `docker/Dockerfile`, `docker/docker-compose.yml` | The image, the `site` service, and the `sessions-mongo` service its chats are kept in |
| `deploy/azure/louis-agent-app.yaml` | The Container App louis-agent.dev runs |
| `deploy/azure/deploy.ps1` | The script that builds, releases and watches both sites' apps in Azure, and lists their images and deletes the old ones |
| `deploy/azure/images.ps1` | What `deploy.ps1 images` loads: which images stay in the registry, which go and why, and the one function that deletes |

## Configuration

The host reads the API's settings ([Setup](../SETUP.md)) from its `appsettings.json`, every setting at its default,
then its environment's file: `appsettings.Development.json` for a local run, `appsettings.Docker.json` in the compose
file and `appsettings.Production.json` in Azure. Its secrets, `Api:ApiKey` and `Llm:Profiles:anthropic:ApiKey` so the
guide can answer, come from its user-secrets store `louis-agent-site`: read directly in a local run, written into
`secrets.site.env` for compose by `docker/settings.ps1`, in the folder the sites' `config/.env` names as
`SITE_SECRETS_FOLDER`, outside every repository, and in Azure from the vault.

The guide asks a business's agent through the host's own API, its peer `self`, and that API asks every caller for
its key like any other. So the site sends `self`, and only `self`, its own `Api:ApiKey` as `Agent:PeerKeys:self`.
Azure gives it from the same vault secret, and `settings.ps1` writes it into `secrets.site.env` from the store's one
`Api:ApiKey`. A local run from Rider reads its own copy of `Agent:PeerKeys:self` in the store, and the script
leaves that copy out of the file, so the file names the key once and always as the API's own. A key changed in the
store therefore reaches compose by itself, while the Rider copy is changed beside it. A peer with no key, or a
blank one, stops the host at start, naming the setting, because without one every ask the guide makes is refused.

These are the site's own:

| Setting | What it does |
|---|---|
| `Api:Door:Identities` | Who answers a visitor with no key: the guide and the three businesses |
| `Api:Door:SessionsPerDay` | How many sessions one address opens a day across them: 50 on the PC, in a local run and compose, 20 in Azure |
| `Api:Door:MessagesPerChat`, `Api:Door:MessageCharacters` | How many messages a visitor's chat takes, and how long each may be: the API's defaults, 50 and 24,000 |
| `Agent:AgentPeers:self` | Where the guide asks a business: the host itself, its own address |
| `Agent:PeerKeys:self` | The key the guide sends `self`, the site's own `Api:ApiKey`; a secret |
| `Site:DataFolder` | Where the saved CV is kept |
| `Evals:DataFolder` | Where the evals' runs are kept, under `evals/runs`; the same folder on this host |
| `Api:Sessions:Store`, `Api:Sessions:Url` | Where the chats are kept: `mongo` on compose's `sessions-mongo`, the cluster in Azure once the vault holds its address, memory in a local run |
| `Packs:Leads:To`, `Packs:Leads:From` | Where the guide's lead mail goes and who it's from; with `Packs:Leads:ApiKey` it's sent, without it the lead goes to the log |
| `Agent:HostTimeZone`, `Agent:HostCulture` | Africa/Johannesburg and en-ZA in compose and Azure, so costs show in rand |
| `Packs:Docs:Root` | Where the docs the guide reads are: the repo in a local run, `/app/docs`, the image's copy, in compose and Azure |
| `SITE_PORT` | The review copy's port, 5080 by default, a value compose fills in |
| `LLM_PROFILE` | The profile both sites' containers run, `Llm:Profile`, from the shell: `anthropic` by default, or `ollama` for the Ollama on the PC |
| `Now:GitHubToken` | Optional, a secret: a read-only GitHub token the host sends only when it lists the commits for `/now`; without it, GitHub is read as anyone reads it |

The site runs on Anthropic's model, the `anthropic` profile, and Azure runs nothing else. That profile is Haiku 5.5
at low effort, the least thinking Anthropic's API takes, since the guide's eval passed all twelve conversations
there. A model is picked by its pair, the model and the effort: a session or an eval run names the pair it plays on,
and the stack's compose sets neither, so each site's container runs the model and effort its own API's
`appsettings.json` names. The host composes Ollama's
provider too, so a developer can try the guide and the businesses on a model on their own machine: `Llm:Profile` set
to `ollama` picks the second profile, `qwen3:4b-instruct-2507-q4_K_M` on Ollama at `http://127.0.0.1:11434`, which
needs no key. The review copy takes it from the shell: `LLM_PROFILE=ollama` set before `up.ps1 up -d` gives both
sites' containers `Llm__Profile`, and their `appsettings.Docker.json` points the profile at
`http://host.docker.internal:11434`, the Ollama on the PC. The run is then logged as Ollama's and priced at nothing,
since the price table lists the local models at 0. The settings tests hold that every profile the file lists names a
provider the host composes, and that the containers take the profile from the shell.

## Extending it

A new page goes under `Pages/`, built from the framework's controls given the site's words, with its own heading and
its sections as `Band`s, so its places get addresses. A part the site needs is named among its areas in
`LouisAgentDevAreas`. The site keeps to the themes, and a look of its own is rare: it's the site's class on a
framework control, styled in a partial under `Styles/`, as the landing's street is in `landing/_street.scss`
(ADR 0125). The how-to is
[Change the site](../guides/change-the-site.md).

## Tests

The tests are in `src/tests/site/LouisAgent.Site.Tests`, on NUnit with bUnit.

`Pages/*Tests` render the pages and hold them to their addresses, headings and named sections. `SiteLinksTests` holds
every link on the site to a place on it, `Pages/Meta/` each page's title, description, heading and the sitemap, and
`Pages/Claims/WhatIsTrueTests` what the pages claim. `Showroom/*Tests` hold the three businesses' demos, their
recordings and their identities, and `Layout/*Tests` the frames and the router.

`Components/Landing/LandingStoryTests` holds the landing's six sections in their order, their words, the guide in the
lit window and that every picture they name is on disk. `Content/Landing/LandingWordsTests` holds that every part of
the landing's lists has its words, and `Components/Guide/WindowGuideTests` the guide in place.

`Pages/About/NowPageTests` give the What's new page a sample report through a stand-in host, and hold that it draws
the report in the site's words with each part of the board at its own address, that a refusal says so and links the
records, and that on the server it draws its heading and says it is fetching. `Content/Now/NowPageWordsTests` and
`NowBoardWordsTests` hold that every part has its words, that no words hold a colon or a semicolon or name a person,
that the headings are the site's own while the board still shows the ids, and that the page's title is its menu name,
then the site's. `Layout/SiteLayoutTests` hold the menu link and the footer link right after Trust, and
`Pages/Meta/PageTitlesTests` and `Pages/SitePagesTests` the page's title and heading.

The public Evals page is held in four places. `Layout/SiteLayoutTests` holds the menu's Evals, by the page's own
name, and `Layout/SiteRouterTests` that `/evals` and a conversation's page are the framework's public ones.
`Host/PagesForACrawlerTests` holds that the host draws `/evals` with the guide's run in it, each conversation linked.
And `Guide/Evals/PublishedGuideRunTests` reads the published file as a finished run of the guide's eval, with the
run's own strict options, runs the check before publishing over every field of it and expects no problem, reads the
note's commit and reason, and holds that the site's reader finds both.

`Components/Guide/GuideKnowsTheSiteTests` holds the guide's voice to every page, and holds this doc to the offer in
part 9. `Guide/*Tests` hold the guide's identity, skills, focuses and bar. `Styles/StylesheetTests` reads what the
build made. `Host/SiteCatalogTests` and `Host/SiteImageTests` hold the host and its image, `Host/MovedPagesTests` the
permanent page redirects, and `Host/PagesForACrawlerTests` every page drawn for a search engine.

The CV has its own: `Resumes/*Tests` (the strict read, the dates, what's private, the draft), `Components/Cv/` (the
view's golden file, and `Editing/` for every change made on the page), `Admin/*Tests` (the area, and the editor
against a stub of the API), and `Host/Resume*Tests` (the store and the two routes).

The framework's site rules, in `LouisAgent.Web.Tests` under `Rules/`, hold this site like any other, and
`SiteBoundaryTests` in core's tests holds that nothing else in `src/` references it.

## Limits and plans

The films are no longer on the site. `src/tools/LouisAgent.FilmExport` and its exports in `src/docs/films/` still
name the old pages, `/framework/architecture` and `/framework/how-it-works`, and the films' files, which are gone. So
the tool can't make an export until it's fixed.

The same tool draws the share card, `wwwroot/social-card.png`, with `social-card`, and that part needs no site
running. It reads the landing's own street at night, `wwwroot/images/landing/street-night.svg`, and lays it into the
card's template under the landing's opening line, with the guesthouse's lit window and the address. So when the
street is drawn again, drawing the card again picks the change up. The page's head says in words what the card
shows, in `og:image:alt`, and the tool's `SocialCardPageTests` holds those words to the card. The brand guide has
the card's two looks and their contrast.

## Related docs

[LouisAgent.Identities.Guide](LouisAgent.Identities.Guide.md) · [LouisAgent.Identities.Showroom](LouisAgent.Identities.Showroom.md) ·
[LouisAgent.Web](LouisAgent.Web.md) · [LouisAgent.SiteFramework](LouisAgent.SiteFramework.md) ·
[Change the site](../guides/change-the-site.md) ·
[the coding agent's app](../../../demos/louis-agent/docs/projects/LouisAgent.CodeReview.md)

---
[Projects](README.md) · [Docs index](../README.md)
