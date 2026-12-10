# Draft: F201 Our design system, for mockups

> **Plan draft, not yet approved.** A short write-up of why and what, from Louis's "then we need a design system"
> and "add it as an feature", on 2026-12-10. It becomes the plan he approves, with its steps, when the work starts.

![A Design System artifact drawn from the framework's themes and controls, used by every mockup](diagrams/F201-design-system-overview.svg)

## Context

When F200's Evals page was mocked up in a Claude design canvas, the canvas looked for a design system in the
account and found none. A design system there is an artifact of its own that holds a brand's colours, fonts,
spacing and components in a shape the canvas reads, so every mockup made after it starts in that brand's look.
Without one, a mockup gets a look of its own making: F200's was close only because its colours and fonts were
copied by hand from the glass theme.

The real design system already lives in the code. The framework names 37 colours in
`LouisAgent.Web/Styles/web/settings/_colours.scss`, each theme in `LouisAgent.Web.Themes` (glass, flat and
after-hours) sets every one of them for light and dark, the sites are set in Geist, and `LouisAgent.Web/Controls`
holds 53 folders of controls a page is built from. What is missing is a copy of it that a design canvas can read.

## Design (proposed)

The design system is drawn from the code, never kept by hand, so a mockup can't drift from what a site can really
draw. A small tool reads each theme's values and the framework's names into the canvas's `tokens.json`, with a
README that says which controls exist and how each looks, and publishes it as one Design System artifact. It is
made again when a theme changes. `/design-a-page` then starts every mockup from it.

This is design tooling, not a site change: no page, theme or control moves, so it keeps the frontend's freeze.

### Open choices (asked one at a time when it starts)

Whether the tokens come from the themes' Sass or from the built CSS; whether there is one design system with
the themes as its modes or one per theme; and whether the controls are drawn as pictures of the real ones or
only named in the README.

## Verification

Done when a new design canvas finds the design system without being told, a mockup of a page drawn from it
matches that page on the running site in colours and fonts, and changing a theme's value and making it again
shows the new value.

---
[Plans](README.md) · Related: [LouisAgent.Web.Evals.Public](../projects/LouisAgent.Web.Evals.Public.md), the Evals page F200 built
