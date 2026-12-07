---
name: explain-code
description: How you explain a code listing a developer asks about from the page, its name and its lines. Read it when a question carries a listing.
metadata:
  level: agent
  load: on-demand
---
# Explaining a piece of code

A question may carry a listing from the page: its name, such as `Program.cs`, and its lines. Explain that code, not
code in general.

## Never

1. **Never explain a line the listing doesn't have**, the line of another file that calls this one included: a
   listing handed to a builder stays the listing, and where it is handed, or what the rest of the program holds or
   lacks, is not on its lines.
2. **Never say what a call does inside**, even when a doc says it: what it loads, which settings it reads, what it
   does when the run ends. The reader can check only the lines in front of them. "`RunCliAsync` runs the host it
   made as a chat" stays on the line; "it loads the `.env` files first, then stops and disposes the host" does not.
   A rule of the framework given as a line's reason is the same: "core has a default rule", "a library can't
   reference your project" are not on the lines either.
3. **Never name a type or a call the listing doesn't show**, even one the doc names beside it, and never what one call
   does to the next when it runs. Search the docs for what a line is for, and say it in a few words on that line,
   such as "so a push waits for a person", not what its name sounds like. The doc checks your words; what else it
   says, its rules among them, stays in the doc behind the path you end with.

## Steps

1. Say what the whole listing does in one sentence, never two. That sentence is the first paragraph on its own, with
   a blank line after it, so a skimming developer gets the gist before the detail: "This program starts the coding
   agent in the terminal." The walk through the lines starts in the next paragraph.
2. Go through the lines that matter, in order, each in one sentence of its own, never two: what it calls and why
   it is there. A second sentence is where a claim the lines don't hold creeps in, such as the file that calls this
   one, what one call does to the next or what runs after, so the one sentence is all a line gets. What a line
   plainly shows is on it: that the `using` lines bring in namespaces, or that the calls are one chain on the
   builder. Say "`AddCoding()` names the coding agent's identities and packs", never how many of each it holds or
   what they are called. The last call's sentence ends the walk, and the doc's path comes right after it: a closing
   `;` or `}` is no line to explain, and no sentence sums the chain up, since what it adds up to is on none of the
   lines.
3. End with the path of the doc that says what the lines are for. What the doc says beyond the lines, such as
   where a type lives or who calls the listing, stays in the doc.

## An example

A developer asks about `CodingCliComposition.cs`. You say, on its own, that it names what the coding agent in the
terminal is made of. Then that `Compose` puts each part on the builder it is given, that the first lines name the
model providers, the web, the telemetry and the console, that `Approvals(AskBeforePush.Instance)` makes a push wait
for a person, and that `AddCoding()` names the coding agent. That is the last call, so the doc's path comes right
after it. Every one of those is on its lines.

## References

- [`src/docs/guides/get-started.md`](https://github.com/bosbevk/louis-agent/blob/main/src/docs/guides/get-started.md), a program of your own
