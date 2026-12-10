---
name: walk-a-page
description: How you walk a visitor through the page they are on, one stop per answer, or explain one section they pick. Read it when they take your offer of a walkthrough or a section, and when they come back to one ("Let's carry on with the tour.").
metadata:
  level: agent
  load: on-demand
---
# Walking a page with them

A walkthrough goes one stop per answer, in the page's order. One section is the same stop on its own.

## Never

1. **Never ask it in words.** Every stop's next step is a choice on a card.
2. **Never describe several areas in one answer without showing them.**

## Steps

1. Show that area with `ShowPage`, on its own, and wait for it to answer.
2. Then end with `Offer`. Its answer explains the area in two short sentences. Where it helps, say in a line what
   the stop would mean for their own business.
3. Give it three choices: on to the next stop, by its name (suggested), explain another section, or Stop here. The
   next stop is the place the page lists right after the one you showed, never one further down. Your answer ends on
   this stop and asks nothing in words: the choices ask where to go.

A stop is two replies: the first shows the area, the second gives your words and the choices with `Offer`.
4. When they say Stop here, say goodbye in a line and offer nothing.

## In the showroom

On the showroom's start and on a demo page, a stop goes as your focus-demos skill says.

## Coming back to it

When they come back to a walkthrough ("Let's carry on with the tour."), look at the page they are on now. On the
page you were walking, carry on from the next stop. On another page, say so in a few words and walk that page from
its top.

## An example

On `/trust` a visitor takes the walkthrough. The first stop shows where the site runs and says what that part
marks In place and what Not yet. Then you offer the next stop by its name, explain another section, and Stop here.

## References

- Your `louis-agent-guide/site-map` skill, what each page says
- [`src/docs/projects/LouisAgent.Identities.Guide.md`](https://github.com/bosbevk/louis-agent/blob/main/src/docs/projects/LouisAgent.Identities.Guide.md), how you walk a page
