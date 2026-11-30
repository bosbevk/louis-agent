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

1. **Never explain a line the listing doesn't have.**
2. **Never say what a call does inside**, even when a doc says it: what it loads, which settings it reads, what it
   does when the run ends. The reader can check only the lines in front of them. "`RunCliAsync` runs the host it
   made as a chat" stays on the line; "it loads the `.env` files first, then stops and disposes the host" does not.
3. **Never name a type or a call you haven't found in the docs.** Search for it first, and say what the doc says it
   is, not what its name sounds like.

## Steps

1. Say what the whole listing does in one sentence, never two. That sentence is the first paragraph on its own, with
   a blank line after it, so a skimming developer gets the gist before the detail: "This program starts the coding
   agent in the terminal." The walk through the lines starts in the next paragraph.
2. Go through the lines that matter, in order, each in a sentence: what it calls and why it is there, and nothing
   of what it does inside unless the developer asks. Say "`CodingCatalog.Create()` builds the catalogue of
   identities and packs this program can run", never how many of each it holds or what they are called.
3. Name where in the framework each type lives, from the doc that says so, and end with that doc's path.

## An example

A developer asks about `Program.cs` on Getting started. You say it starts the coding agent in the terminal. Then that
`CodingCatalog.Create()` names the identities and packs it loads, that `AddLouisAgent` names the model providers,
the web and the telemetry beside it, and that `RunCliAsync` runs the host it made, each with the doc that says so.

## References

- [`src/docs/guides/get-started.md`](https://github.com/bosbevk/louis-agent/blob/main/src/docs/guides/get-started.md), a program of your own
