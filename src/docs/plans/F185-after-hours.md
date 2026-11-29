# F185 After hours: a new landing page and a look of its own

This is a plan: how louis-agent.dev gets a new landing page and a theme of its own, in which children, and how
the result is checked. It is a parent's plan, approved by Louis on 2026-11-29. Nothing in it is built.

The mockup it is built from is at https://claude.ai/artifact/E7xybbLmfbuqqEj9dWofiT, kept with its pictures and
the scripts that drew them in the project's files, in `designs/new-theme-2/`. The five pictures a plan opens with are
below and in the *Design*.

![F185 at a glance: the five children, from the look to the close](diagrams/F185-after-hours-overview.svg)

## 1. Context

Louis, 2026-11-29, first asked for a new theme based on the new skills. A first design, a card shaped as an
answer in pale violet, was drawn and planned, and he turned it down: "this theme is too bland, this is not what I
want it has to explain what we are about, I do not even see images beingh used." Then: "think of a new theme
totally new", "chnage the layout and pages if needed", "redesign the home page and text", "yes new theme and new
landing desing".

So the work is two things that belong together: a landing page redesigned around one picture, and a look for the
site to wear.

**The idea.** It is 23:07 on a small-town main street. Every shop has CLOSED on its door. One window is lit, the
guesthouse's, and in it the guide is answering. The picture says what the site's own heading says: your doors
close at five, your website doesn't. The street is drawn with Cape Dutch gables and stoeps, so it is our streets.

**His picks, 2026-11-29, one card each.**

| # | The choice | His pick |
|---|---|---|
| 1 | Which idea, of After hours and The roster | "After hours" |
| 2 | The example in the picture | "guesthouse as an example": the lit building is Seemeeu Guesthouse, with its demo's own words |
| 3 | Whose theme it is | "louis-agent.dev's own" |
| 4 | What a first visit sees | "By the visitor's clock": night after five in the afternoon, dusk by day |
| 5 | Glass and flat on this site | "Keep all three" |
| 6 | The orb and the guide | "B": the orb sits in the lit window and the guide opens there |
| 7 | How the guide gets there | "A fourth way to stand, in place", in the framework |
| 8 | The buttons that hang like door signs | "Every button, a framework name" |

**What was looked up.** In the repo: the themes project and its tests, how a theme lays a picture behind a page
(`--web-page-lights`, as glass's silk), the guide's widget and its three ways to stand (`WidgetLayout`: corner,
bar, docked), its door (`GuideDoor`) and `AgentWindows`, how a site names its default look
(`SiteAreas.DefaultTheme`), where a button's pill is written (`.btn` in `web/base/_elements.scss`), the field's
corner as a theme value (FX264), the guesthouse demo's own conversation (`GuesthouseDemoPage`), and the lines
the site uses for its three demos (`SiteDemos`). On the web, 2026-11-29: Radix Themes' radius page, for a
component's corner held as a theme value, and Lakenan's video with two lists of tells of June and July 2026.

**What could not be confirmed, and where it is settled.**

- Whether the guide can draw its talk in a place a page gives it without a second copy of its state. The widget's
  docked way suggests yes. F185.2's first step proves it, and that child stops there if it does not hold.
- How the street and the orb stay lined up at every width. In the mockup the street is one inline drawing with the
  orb inside it. On the framework's controls the guesthouse is likely its own piece over the street. F185.3 draws
  it first.
- The mockup was looked at in one browser, at 1920 by 1080 and 390 wide, night and dusk. The orb and the guide in
  it are stand-ins.

## 2. Design

### The page, top to bottom

One reader, the owner of a small business, and one next step, to ask for a website.

| # | Section | What it shows | Its picture |
|---|---|---|---|
| 1 | The street | The heading, its line, the two buttons, a guest's real question, and the guide in the lit window | The street at night, or at dusk |
| 2 | The morning after | What waited when you opened up: who asked, about what, and how to reach them | The same street by day, every sign turned to OPEN |
| 3 | Watch one work | The three demos | A photograph of each demo's own site |
| 4 | How it works | Three steps | A small drawing each: the sheet you fill in, the lit window, a sign that says YOURS |
| 5 | The next step | Ask for a website, or WhatsApp | The lit guesthouse again |

Once the street has scrolled away, the guide comes back as a small button at the foot of the screen.

Today's first screen opens with the big orb and its four states. They leave the first screen. Where they go, a
section lower down or the theme page, is put to Louis in F185.3.

### The words

The heading and its line are today's. The guest's question and the morning's note are the guesthouse demo's own
words. Every other new line in the mockup is a draft and is marked so: the morning section's heading and line,
"Leave a light on", the three steps' wording, and the guide's greeting. No draft line is built. F185.3 opens with
`/research-the-market` and `/write-the-copy`, and Louis approves the words before a section is built.

### The look

After hours is a theme as ADR 0124 means one: values, for two styles. Night is the dark style and dusk the light
one. A card is a lit window, bright in both, with a fine frame and a soft glow, which are a fill, a line and a
shadow. The theme's page picture is the sky, and the street is the landing's own picture (F185.3). The mark is flat's violet disc, as the
brand guide fixes it. The one colour is Ultraviolet.

Two names are new in the framework, both set to today's look by glass and flat, so those two do not change:

- `--web-press-radius`, a button's corner, as FX264 gave a field its corner. After hours sets a small square one.
- `--web-press-hang`, a value for the sign's two strings above a button, with no drawing file.

The theme lives in the framework, in `LouisAgent.Web.Themes` beside glass and flat, and the site names it first,
then glass, then flat. The street pictures inside the page, in sections 2 and 5, are the page's own and show in
every look.

### The pictures

The overview stands under the opening. The other four are below, drawn from the real types of the framework's
themes and areas, and each type the plan adds is marked with its child.

![After hours joins the site as one more area that carries a theme, and the guide gets a fourth way to stand](diagrams/F185-after-hours-interface-design.svg)

![The look is built in the framework, and the landing, the clock and the card are louis-agent.dev's](diagrams/F185-after-hours-architecture.svg)

![A first visit at night: the clock picks the look, the page opens on the street, and the guide answers from the lit window](diagrams/F185-after-hours-communication-a-first-visit-at-night.svg)

![Three theme areas in memory, After hours named first, and the page's html saying the pair the visitor sees](diagrams/F185-after-hours-objects-in-memory.svg)

### Settled without a card, and flagged

- **The share card and the brand guide** are in this plan, as its last child, because Louis picked "Everything in
  one plan" for the same question the same day. The card's design stops for his pick there.
- **A diagram drawn into an After hours page** gets no palette of its own: the site has no page with one today
  (ADR 0055). It goes in the known limitations.
- **The demo's chat panel.** His pick for the first design, "The business's own colours", was made against a
  violet pane. Under After hours a pane is a white lit window, so F185.1 looks at the demos again before it is
  built or dropped.
- **The films** stay as they are.

## 3. The children

Each is its own plan, branch, pull request to `main`, done-when and write-up, with at most about ten steps. A
child's plan is written when the child starts.

| Child | What it builds | Done when |
|---|---|---|
| F185.1 The theme | The two framework names, with glass and flat unchanged. After hours in the framework's themes project: night and dusk, the sky as the page's picture, the lit-window cards, the hanging signs, every text's contrast held by a test. Named on the switch, not yet first | A visitor can switch to After hours on every page, in both styles, and glass and flat look as they did |
| F185.2 The guide, in place | A fourth way for the framework's guide to stand: in a place its page gives it, with its questions and answers drawn there, and back as a button once that place scrolls away | The starter site can show its guide in a place a page names, and the three old ways work as before |
| F185.3 The landing | The words first, approved. Then the five sections on the framework's controls, the guide in the lit window, the photographs of the demos, the phone. A shape the framework lacks is built there first (ADR 0125) | The landing is the new page in all three looks, at 1920 by 1080 and 390 wide, and `PagesHoldNoHtmlTests` passes |
| F185.4 The look by the clock | The site names After hours first, and a first visit opens at night after five in the afternoon and at dusk by day. A visitor's own pick still wins | A first visit at 20:00 opens at night and one at 10:00 at dusk, proved by a test with a fixed clock |
| F185.5 The card, the brand and the close | The share card drawn from After hours, on Louis's pick of three. The brand guide, the docs, the write-up, the records | A shared link shows the new card, the brand guide says what the site shows, and this plan is deleted |

The order is as listed. F185.3 needs the first two. Each child merges on its own, so `main` moves as it goes, and
the site changes for visitors only at F185.3 and F185.4.

## 4. Verification

- **Tests.** Before a commit, the tests of what the step touched, and Core's rule tests before a push. The full
  suite runs on GitHub in each pull request's checks, and a merge waits for green.
- **By eye.** Each child that changes what a visitor sees is looked at with `/check-a-page`, in all three looks,
  light and dark, at both sizes, before it is shown.
- **Paid runs.** F185.2 and F185.3 touch the guide. One test call of the guide to see it answer in its new place
  is run and its cost reported. Anything larger waits for Louis's go.
- **After each merge** the live page is looked at.

**Done when:** a first visit to louis-agent.dev opens on the street, night or dusk by the visitor's clock. The
guide answers from the lit window. Every section has its picture. Glass and flat are still on the switch and look
as they did. A shared link shows the new card. The brand guide and the docs say what the site shows.

## 5. Concepts

| Child | What it teaches | Skill in GOAL.md |
|---|---|---|
| F185.1 | A design token: a look held as named values a component reads | 20, Extensibility |
| F185.2 | One agent, several surfaces: the same session and stream drawn in a different place | 9, Sessions and state |
| F185.3 | A page that shows the product working where it explains it, and words that come from research | 3, Prompt design, for the guide's greeting, and 18, Testing and shipping |
| F185.4 | Behaviour that depends on time, tested with a clock you hold still | 18, Testing and shipping |

Most of this feature is brand and front-end work. Only F185.2 and the guide's part of F185.3 are about agents.

## 6. Approved during the build

**The plan took F185** (2026-11-29). It was drafted as F183 and took F185 when it was saved, since main's pull
request #595 had taken F183 and F184. The budget feature keeps F183.

**The theme lives in the framework** (Louis, 2026-11-29, his pick "In the framework, beside glass"). This replaces
his pick 3, "louis-agent.dev's own". After hours lives in `LouisAgent.Web.Themes` beside Glass and Flat, and the site
names it from there. The *Design* and the children table say so.

**A card is bright at night** (Louis, 2026-11-29, his pick "A, lit windows"). A card is a lit window in both styles.
The framework's card sets the text names again inside itself, so what is in it reads dark on bright.

**The theme's picture is the sky** (Louis, 2026-11-29, his pick "Sky only"). The picture behind every page is the
sky, stars and a moon at night and a pale sky at dusk. The street is the landing's own picture (F185.3), not the
theme's.

**The sign's two strings are a value** (Louis, 2026-11-29, his pick "A, two lines as a value"). The name is
`--web-press-hang`, a value with no drawing file. Glass and flat set it to `none`.

**How the build is handed out** (Louis, 2026-11-29, his pick "Split by how hard the step is"). Sonnet builds the
simple steps and Opus the hard ones. F185.1 names which.

---
[Docs index](../README.md) · Related: [Plans](README.md) · [F185.1, the first child](F185.1-the-theme.md)
