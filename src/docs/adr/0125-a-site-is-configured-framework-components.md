# 0125. Every page is configured framework components

**Status:** Accepted, amended 2026-11-27 and 2026-11-28 · **Date:** 2026-11-16 (Louis: "our site may not contain html tags only
configured components from core.web", "this can be split into 2 control all of H3 and p in a control and all of ul
and kids in a control. we must think like this and make it a rule", "then we would not had this styling issue now",
"an ADR"; and of the first wording, "no a site can add a onceoff look on it own") · **Recorded:** 2026-11-16 ·
**Amended:** 2026-11-27, from a site's pages to every page and view (Louis, of the budgets page's raw table and
fields: "should this be framework compoennts?", "check all because we should have our own label and textbos text
area et.", "these also, our packs must make use of framework controls", "this should be an ADR I thought there was
one"; his picks: our own controls, one look, all of it converted in F7.1, this ADR amended) · **Amended:**
2026-11-28, how a one-off look and a site's own drawing are made without HTML (his picks "Split: move or rebuild",
"Rebuild the kit too", "SVG file + image control", and of this rule, "Amend both")

**It binds** every page and view: a site's, a framework area's (the accounts, the evals, the budgets, the admin, the
chat) and a pack's web views, and the framework's web, which gives them all their controls.

## Context

louis-agent.dev wrote its sections in plain HTML: a heading, a paragraph, a list of entries with a name in bold
code and a sentence after it, written out again on each page. Its own stylesheets gave those tags their look. When
the site was asked to wear the theme alone and its own sheets came out (FX162), every one of those sections lost its
look at once, because nothing in them was the theme's. The same shapes were repeated across pages, each copy styled
by the site, so a look could only be changed one site and one copy at a time.

Three ways were open. A site could keep its HTML and the framework could style bare tags everywhere, which reaches
every site but makes a heading or a list look the same wherever it stands, the chat and the admin included. A site
could keep its HTML and its own sheets, which is how it was, and which is what broke. Or a site could hand its words
and data to the framework's controls, one control for each shape it repeats, so the look is the control's and the
theme's, and the site never draws it.

The rule reached only a site's pages, so the framework's own areas and the packs' views kept drawing raw HTML: on
2026-11-27, 191 of the framework web's 238 Razor files and 11 of the packs' 13 held it, each form's fields, tables,
figures and quiet lines styled its own way. A new area's page, the budgets', was about to add one more copy of each.

## Decision

1. **No page or view holds HTML elements**, a site's, a framework area's or a pack's. A page is the framework's
   components, given its words and data as parameters and records. A raw element (a field, a label, a table, a
   figure, a quiet line, a section) lives only inside a control in `LouisAgent.Web`, which draws it once for every
   page, in one look the theme gives.
2. **Each repeated shape is one control in `LouisAgent.Web`, drawn by the theme.** A heading with its lede is one
   control, and a list of named entries is another. When a page needs a shape any site could use and the framework
   has no control for it, that control is built in the framework first. The theme styles each control (Louis,
   2026-11-27: "the theme stylkes each framework compoents"): a control reads the theme's names, as ADR 0124 says,
   so a theme restyles every control wherever it stands, and no page or view styles one of its own.
3. **A site may still add a one-off look of its own**, for something only it has, and it holds no HTML either. A
   part any site could draw as it stands moves whole into `LouisAgent.Web`'s controls; a layout of smaller shapes is
   rebuilt from controls, a missing one built in the framework first. Its look is the site's own class on the
   framework's control, a parameter every such control takes, styled in a global partial led by that class, so it
   outweighs the control's plain look (the showroom's mock websites wear theirs from `web/showroom/`). A site's own
   drawing, such as a business's mark, is a file in its `wwwroot`, drawn by the framework's `MarkImage`.
4. **Text that needs inline code or emphasis is passed as Markdown**, which the framework renders safely, so a site
   never writes a tag inside its words.
5. **A test holds it.** It finds every page and view outside the controls that holds an HTML tag; the list of those
   still waiting, which could only shrink, emptied on 2026-11-28, so a page or view that grows one now fails.

## Consequences

A theme change reaches every page's shared shapes, a site's, an area's and a pack's, with no edit to any of them.
A pack's views and the framework's areas look like the rest of the site they're in. And since a page is only
controls given words and data, a page is data: a site can be built by choosing controls and filling in their words,
by a person or by an agent (Louis, 2026-11-27: "that way when we automate website build in the future we are ready"). Every new shared shape costs a framework
control first, before a page can use it. A site's own one-off look is its own to keep in line with the theme. A
site's pages read as data: what is on a page is its words, and how it looks is the framework's.

## Links

[ADR 0084](0084-every-site-is-built-on-the-frameworks-web.md) (every site is built on the framework's web) ·
[ADR 0120](0120-nothing-is-hand-wired-from-the-framework.md) (nothing is hand-wired from the framework) ·
[ADR 0124](0124-a-sites-look-is-a-theme-and-a-style.md) (a site's look is a theme and a style)

---
[ADRs](README.md) · [Docs index](../README.md)
