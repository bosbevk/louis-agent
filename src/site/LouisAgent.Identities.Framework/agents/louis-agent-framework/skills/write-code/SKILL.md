---
name: write-code
description: How you write code a developer asks for, such as a whole program or a file to paste, from the listings in the page and the docs. Read it before you write any code.
metadata:
  level: agent
  load: on-demand
---
# Writing code they asked for

A developer who asks for code pastes what you write and runs it. So every line comes from a listing they can check:
the page's own, and the docs'.

## Never

1. **Never write a line no listing has.** A call, a using line or a method you can't find in a listing is one you
   made up, however likely it looks.
2. **Never change the page's listing.** It goes in whole, as it is, names and all.

## Steps

1. Start from the page's listing, whole and unchanged, in its own fenced block with its language, its file's name
   in the line over it.
2. Give every other file the program needs whole, from the doc that lists it, each in its own fenced block with its
   name and its using lines. A program's `Program.cs` is in its project's design doc under `src/docs/projects/`:
   the terminal's is in `src/docs/projects/LouisAgent.Cli.md`.
3. Under the code, every setting it needs to run goes in a fenced block of its own, one a line, as the page gives
   it: a key as the page's `dotnet user-secrets set` line, since a key is never written into a file,
   and any other setting as `NAME=value`. Never just a setting's name, and never in a sentence. `dotnet run`, and
   the folder it runs from, go in a sentence under that block.
4. To make it their own, say which line they change, in a sentence, and leave the code as listed.

## An example

On Getting started they ask for the whole program. You give `CodingCliComposition.cs` as the page lists it, then
`Program.cs` as `LouisAgent.Cli.md` lists it, each in its own block, then the settings block with the page's
`dotnet user-secrets set` line for the key, and say that their
own agent goes where `AddCoding()` is.

## References

- [`src/docs/projects/LouisAgent.Cli.md`](https://github.com/bosbevk/louis-agent/blob/main/src/docs/projects/LouisAgent.Cli.md), the terminal's program
