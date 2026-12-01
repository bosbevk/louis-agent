# F188: A loader a page shows while it waits

![F188 A loader a page shows while it waits: one loader with named shapes, its three shapes, the windows lighting up, heard once by a screen reader, and /now using it](diagrams/F188-a-loader-while-a-page-waits-overview.svg)

> **Plan, approved by Louis on 2026-12-01.** A reusable `Loader` control in the framework's web that draws the
> outline of what is coming, and /now using it while its report is fetched. Four steps. **Branch:** the cloud
> thread's own, `claude/project-thread-onuw0n`.

## Context

Louis, 2026-12-01, of /now on louis-agent.dev: "we must show a loader here, build a loader control we can reuse, and
use it here". Then: "design me a loader and give me 3 desgins to choose from". The frontend is frozen, and this is
his own ask, so it goes ahead as one small feature.

What is there today. /now's body is `LiveNowBoard` (`src/web/LouisAgent.Web/Controls/Now`). Until the host answers
it draws one `NoteLine` with the page's words for waiting, "Fetching the latest work.", and nothing else. That is
also what the server draws first, before the browser's app has started, so a visitor sees the short page for as
long as the app takes to load and then for the fetch. The framework has no loader control. It has two one-off
pieces: a spinner in the chat's working line and the loading line under the showroom's browser bar
(`FramedWindow.razor.scss`), neither reusable.

His two picks, both 2026-12-01.

1. **The design: "A: The windows light up".** An outline of what is coming, a skeleton, each part lighting in turn.
   Chosen over the breathing dot and the loading line. The three are drawn in
   `/mnt/project-files/designs/loader/index.html`.
2. **The shape: "Named shapes on one control".** One control with a `Shape` choice, chosen over pieces a page
   composes and over each control drawing its own wait.

What was looked up, on 2026-12-01.

- Adrian Roselli, [More Accessible Skeletons](https://adrianroselli.com/2020/11/more-accessible-skeletons.html):
  the outline is hidden from a screen reader and a visually hidden word says it is loading, `role="status"` is
  better than `aria-busy`, which few screen readers honour, the motion sits inside
  `prefers-reduced-motion: no-preference`, and a shape needs 3 to 1 against its page (WCAG 1.4.11). He also stops
  the motion after five seconds for WCAG 2.2.2, which is the finding below.
- [Ant Design's Skeleton](https://ant.design/components/skeleton): one control with switches for a title, an avatar
  and paragraph rows. This is the shape Louis picked.
- [Telerik's Blazor Skeleton](https://www.telerik.com/blazor-ui/documentation/components/skeleton/overview) and
  [Ant's Card](https://ant.design/components/card/), for the two options not picked.
- NN/g's article on skeleton screens could not be fetched that day, so nothing here rests on it.
- Measured: the brand's violet `#6b4dff`, which every theme sets as `--bs-primary`, reads 3.94 to 1 on After hours'
  night page, 4.70 on its dusk page, 3.84 on flat's dark page and 4.75 on flat's light page. Glass's light page is
  measured in step 2.

## Design

A page that waits writes one line: the control, the words for a screen reader, and which outline to draw.

```razor
<Loader Words="@Words[LiveNowPart.Waiting]" Shape="LoaderShape.Board" />
```

`LoaderShape` is an enum with three values, named for what each draws.

- `Lines`: a heading bar and a few lines of words. For a list or a paragraph.
- `Window`: a heading bar over one card's outline. For a card or a tile.
- `Board`: a window beside lines, in Bootstrap's two columns that stack on a phone. This is /now.

The control draws one element with `role="status"`. In it, the words sit in a visually hidden span, so a screen
reader hears them once, and the outline is `aria-hidden`. The outline is drawn in `--bs-primary` as a fine line with
a faint fill of the same colour, and the fill's light rises and falls, one part after the other. The motion is
written inside `prefers-reduced-motion: no-preference`, so with motion turned down the outline stands still. The
control reads only names every theme already sets, so no theme gains a value and none is named (ADR 0124). A
window's corner is the theme's own card corner, so it is square in After hours and round in flat.

The layout is Bootstrap's classes in the markup (`row`, `col-12 col-lg-6`), and `Loader.razor.scss` beside the
control holds only the outline, the fill and the keyframes (ADR 0085, ADR 0094).

The light stops before five seconds have passed, and the outline then stands still and lit. WCAG 2.2.2 asks for
a way to pause motion that runs longer than five seconds, so motion that ends sooner needs none.

### Namespace map

| Type | Folder | Namespace | Step |
|---|---|---|---|
| `LoaderShape` (new enum) | `src/web/LouisAgent.Web/Controls/Loading` | `LouisAgent.Web.Controls.Loading` | 1 |
| `Loader` (new control, `.razor` and `.razor.cs`) | the same | the same | 1 |
| `Loader.razor.scss` (new) | the same | | 2 |
| `LoaderTests`, with a golden file a shape | `src/tests/web/LouisAgent.Web.Tests/Controls/Loading` | `LouisAgent.Web.Tests.Controls.Loading` | 1 |
| `LoaderStylesTests` | `src/tests/web/LouisAgent.Web.Tests/Rules/Styles` if it has room, else beside `LoaderTests` | | 2 |
| `LiveNowBoard` (changed) | `src/web/LouisAgent.Web/Controls/Now` | `LouisAgent.Web.Controls.Now` | 3 |
| `LiveNowBoardTests` (changed) | `src/tests/web/LouisAgent.Web.Tests/Controls/Now` | | 3 |

### Folder tree

A new folder, since `Controls/Text` and `Controls/Labels` each hold six files already, the most a folder may.

```
src/web/LouisAgent.Web/Controls/Loading/
    Loader.razor
    Loader.razor.cs
    Loader.razor.scss
    LoaderShape.cs
```

### What is reused

Bootstrap's grid for the board's two columns. `--bs-primary`, `--web-pane-radius` and `--web-small-radius` from the
themes. The golden-file test shape of the other controls, and `SassStylesheet` for the style test. `LiveNowPart.Waiting`
keeps its words, now read by a screen reader instead of shown. No package is added.

### Pictures left out

The interface, architecture, communication and objects pictures are left out. The plan adds one control and one
enum, calls nothing new and holds nothing new in memory, so the overview and the namespace map say all of it. Ask
and I'll draw any of them.

## Steps

Each is one commit with its test, shown to you before it is committed, and a stop after it.

1. **The control and its three shapes.** The test first: `Loader` draws one `role="status"` element, its words once
   in a hidden span, its outline `aria-hidden`, and each shape's markup matches its golden file. Then `LoaderShape`,
   `Loader.razor` and its code-behind. This commit also saves this plan, its overview picture and its rows in the
   plans' index, the TODO and the work log.
2. **How it looks.** The test first: the control's styles read `--bs-primary`, hold no fixed colour, and move only
   inside `prefers-reduced-motion: no-preference`. Then `Loader.razor.scss`. Looked at with `/check-a-page` at
   1920 by 1080 and 390 wide, in After hours, flat and glass, light and dark, with glass's light page measured.
3. **/now uses it.** The test first: while it waits, `LiveNowBoard` draws the `Board` loader with the page's
   waiting words and no note line, and when the report lands the loader is gone. Then the one-line change in
   `LiveNowBoard.razor`. Looked at on the running site, with the fetch slowed so the loader can be seen.
4. **Closed.** The control in `src/docs/projects/LouisAgent.Web.md`, the write-up in `src/docs/learning/`, the TODO
   and work-log rows, and this plan deleted. Then the code review, on your yes, and the pull request.

## Verification

The tests of what each step touches, before its commit. Before the pull request, `main` merged in and Core's rule
tests (`RepeatedName`, `FileSize`, `FolderSize`) run here, and the full suite on GitHub in the pull request's
checks. Nothing here costs money.

**Done when:** /now shows the board's outline from its first paint until its report lands, in After hours and in
flat, light and dark, at desktop and at 390 wide with no sideways scroll. A screen reader hears the waiting words
once. With motion turned down nothing moves. A second page could show a loader with one line and no new style.

## Concepts

- Step 1: a control as a contract. One enum says the shape, so a page configures and never draws (ADR 0125, ADR 0024).
  It sits under *Testing and shipping*, skill 18, for the golden-file test that pins markup.
- Step 2: perceived speed and accessible motion. What a visitor sees while a call is slow, and how it is told to
  someone who can't see it. This is web craft more than AI engineering, and the nearest skill is 17, *Observability*,
  only loosely: showing that work is under way.
- Step 3: the same wait an agent's answer has. A page that streams or fetches a model's result needs a waiting
  state, and this is the piece later pages reuse for it.

## Approved during the build

- **2026-12-01, the plan.** Louis: "build the loader and merge", which approved this plan and asked for the four
  steps built through to the merge.
- **2026-12-01, the motion.** His pick "Stops after about five seconds", over "Runs until the report lands" and
  "Never moves, only a still outline".
