---
name: draw-a-diagram
description: Draws, changes or fixes a picture in the docs, as a JSON file the repo's tool draws as an SVG. Use when a doc needs a picture, or when a diagram's JSON under a diagrams folder is added or edited. Holds the four steps, the shapes and tones of each kind, and which pictures a project doc shows.
---

# Draw a diagram

Three things are never done. Read them first.

1. **Never edit an SVG by hand.** A test compares each SVG with what its JSON draws, byte for byte.
2. **Never put a Mermaid block in a doc** (ADR 0118). A picture is a JSON file our own tool draws.
3. **Never commit one without the other.** The JSON and its SVG go in the same commit.

## The four steps

The guide has every field and a whole example of each kind of picture: `src/docs/guides/draw-a-diagram.md`. Read it
before writing a kind you have not written in this session.

1. **Write the JSON** in the `diagrams/` folder beside the doc, named for what it shows. First look in that folder
   and the doc for a picture of the same thing: one that is there is changed, never drawn a second time. Every
   file has a `kind`
   (`cards`, `flow`, `sequence`, `classes`, `nested`, `composite` or `ticket`), a `title`, a `caption`,
   and the kind's own part. A `flow` also says its `type`, straight after its `kind`: `component` for parts,
   `activity` for the steps of a procedure, `object` for instances in memory, `package` for sets of projects,
   `deployment` for what runs where. The guide's *Say the type* has all eight.
2. **Draw it.** `dotnet run --project src/tools/LouisAgent.DocDiagrams` draws every picture that changed. A plan's
   pictures live in the planning repository, so draw them with `-- --docs ../louis-planning/louis-agent/docs`; the docs tests'
   overlap checks don't reach them, so look at each SVG.
3. **Link it** in the doc as a markdown image whose alt text says what the picture shows.
4. **Check it.** `dotnet test src/tests/tools/LouisAgent.DocDiagrams.Tests`, then look at the SVG yourself. The Read
   tool shows a PNG but not an SVG, so a session that can't open the SVG makes a PNG of it in the scratchpad with
   a headless browser, never beside the doc:
   `"C:/Program Files/Google/Chrome/Application/chrome.exe" --headless --disable-gpu --screenshot=<scratchpad>/name.png --window-size=<the SVG's width>,<its height> file:///<the SVG's absolute path>`,
   the size from the `width` and `height` on the SVG's first line, then reads the PNG. Type the sizes as numbers, one
   command a picture: the git guard refuses a shell variable there. With no browser or converter on the machine, it says
   the picture wasn't looked at and leans on the tool's own checks, `-- --check` and the overlap tests. The hand-over
   names which of the two it did.

## The names an icon and a tone take

The tool reads `icon` and `tone` as enums, so a name it doesn't hold stops the picture from being drawn ("can't be
drawn: The diagram's file can't be read: The JSON value could not be converted to …DiagramIcon", with the path and
the line). Pick from these, never from memory: `lock`, `orange`, `tool`,
`check` and `list` look right and are refused.

| Field | The names |
|---|---|
| `icon` (37) | `chip`, `user`, `users`, `box`, `server`, `database`, `world`, `message`, `shield`, `code`, `folder`, `file`, `browser`, `checks`, `chart`, `cloud`, `settings`, `branch`, `mail`, `search`, `book`, `terminal`, `stack`, `info`, `calendar`, `clock`, `phone`, `home`, `tag`, `paw`, `bed`, `dining`, `scales`, `exchange`, `chevron-left`, `chevron-right`, `play` |
| `tone` (7) | `plain`, `blue` (who starts it), `green` (this project's parts), `violet` (the framework), `teal` (contracts and data), `amber` (files, databases, logs), `red` (what runs outside the process) |

They are the `[WireName]`s of `DiagramIcon` (`src/web/LouisAgent.Diagrams/Icons/`) and `DiagramTone`
(`src/web/LouisAgent.Diagrams/Tones/`); when the two disagree with this table, the code is right and the table is
fixed. The guide's *The icons* groups them by what they are for.

## A shape on a flow's box

A box of a `flow` names a `shape` only where the shape means something, and most name none.

- `data`, a slanted box: a file, a folder, a log, a database or a store. A class only when its label names the
  file or the store beside it.
- `decision`, a box with pointed ends: a box that asks a question, or says a choice is made there, each arrow out an outcome.
- `terminal`, a pill: a person. In a picture that tells steps in order, also what sets it off and what it ends in.

## The overview's shape

A project's overview is a `cards` picture in one shape. The project is the `highlight` card, alone in the first
row, and is drawn as a headline. Its main parts are in the row under it, each linked from it, so they hang from
its rail. What else it has goes in a further row with no links, and is drawn quiet. A link joins neighbouring rows
only.

## A sequence's tones

A `sequence` shows a tone on a participant's badge and nowhere else: every call is the look's violet running to
blue, and every answer is grey. So give each participant the tone that says what it is, and don't count on a
call's colour to say who sent it. The picture writes its own title and its own key.

## A class chart's kinds

In a `classes` picture a type's badge shows a letter read from its `kind`: write `interface`, `record`, `enum`,
`abstract` or `static` in it, or the badge shows C for a class. A relation's `kind` decides its line: `holds`,
`inherits` and `implements` are the violet structure, `creates` is blue and `uses` is thin grey. Choose `holds`
for what a type is built of and `uses` for what it only calls.

## Where a project doc's pictures go

A project's kind decides the least its doc shows, and the doc names what it adds: the first words of its
`**Kind:**` line, and its `**Also shows:**` line. The table of kinds is in the guide, under *Which pictures a
project doc shows*, and `ProjectDocsTests` holds a doc to exactly that. The overview (`cards`) stands just above
its *Purpose*; every other picture beside the part of *How it works* that it explains.

A project that has components shows them too: a `nested` picture for each of its main components, since
one picture is of one component. Name each `{project}-components-{what}`. It shows what holds what, what is
handed down and what is said back up. Read the component's markup and its code-behind before you write it:
every box, pin and neighbour is one the code has.

A class worth opening up gets a `composite` picture: one class, the parts its constructor builds, a port for
each thing asked of it and each thing it is handed. Name it `{project}-{class}`. Read the class's fields, its
constructor and its public methods first: every part, port and connector is one the code has.

## Checks

- Every `icon` and `tone` is in the table above, and every box and arrow is one the code, the ADR or the plan has.
- The JSON and its SVG are both in the commit, and `dotnet run --project src/tools/LouisAgent.DocDiagrams -- --check`
  ends "0 stale, 0 that can't be drawn".
- The doc links the SVG with alt text, beside the part it explains, and no picture it had was lost or doubled.
- Each SVG was looked at, through a PNG in the scratchpad where Read can't show it, or the hand-over says it wasn't.

## Handing it over

Show Louis the JSON, the SVG looked at, and the `--check` line, with the step that changed it. A picture that draws
wrong, or a kind or a field the tool refuses, goes to him as a finding, never worked round in the SVG.

## An example

A small `flow` picture of the guide's bar, in the shape the guide shows. Three boxes, the first a pill since it
starts the story, and one dashed arrow that carries a word.

```json
{
  "kind": "flow",
  "type": "component",
  "title": "The guide's bar: an answer and its caption",
  "caption": "The bar asks the hand-over which answers to draw as captions.",
  "flow": {
    "nodes": [
      { "id": "visitor", "label": "The visitor", "icon": "user", "tone": "blue", "shape": "terminal" },
      { "id": "bar", "label": "AgentBar\ndraws the captions", "icon": "message", "tone": "green" },
      { "id": "handover", "label": "CaptionHandOver", "icon": "chip", "tone": "violet" }
    ],
    "edges": [
      { "from": "visitor", "to": "bar" },
      { "from": "bar", "to": "handover", "word": "Draw", "style": "dashed" }
    ],
    "direction": "down"
  }
}
```

## References

- [Draw a diagram](../../../src/docs/guides/draw-a-diagram.md), with every field and a whole example of each kind
- [ADR 0118](../../../src/docs/adr/README.md), why a picture is our own JSON and never Mermaid
- `ProjectDocsTests`, which holds the pictures a project doc shows
