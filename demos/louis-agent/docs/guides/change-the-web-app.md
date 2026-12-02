# Change the code-review web app

> **How-to.** Change `demos/louis-agent/web/LouisAgent.CodeReview`, the browser app for chatting with the coding
> agent, browsing the workspace and reviewing changes: run it, add a control, call a new endpoint, add a theme, place
> its words, and test it. The framework's website left this app in F124: changing it is
> [Change the framework's site](../../../../src/docs/guides/change-the-site.md). **Elsewhere:** how it works in
> [LouisAgent.CodeReview](../projects/LouisAgent.CodeReview.md); what it shares with Puls in
> [Change the framework's web](../../../../src/docs/guides/change-the-web.md); the folder rules in
> [hosts-and-web.md](../../../../.claude/rules/hosts-and-web.md).

![Change the code-review web app: run it, add a pack's control, call an endpoint, add a theme, place its words, and test it](../diagrams/change-the-web-app.svg)

The app is Blazor WebAssembly, served by the coding agent's API on the same origin, so it has no settings of its own.
It's a small site on the framework's web: `Pages/ChatPage.razor` is a thin page on `ChatShell`, at the root and at
`/chat`, and `Layout/AdminLayout.razor` a small one on `AdminShell`. Files, Changes and Branches aren't its own: they're
the files and git packs' views under `packs/web/`, opened as admin screens.

## Run it

```bash
docker compose -f demos/louis-agent/docker/docker-compose.yml --env-file demos/louis-agent/config/.env up -d --build api      # http://127.0.0.1:5082
dotnet run --project demos/louis-agent/hosts/LouisAgent.CodingApi                             # http://127.0.0.1:5081
```

The coding agent's program, `LouisAgent.CodingApi`, references this app, so that's what it serves. After a change to
the app, rebuild the `api` image or restart the run. If the API needs its key, `Api:ApiKey`, enter it under *API key* in the
sidebar; it stays in this browser.

## Add a control

A control for a pack isn't this app's. It goes in that pack's web project under `packs/web/` and opens as an admin
screen, as the git pack's `GitChangesView` does ([Build a pack](../../../../src/docs/guides/build-a-pack.md)). Then:

1. Register it in `CodeReviewAreas`' `PackViewsOf`, as `GitWebViews.AddTo(views)` does. A pack's view draws with
   the framework's controls and has no styles of its own (ADR 0125), so nothing goes in `Styles/app.scss`.
2. Add a link in the `Views` slot of `Pages/ChatPage.razor`, if the chat's sidebar should have one. `PackMenu` lists it
   on the admin pages by itself.
3. A button that asks the agent for something uses `ChatHandoff`, which opens the chat with a draft and sends nothing.

## Call a new endpoint

Components never use `HttpClient`. A call only a pack's views make is an extension method on `AgentApi` in that pack's
web project, as `AgentApiGit` is. A call both apps make goes in `AgentApi` itself
([Change the framework's web](../../../../src/docs/guides/change-the-web.md)). The endpoint itself is the API's
([Change the API](../../../../src/docs/guides/change-the-api.md)), protected by its key.

## Add a theme

A theme is values, in a dark and a light style, and retro is the one to copy. Copy the folder `Styles/retro/` to
`Styles/{id}/`, and in its `_dark.scss` and `_light.scss` change the selector to your id and set each name to your
value. Every name has to be set in both sheets, or another theme's value shows through. List the two sheets in
`Styles/app.scss` beside retro's. The folder's name must not start with `theme-`, since that is how the framework's
own themes are told apart.

Besides the colours, the sheet sets four things that are easy to forget. `SurfaceNamesTests` lists every name a theme
sets, and the framework's own themes are held to all of them by `GlassSheetTests`, `FlatSheetTests` and
`AfterHoursSheetTests`.

A button's corner and what hangs above it. `--web-press-radius` is the corner a button takes: set
`var(--web-pill-radius)` to keep the pill, or a small value for a square sign. `--web-press-hang` is a CSS background
drawn in the 50 by 14 pixel space just above a button: set `none` for nothing, or two gradients written in
`currentColor`, as After hours' sheet does, so the strings take the button's fill or its words' colour.

A card's own words and grounds. A card sets the page's text, line and ground names again for everything inside it,
from names of its own: `--web-pane-ink`, `-bright`, `-text`, `-soft-text`, `-quiet-text`, `-faint-text`, `-link`,
`-line`, `-done-text`, `-ok`, `-warning`, `-tag-ink` for a plain tag's words, `-words` for a word with no rule of its
own, the four grounds `-page-fill`, `-panel-fill`, `-menu-fill` and `-inset-fill`, and the number form of the status
colours and three grounds, such as `-panel-fill-rgb`. If your card sits on the page as a panel does, add
`@use "theme-card";` at the top of each sheet and `@include theme-card.page-own();` in its block, as retro does, and
every name is the page's own. If your card is lit, a bright card on a dark page, write them yourself with words and
grounds that read on the card's fill, as `theme-after-hours/_dark.scss` does, and write each one that has a number
form with `@include colours.both(web-pane-panel-fill, #ebe8ff);` so both forms come from one value. `-words` loses
to a piece's own colour but not to one handed down, so a part of your app that gives its cards words of its own sets
`--web-pane-words` there too. A card can be given a see-through glass colour, so set `--web-glass-least` as well: 0%
lets a card show the share it asks for, and 100% keeps a tinted card solid, which a lit card with dark words needs.
`SurfaceNamesTests` lists every name a theme must set.

The page's picture. `--web-page-lights` is what lies behind every page and `--web-page-lines` its lines: set each to
`none`, to a gradient, or to the address of a file a library serves, with its version in the address.

The contrast. Copy `AfterHoursInksTests` in `src/tests/web/LouisAgent.Web.Themes.Tests/AfterHours/` for your theme.
It works the contrast out with the shared `Contrast.Between` of `LouisAgent.Web.Testing`, never rounded up, and holds
each word to 4.5 to 1 on what it stands on, in both styles: the page's words on the page and the panels, a card's words
on the card and on each of its four grounds, the main button's words on its fill, and, if you lay a picture behind the
page, every word on the picture's colours. `FlatInksTests` is the smaller one to copy for a plain theme.

Then copy `RetroTheme.cs` to a class for your theme, with its id and the name the switch shows, and name it in
`CodeReviewAreas`, after `.Retro()`. The first theme named is the default. Ids are lowercase letters, digits and
dashes. The frame's switch offers the new theme with no other change.

Rules that only your theme needs, as retro's terminal dressing is, go in a sheet of their own under
`:root[data-theme="{id}"]`, listed last in `app.scss`. They are the app's rules, not the theme's.

## Words

The shared components' words come from `ChatText`, whose defaults are this app's English (`AddSiteAreas` registers
`new ChatText()` when the app names no other). A label in a `.razor` is markup and stays there. A text built in C# (a notice, an error) goes in a
class of the app's words rather than inline, as Puls keeps its own in `Text/`
([ADR 0009](../../../../src/docs/adr/0009-message-text-as-enum-templates.md)).

## Test it

```bash
dotnet test demos/louis-agent/tests/LouisAgent.CodeReview.Tests
LOUIS_UPDATE_GOLDEN=1 dotnet test demos/louis-agent/tests/LouisAgent.CodeReview.Tests     # after a deliberate markup change: then read the diff
```

The packs' views and their plain classes (`UnifiedDiff`, `Patch`, `RelativeTime`, `CodeLanguage`, `FileSize`) are
tested under `packs/tests/`. `Pages/ChatPageTests` renders the whole page with bUnit against `FixtureApi`, a stub of
the API from `src/tests/web/LouisAgent.Web.Testing`. The client is the real `AgentApi`, and the message streams a
recorded Puls turn. The empty page and the page with the turn are pinned to `ChatPage.empty.html` and
`ChatPage.turn.html`. The tests run in the invariant culture (`TestCulture`), so the golden files never depend on the
machine.

Then check it in a browser: send a message, open a file, stage and commit a change, merge a branch. Nothing pushes:
the API's git endpoints never push.

## Before you ask for a review

- [ ] No `@code` in a `.razor`; new logic in a plain class with its test.
- [ ] New calls go through `AgentApi`, never `HttpClient` in a component.
- [ ] The golden files' diff is exactly the change you meant.

---
[Guides](../../../../src/docs/guides/README.md) · [Docs index](../../../../src/docs/README.md)
