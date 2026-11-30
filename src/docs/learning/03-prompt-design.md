# 3 · Prompt design: a prompt's path is its address

> **Skill:** #3 in the [goal](../GOAL.md)'s map, with #18 (a tree held by tests that read the disk) · **Stage:**
> CL68.1, *`prompts/` goes, `agent/` is `agents/`*, CL68's first child, five steps on one branch (2026-11-22),
> [ADR 0063](../adr/0063-a-prompt-says-what-it-is.md) amended · **Written by** Claude, for Louis to read
> (2026-11-22) · **Next:** CL68.2, a specialist as a subagent inside its agent's folder; CL68.3, a minion as a
> lookup agent

What this answers: why the folder a prompt sits in matters to a prompt's design, what CL68.1 changed in every
project that holds prompts, what came up on the way that the plan didn't see, and what it taught.

![Every project's prompts at its root: agents/ with each agent's voice and its skills as folders, toolsets/ and shared/, read through one catalogue](diagrams/03-prompt-design.svg)

## Why the tree is part of the design

A prompt here is a file the engine loads, and the engine finds it by its path. A voice is `agents/{name}/voice.md`,
a toolset's guide `toolsets/{name}.md`, the principles `shared/principles.md`. So the tree isn't filing. It is the
address the engine reads, and when the tree in Rider and the address in the engine differ, every change means
translating between them.

Before CL68.1 they differed in two ways. Every project wrapped its prompts in a `prompts/` folder the engine never
saw, and the showroom named each business twice, `prompts/wheatfield-kitchen/agent/wheatfield-kitchen/voice.md`,
once to split its project and once as the address. Louis, looking at the guide's tree: "this prompt structure needs
to be called agents. prompts can go. and why does the showroom have this structure".

## What changed

Every project's prompt folders now sit at its root, and its project file names them, `agents\**\*.md` or
`toolsets\**\*.md`. The engine's provider reads from the root, so the path in the project is the path the engine
reads. `agent/` became `agents/`, a folder of agents. The showroom's three businesses share one provider over their
project, each voice at `agents/{business}/voice.md`, and the catalogue reads a provider it is given twice only once.
Then, seeing the guide's `skills/` folder, Louis asked for one more thing: "each skill in it's folder, and SKILL.md",
the shape Claude Code's skills have, while the voice "acts like claude.md so it stays in root". So a skill is now
`skills/{name}/SKILL.md`, named for its folder, which ADR 0063 now says.

Seventeen projects moved, the louis-agent demo's coding agent and triage team among them, since the demo stays in
this repository and every merge waits for green. Every file moved with `git mv`, so each keeps its history, and no
prompt's words changed but one line of a guide that names where the agent saves a skill.

## What the plan didn't see

The plan's choice for reading from the root rested on there being nothing but prompts in a project's embedded files,
which held once the recipes packs left with Puls. It held, except for one file nobody had thought of: read from its
root, the embedded provider also lists its own manifest. Every project then held the same path, and the catalogue,
which refuses a path two places hold, refused it. Louis picked the cure from three: a prompt is markdown, so the
source lists only `.md` files.

Three more came from the repository's own rules. On Windows `agent/` and the core tests' `Agent/` code folder are the
same folder, so the rename had to come before the wrapper went. The words `agents` and `skills` are also two core
toolsets' wire names, so a test that wrote either as a string was caught by the rule that keeps repeated names in
enums. And the files each step touched had to leave without anonymous message holes, so fourteen became records.

One gift came out of it. Two of the guide's skill tests had failed on this PC only for weeks. Moving them showed why:
they looked for `"\n## An example\n"` in a file Windows had checked out with `\r\n`. The guide's test now evens the
line breaks, as the framework's twin already did.

## Words with names

Updating the framework site for the new tree turned up one more thing. *Build your own* held its steps as a list of
string literals, and Louis, reading it: "put this in a dictionary factory and make it a rule", and then as a
framework function. So a page's words are now `PartWords<TPart, TValue>`, in `LouisAgent.Composition`: a dictionary
keyed by an enum of the page's parts, built by a factory that asks a switch for each part when the class loads and
refuses one with no words. It is the same idea as the prompts' tree, from the other side. A step that has a name can
be pointed at, and a gap fails at start-up instead of showing on the page. ADR 0132 holds it, and a page converts when
a step touches it.

## What it taught

A prompt's design includes where it lives. When the address the engine reads is the path a person sees, a new
agent, a new skill or a moved one is a folder you can read, not a mapping you have to remember. And a tree like this
is only held if the tests read the disk the same way the engine does: the rule that no project wraps its prompts and
the rule that every skill is a folder each read the project files, so the next project can't drift.

## F185.3: the landing, with the product working where the page explains it (2026-11-30)

F185 is the After hours street: it's 23:07 on a small-town main street, every shop is shut, and one window is lit,
the guesthouse's, where the guide is answering. F185.1 built the look and F185.2 taught the guide to stand in a
place a page gives it. This child built the page those two were for, in ten steps on one branch, under the frontend
freeze that lets F185 finish.

The landing now tells one story to one reader, the owner of a small business. The street, with the headline "Your
doors close at five. Your website doesn't." and the guide answering in the lit window. The morning after, "In the
morning, the request is waiting.", the same street by day with the guesthouse's booking request on a panel. The
demos, each now a picture of the business's own website rather than a stock photo. How it works, "Three steps, and
you try it first." Where it runs, kept as it was. And the next step, "Ask for a website like this one.", its two
buttons in a second lit window. Orbi's brand section, custom agents, who builds it, what it does and the running tape
left the page. What nothing else used was deleted, and the framework's controls they used stayed in the framework.

**The product working where the page explains it.** The strongest idea here is the hero. Most landing pages
describe their product in words and a screenshot. This one puts the real guide inside the picture: the same
identity, the same kept talk as the bar at the foot of the page, standing in place in the guesthouse's window. A
visitor reads "your website doesn't close" and can test that claim on the spot. The guest's question under the
window is the guesthouse demo's own first question, read from `SiteWindowTalks`, and the request waiting in the
morning is the one that same demo sends once its guest says yes. So the night, the morning and the demo tell one
story from one source, and none of it is a mock-up. That is skill 9's lesson from F185.2 put to work: because the
talk lives apart from what draws it, a page can give the agent a new place without a new agent.

**A shape built once, filled through a slot.** A lit shop window with a sign over it is a shape any site could
draw, so it became a framework control, `ShopWindow`, before the site used it. It's a Template Method with a slot,
as `SiteHero` already was: the sign, the frame and the light are fixed in the control, and the page fills what
stands inside. It holds no words of its own, and it reads only the theme's names, so it is a lit window under After
hours, glass under glass and a plain framed card under flat. The same thinking gave `SiteHero` a `Ground`, a class
the site names for the picture the hero stands on, and gave `MarkImage` a `Class`, so the morning street could be
cropped around the guesthouse on a phone. Each is a slot or a hook the framework offers, and the site's own look
stays one small partial, `landing/_street.scss`. The second window, around the next step's buttons, is the same
control again with nothing new built. That is skill 20, extensibility: the framework grows by the shapes sites need,
and a site configures rather than copies.

**Words as data a test holds.** The words came from a research page, and Louis picked each section's heading and
line on a card. Once picked, they shouldn't drift. So the landing's three lists, the morning's facts, the demos and
the three steps, are `PartWords` dictionaries keyed by an enum of their parts (ADR 0132), and `LandingWordsTests`
holds each part to its words. The guide's title, greeting and placeholder moved to `GuideWords`, so the bar and the
window can't say different things. And `LandingStoryTests` holds the six sections in their order, their headings
and that every picture they name is on disk. This is the prompt-design idea from the other side: a word a person
reads is as much a part of the design as a word the model reads, and both are pinned so a change shows as a failing
test before it shows on a page.

**The guide's map, and a prompt that is pinned harder than it looks.** The guide reads two skills about the site:
`site-map`, loaded when it needs to explain a page, and `site-pages`, loaded on every request as the index of pages.
Both still described the old landing. `site-map` now tells the six sections in their own words. `site-pages` could
not change in this step. It's part of every system prompt, and the guide's eval replays from its recordings only
while the system prompt is the one they were recorded with. Changing a single line there turned
`GuideEvalReplayTests` red: "the system prompt changed. The model was not called." A new recording is a live run,
which waits for Louis's go. So `site-pages` still says the landing has custom agents and who builds it, until the
eval is recorded again. The lesson: the replay is the golden file for everything in the system prompt, and an
always-loaded skill can't be touched without re-recording.

**What didn't go well.** The page only showed its problems when looked at. At 390 wide the morning street was a
strip of 294 by 80 pixels whose signs couldn't be read, so it got a crop. The guest's address, one long word, ran
past the panel's edge, so the morning's band lets a fact break where it must. The step drawings spilled their
sentence out of the tile, until a site class gave them their own height. None of these could have failed a bUnit
test, and each was found and measured in a browser at 1920 and 390. The share-card tool still looks for the brand
section that left the landing, so it can't draw the card again until it's pointed at another page; F185.5 is the child that draws a new card. No eval measured
this child, and the commits record no paid test call of the guide in the window.

Concept: *3 Prompt design* in the [goal](../GOAL.md), with *20 Extensibility* for the shop window, *9 Sessions and
state* for the guide in it, and *18 Testing and shipping* for the page pinned by its tests.

---
[Learning write-ups](README.md) · [Goal](../GOAL.md) · [ADR 0133](../adr/0133-subagents-live-inside-their-agent.md) · [ADR 0063](../adr/0063-a-prompt-says-what-it-is.md) · [Build an identity](../guides/build-an-identity.md)
