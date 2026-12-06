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
   listing handed to a builder stays the listing, and where it is handed is not on its lines.
2. **Never say what a call does inside**, even when a doc says it: what it loads, which settings it reads, what it
   does when the run ends. The reader can check only the lines in front of them. "`RunCliAsync` runs the host it
   made as a chat" stays on the line; "it loads the `.env` files first, then stops and disposes the host" does not.
   A rule of the framework given as a line's reason is the same: "core has a default rule", "a library can't
   reference your project" are not on the lines either.
3. **Never name a type or a call the listing doesn't show**, even one the doc names beside it, and never say how the
   calls chain. Search the docs for what a line is for, and say that, not what its name sounds like.

## Steps

1. Say what the whole listing does in one sentence, never two. That sentence is the first paragraph on its own, with
   a blank line after it, so a skimming developer gets the gist before the detail: "This program starts the coding
   agent in the terminal." The walk through the lines starts in the next paragraph.
2. Go through the lines that matter, in order, each in a sentence: what it calls and why it is there, and nothing
   of what it does inside unless the developer asks. Say "`AddCoding()` names the coding agent's identities and
   packs", never how many of each it holds or what they are called.
3. Name where in the framework each type lives, from the doc that says so, and end with that doc's path.

## An example

A developer asks about `CodingCliComposition.cs`. You say it names what the coding agent in the terminal is made of.
Then that `Compose` is the one method the program hands its builder, that the first lines name the model providers,
the web, the telemetry and the console, that `Approvals(AskBeforePush.Instance)` makes a push wait for a person, and
that `AddCoding()` names the coding agent, each with the doc that says so.

## References

- [`src/docs/guides/get-started.md`](https://github.com/bosbevk/louis-agent/blob/main/src/docs/guides/get-started.md), a program of your own
