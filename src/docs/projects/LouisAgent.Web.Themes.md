# LouisAgent.Web.Themes — design

> **Kind:** contracts library (`net11.0`, built as a Razor class library so it serves files) · **Path:** `src/web/LouisAgent.Web.Themes/` · **References:**
> LouisAgent.Web only · **Used by:** LouisAgent.Site (glass, then flat), LouisAgent.SiteFramework (flat), the
> code-review app (glass and flat, beside its own retro) and LouisAgent.Starter, and so what `dotnet new louis-site`
> makes

![The themes: one project a site names its looks from, glass, flat and After hours, each a folder holding its theme's id and name, and nothing else](diagrams/LouisAgent.Web.Themes.svg)

## Purpose

A site on the framework can wear a theme, a look a visitor picks. This project holds the themes: glass, flat and
After hours, each in a folder of its own. After hours has both its sheets, night and dusk, and louis-agent.dev
offers it first, before glass and flat. A theme is only values, so nothing here holds a component or a rule for one. Each
theme tells a site it is there, and holds the values it sets.

A site offers a theme by naming it among its areas, `.Glass()`, `.Flat()` or `.AfterHours()`, the way it names its admin or its
showroom. The first theme a site names is its default. louis-agent.dev names all three, After hours first, so a first
visit is After hours and the switch lists After hours, Glass and Flat in that order. Its style follows the visitor's
clock too, so that first visit opens at night in the evening and at dusk by day; that is the framework's web's,
not a theme's, and works with any theme ([LouisAgent.Web](LouisAgent.Web.md)). The framework's own site and the
starter name only glass and flat, and a site that wants After hours adds the one word.

The rest of this doc says how a site names a theme, what a theme is, and then the values each theme sets, from the
page behind to the mark. It goes on to the drawings a theme hands over as values, and how the tests hold every theme
to the framework's names. It ends with the files, to look things up, and the tests.

*Decided in:* F151.2, F185.1, [ADR 0124](../adr/0124-a-sites-look-is-a-theme-and-a-style.md).

## How it works

### 1. A site names a theme

Each theme is an extension on the framework's `SiteAreasBuilder`: `GlassTheme.Glass()`, `FlatTheme.Flat()` and `AfterHoursTheme.AfterHours()`.
Each adds one area, `theme-glass`, `theme-flat` or `theme-after-hours`, that carries its theme and nothing else: it registers no service
and brings no page. The site's areas then list the themes in the order the site named them, so a site that names
glass and then flat opens in glass. A theme named twice still counts once, as any area does.

The extensions live here and not in the framework, because the framework's web can't name a theme. Dependencies
point one way, from this project to the framework, as they do for the accounts library.

A site can add a theme of its own by the same door. The code-review app's retro is one: a class in the app with its
`SiteTheme` and an extension that adds its area, and two sheets of values in the app's own Sass
([its design doc](../../../demos/louis-agent/docs/projects/LouisAgent.CodeReview.md)). Nothing in this project
or in the framework knows of it.

A site outside this repository takes the themes as a package, `LouisAgent.Web.Themes`, which brings
`LouisAgent.Web` with it. The package carries the sheets, which the site's build unpacks into
`obj/framework-sass/`, and the drawings, which are served at the same `_content/LouisAgent.Web.Themes/` address
as here. So the site names `obj/framework-sass` in the include paths of its `sasscompiler.json`, forwards the sheets
it wants from its own `app.scss`, and names the theme among its areas. A site that takes a theme also adds
`@forward "web/settings/fonts";` to its `Styles/app.scss`: every theme names Geist and Geist Mono, and that sheet is
what declares them. It expects the CSS at `wwwroot/css/app.css`. A test in
`LouisAgent.Packages.IntegrationTests` builds such a site with all six sheets, and fails if the package lacks a
drawing they name.

### 2. What a theme is

Each theme holds a `SiteTheme`: its id, which goes into the page's `data-theme` and into the selector of its
stylesheet's blocks, and the name a switch shows a person. Glass is `glass` and Glass, flat is `flat` and Flat, After hours is `after-hours` and After hours. The
framework checks the id when the theme is made.

![The types: a class per theme adds its area through the framework's builder, the area carries the theme, and the site's areas list it](diagrams/LouisAgent.Web.Themes-interface.svg)

### 3. A theme's values

A theme's look is a sheet of values for each style, in its folder under `Styles/`, such as
`Styles/theme-glass/_dark.scss`. The sheet is one block, under `:root[data-theme="glass"][data-style="dark"]`,
that sets every name the framework sets: about sixty colours, each written through the framework's `colours.both`
or `colours.numbers` so its two forms agree, the faces and the easing, and the surfaces, such as a pane's fill, rim
and blur. When the page's `<html>` says that theme and that style, the block's values win over the framework's.

Glass in the dark is black with white words and Ultraviolet for the purple. A pane is its drawing and nothing
else: no colour is painted under it and it has no border of its own, since the drawing holds its rim and its
lights. The page shows through it sharp, with no blur, only a little brightened and deepened in colour, and it
throws the shadow of something that stands off the page. At rest it carries a painted still bend at its edge: the
light a lens would gather at its thick rim, white from the top left and a little violet at the far corner, drawn
once as the pane's light and a few shadows inside its edge. Nothing in glass blurs what is behind it, the bar and
the chips included. The agent's answer that floats over the page, and the talk it opens into, are clear glass with
no blur too, but over a soft body nearly as thick as paint, a pale grey violet in the light and a deep violet black
in the dark, so the page's words under them never read through. A piece set into the page, an inset such as the
chat's card or a field, is as see-through as a pane. A press is its drawing too, with white words, no line round the second button, and a short
dark shadow under it. A bar is a plain band of deep violet over a hairline in the dark, and white glass in the
light: white the page shows through, brightest at its top, over a white edge. Neither has a blur. Flat sets an
inset to its page's colour with its hairline.

The agent's bar at the page's foot is glass in its own way. It wears a field's drawing, the resting one and the
focus one while it is typed in, over a dark body that is half see-through, so words that scroll under it stay out
of the way. Where the words go is sunk into it with shadows only, and each chip over
it wears the second button's drawing over a nearly solid body, since a chip floats over anything and must stay
readable. Flat gives the three the look of its bar, its inset and its pane.

The mark is a drawing as well, and glass has three of it. Standing alone it is a clear bubble with a white l in
it in the dark, and a violet ball inside clear glass in the light. In the agent's bar it is the violet ball in
both styles. As a letter of the site's name it is the bubble with no l, drawn a little larger than its box. Each
drawing moves a slow light across itself, and holds still under less motion. Since the drawing holds the l, glass
gives the mark no disc, no gloss and no ink, so a letter a component writes on the mark does not show. A site
whose agent is not louis-agent's sets the mark's drawings to none and the mark's own names, as each business in
the showroom does.

The page behind the glass is part of the theme. Glass lays a picture of silk ribbons of light behind the page's
content, one for the dark and one for the light, each 3840 by 2160 pixels and stretched to cover the screen. It sits
on a layer of its own that holds still while the page scrolls, so nothing behind the glass is painted again as the
visitor reads; under the agent's bar the page's content fades into that same picture. The pictures are files this
project serves beside the drawings, `glass/dark/silk.webp` and `glass/light/silk.webp`. Glass draws no lines of its
own. Flat draws no lines either and no lights: its page is one solid colour, a white a tad darker than white in the
light (`#f7f7f8`) and a very dark grey, almost black, in the dark (`#0c0c0e`).

After hours lays the sky behind the page, the same way glass lays its silk: a picture this project serves,
stretched to cover the screen and held still on that same layer. It names no business, so any site can wear it.
At night it is `after-hours/dark/sky.svg`, a sky that runs from the page's own near black violet at the top to a
deeper violet at the foot, with seventy small, faint stars across its upper part and a pale crescent moon high on
the right. At dusk it is `after-hours/light/sky.svg`, the page's pale lilac running to a deeper lilac, `#cfc9ff`, at the
foot, with a white moon and a soft white glow in the same place. Both are SVGs written by hand, a few kilobytes each,
and each says in a comment how it is drawn, the stars' pattern too, so it can be drawn again.

Words stand on the sky wherever the page shows through, and the sky does not scroll with them, so a word may stand
on any part of it. `AfterHoursInksTests` reads each sky's colours from its file and holds every word the page writes, and a
word in each of the five accents, such as the line over a demo's title, to 4.5 to 1 on all of them, from the top
to the foot. At night they pass on the deepest violet at the foot. At dusk the foot is a real lilac, so the dusk
sheet's accents are deeper than the ones glass and flat use in the light: its red is `#a12a22`, its amber
`#6b4c00`, its blue `#1c4fa8`, its green `#146439` and its purple the brand's deep violet, `#3a22c4`. Its error
words are a deep red, `#9a2f29`, and the faint words are the closest to the line there, at
4.82. The moon and its glow are lighter than the page, so words read on them better still. The moon is the one
bright thing in the sky. It stands high on the right, at 1700 across a picture 1920 wide, drawn in from the picture's
edge. The layer that holds the picture fills the screen and holds still while the page scrolls. On a site that lets
the page's lights drift, as louis-agent.dev does, the layer is laid a little larger than the screen and moves slowly,
so the picture's edges stay out of sight. Stretched to cover, the picture shows only its middle on a phone, so there
the moon is out of sight and only the stars show.

Glass bends what is behind a pane as real glass does, in the pane under the pointer and in the one picked or
shown. Its glass is 52 pixels thick at the edge and its middle stands 70 higher, the cards of the design page.
Flat has no lens, so its panes stay as they are. The bending itself is the framework's, in its frame.

A pane that answers the pointer differs between the two as well. In glass it lifts three pixels, wears no edge and
keeps the shadow it always throws, since its light is in the hover drawing. In flat it stays where it is and only
its line changes colour, a darker grey in the light and a lighter one in the dark, as the design's card does. That
is why flat draws a pane's line as a one pixel line inside its edge, with no border: under the pointer the
framework puts the hover edge where the resting line was, so the same line takes the new colour and nothing grows.
What floats over the page throws a pane's shadow in glass, and in flat wears the same line.

The presses answer the pointer through values too. In glass the hover drawing does it, over the press's own
colours. In flat, which has no drawings there, the main button turns the lighter violet, the second button fills
with the words' colour and takes the page's colour for its words, and a chip floating over the bar takes a line in
the words' colour. A small plate an icon stands on in a card, such as a tile's, is white glass with a soft shadow in
glass, and in flat the page's own colour with no shadow.

A veil, the thin sheet the showroom lays over its stage, is a pane's own glass in the glass theme: see-through,
with the pane's colour change, no blur and no edge. In flat it is the pane's fill with a hairline and no blur.

A tray is what holds a group of things together, such as the days of what shipped on the now board. In glass only a
card is glass, so glass draws a tray as a card's glass, in both styles: the card's drawing over its still bend and its
light, the card's edge, its shadow and what it does to the page behind, with 1rem of room inside. Flat has no depth,
and After hours draws none either, so both set the tray to nothing, in both styles: no fill, edge, shadow or blur,
and no room inside. What a tray holds then sits on the page in line with the rest.

Glass in the light turns white and black over and keeps the purple. The page is a wash of the violet, mixed from
its second step a little over half way into white, so it follows the purple and is deep enough for a white rim to
stand against. The words are black, and a visitor's mark is black. A pane is its drawing here too, with the page
sharp behind it, a little deepened in colour, and a soft violet-dark shadow under it. A bar is a plain pale band with a
hairline.

Flat draws every surface as one solid colour with a hairline round it, with no gradient, shadow or blur anywhere,
so a pane's rim, light, shadow and blur are all `none`. In the dark the page is almost black and a pane a dark grey a
step lighter (`#141418`). In the light the page is a tad darker than white and a pane a solid grey clearly darker than
it, with a firmer grey line, since a card on a white page must be darker than the page. The press is the same solid violet in both, the second button
an outline in the words' colour.

Flat has no shadow to set a piece apart, so its lines and its quiet words have to carry that on their own. In the
dark every line is one firmer grey, `#404048`: a pane's, a card's, a field's, the bar's, a chip's and the
scrollbar's, so a card on the near black page shows its edge. In the light the line stays `#a7aaba`. Flat's
faintest words, a note under a band or a hint in a field, are a grey dark enough to read on a pane and not only on
the page: `#5f5f6c` in the light and `#8c8c98` in the dark, and a listing's comments take the same grey. Each of
the three inks, the words, the quieter words and the faint ones, reads at 4.5 to 1 or more on the page, on a pane
and on a dialog, which is what WCAG asks of text.

A word of code in running words, such as `dotnet run` in a sentence, is drawn from three names a theme sets: its
fill, its ink and its edge. Flat makes it a plain chip, the listing's grey with the words' own colour and the
hairline round it. Glass makes it the brand's pale violet with deep violet words and no line, the look a chat has
always given it.

A step's number, in a list of steps, is drawn from six names: its fill, its ink, its edge, its shadow, its corner
and its face. Flat makes it a squared label, the pane's grey in a hairline with the number in the code face and the
small corner, since flat's only ball is its mark. Glass draws it as its main button at rest, the drawing over the
press's fill, as a circle with the number in the sans face: a purple glass circle. Code review's retro does the same
as glass, so its steps look as they always did.

A shop window's sign, the name a shop hangs over its lit window, is drawn from two names: its plate,
`--web-sign-fill`, and its words, `--web-sign-ink`. Glass, flat and retro make it a plain tag's chip, the tag's
drawing over the third grey, in the words of what holds the window, so a sign there looks like any other label.
After hours paints it as the guesthouse in its street hangs its name, a deep violet plate, `#3a22c4`, with the
palest violet words, `#e2dfff`, in both styles.

Every theme sets four corners beside a card's, by what wears them, and glass, flat and retro give them the same
values: small 6, such as a menu's row, a code word or flat's step number; a block 10, such as a listing of code or a
card of the page turn; a window 18, such as the search window or the agent's panel; and a pill 999, round at its
ends, such as a doc link. A card's own corner is where the themes differ: 22 in glass and flat, 4 in retro. After
hours squares everything off: a card and a window 6, a block and a field 4, a small corner 6 and a pill 999, and a
button takes the small corner, through `--web-press-radius`, where glass, flat and retro keep the pill.

Glass in the light keeps the brand's deep violet, `#3a22c4`, as its purple, where flat in the light keeps the
middle one, `#6b4dff`. Glass's light page is itself a violet wash, and the middle violet on it read at less than
3 to 1, so a page's small topic line, written in the theme's purple, could barely be read. The deep one reads at
about 5.4 to 1 on that page and 9.5 on white.

A big heading reads the same in every theme. Its words are their strongest colour, painted solid as any text is, so
their edges stay crisp. No theme sets a colour for headings of its own.

Both themes give their light look deeper accents than their dark one. The red, amber, blue and green the dark looks
share are pale, and on a white or violet page they all but vanish, so in the light each is a deeper shade of
itself: deep enough for white words on it, as on a demo's button, and to stand out as an icon on the dock. The
purple already had a light value of its own. `LightAccentsTests` holds every accent in both light looks to at least
4.5 to 1 against white.

The words on a piece filled with an accent have a name of their own, `--web-on-accent`, because no one colour reads
on an accent in both looks. In the light an accent is deep, so every theme sets the name to white. In the dark an
accent is pale, and its fill runs into a paler shade still, so glass and flat set the name to near black and After
hours sets it to its deepest violet. A demo's play button, the showroom's pill, the chip of the demo on screen, an
offer's bar, a lit chapter's number and a note's mark all write in it. The button on an offer's bar is filled with
it and written in the brightest words, so it stands out on the bar as the bar's words do. `WordsOnAnAccentTests`
holds the name to at least 4.5 to 1 on each of the five accents and on the shade its fill runs into, paler at
night and deeper by day, in every theme and both looks.

Flat's mark is a flat violet disc with the brand's white l on it, and a hard step of deeper violet under the l. The
l is a drawing, as glass's is, so the letter a site hands the orb gets no ink. As a letter of the site's name each
theme says the ball's share of the name's letters with `--web-wordmark-o`, and the name's orb takes the name's own
size, so that share holds wherever the name stands, header, footer or slide. Flat's is 0.41, about a small letter's
height, since flat's o is the ball alone with no bubble round it. Glass's is 0.62, a ball inside its glass bubble,
and code review's retro and the framework's own default say the same. The framework works out how far the ball
drops from its size, so it stands on the line at any size.

In both themes your own message sits under the same ink as a press, since the framework writes both with one name,
`--web-on-primary`. Their ink is white, so your message is a dark grey in the dark and black in the light. The
bubble runs from the theme's `--bs-success` into its `--web-success-deep`. Glass sets the second a shade deeper, so
the bubble fades a little. Flat sets it to the first, so the bubble is one solid colour.

The chat's windows and its talk take their depth from the theme too. The search window floats by the theme's
floating shadow, and the page behind it is blurred by the veil's blur. The row a chat is typed in floats the same
way and is blurred by the pane's blur. The send throws the press's shadow. A visitor's message and a code block
take the small shadow, `--bs-box-shadow-sm`. So in flat, which sets each of those to none or to its hairline, the
search window and the typing row are set apart by their line, and nothing in a talk throws a shadow. In glass a
message and a code block throw glass's small shadow, a soft violet-dark one in the light and a close black one in
the dark. Code review's retro says none for every one of these names, as flat does, so its chat draws no shadow and
its top bar on a phone has no blur.

While the agent works, a line of words says so, and a band of light runs along it. The band's colour is the
theme's `--web-working-light`. Glass and retro set it to the strongest ink, so the band shows. Flat sets it to the
words' own grey, so the band has nothing to show and the words stand still, while the small ring beside them keeps
turning to say the agent is at work.

After hours is the third theme, and its dark style is night and its light style dusk. At night the page is a deep
violet, almost black (`#07051c`), with pale violet words, and a panel or the menu a step lighter (`#0d0930`). At
dusk the page is a pale lilac (`#f6f5ff`) with deep violet words, and a band, a panel or the menu a step deeper
(`#ebe8ff`). The only colour is Ultraviolet in its five steps, so the lines, the scrollbar, a hover's edge and
your own message are violets too, and only the red, amber, blue and green keep a hue of their own, since each of
them means something. Every corner is small and square, 6 pixels for a card or a window and 4 for a block or a
field. Its mark is flat's violet disc, served from flat's own files.

A card in After hours is a lit window in both styles: a bright fill (`#f4f2ff` at night, white at dusk), no edge,
and a soft violet glow round it. At night that makes a bright card on a dark page, so the card sets the page's text
names again inside itself from the theme's names for a card, as every card in the framework does, and After hours
gives everything in it dark words
(`#110a40`, `#3d3670` and the faint `#55516e`) with a deep violet link. At dusk the card's words are simply the
page's own, since both are dark on light.

A piece inside a card that draws a small ground of its own reads it from the page's ground names, and the card sets
those again too. So at night After hours gives a card light grounds in the violet family: the page's is nearly white
(`#faf9ff`), a panel's and the menu's are the lilac a step and two deeper (`#ebe8ff` and `#e2dfff`), and what is set
into the card, such as a field, is white. A status pill, a well, a chat's bubble or a room then stands light under
the card's dark words. At dusk those grounds are the page's own lilacs, where the dark words already read. A tile's
status writes its words in its own colour over a faint wash of it, and on a white or near white card the page's
green and amber come out too pale. So inside a card, in both styles, what is in place is a deep green (`#146439`) and
what is still open a deep amber (`#704f00`). What is done is written in the card's dark words.

Only a card sets its own words and grounds, so anything else that floats over the page keeps the page's, and at night it
has to stay dark for them to read. The search window, a veil on the showroom's stage and a frosted float such as the
agent's answer are a panel's deep violet at night, and white at dusk. Two small pieces show up both on the page and
inside a card, so they carry their own words instead of the page's. A step's number is a small lit label with dark
words wherever it stands, and at night a code word is a deep violet chip with pale words of its own. The main
button is the brand's violet with white words at night, and the deepest violet, `#3a22c4`, with white words at
dusk.

A button in After hours is a door's sign, the kind a shop hangs at closing time. Its corner is the small one, 6
pixels, through `--web-press-radius`. And it hangs from two thin strings, through `--web-press-hang`. The framework
draws that name as the background of a box 50 pixels wide and 14 high just above every `.btn`, and After hours
fills it with two slanted lines that run from the button's top edge up to a point in the middle, as a sign hangs
from a nail. Each line is a gradient across its half of the box, 1.5 pixels thick with half a pixel of softening on
each side, so the slant draws smooth instead of stepped. Its colour is `currentColor`, so the theme names no colour
for the strings: a filled button's strings take its fill, and an outlined button's take its words' colour, which
inside a lit card at night are the card's dark words. Both styles set the same two values. Only what wears `.btn`
hangs. A picked menu item, the look switch or a chip borrow a button's drawing from the press mixins on classes of
their own, so they keep their own corner and hang nothing.

`AfterHoursInksTests` holds every one of those words to 4.5 to 1 or more on what it stands on, in both styles,
worked out and never rounded up. It checks the page's words on the page, a panel, the menu, the search window, an
inset, the bar, a chip, a veil, a frosted float and a code listing. It checks a card's words on the card and on each
of the four grounds a piece inside the card draws, and a tile's status, in place or still open, over its wash on a
card. It checks a step's
number, a code word, a shop window's sign, the main button, the second button under the pointer and your own message on their fills, both
on the page and inside a card, and a listing's numbers and comments on the code's ground. It also checks the purple
of a topic line on the page, and the picked row of a menu over the tint of the brand's colour it is laid on. That
last one needs a colour laid over another, so the shared `Contrast` can also blend a see-through colour over a
ground, the way a browser does.

### 4. Drawings, handed over as values

A glass piece is a drawing laid over what is behind it, seen sharp. The framework names one drawing for each part and state,
34 of them, `--web-art-pane-rest`, `--web-art-press-hover`, `--web-art-toggle-on` and the rest, each `none` as its
own value, since the framework draws no glass. Glass sets each to the address of its drawing. Flat sets every one
to `none` but three, its mark and the bar's ball, which carry the brand's l on a disc the size of glass's ball, since flat has no bubble round it, and the name's o, the disc alone. A browser keeps a drawing for an hour by its address, so flat's addresses carry a version, `?v=3`, which goes up whenever one of its drawings changes. Glass's drawings and its silk carry theirs the same way, `?v=1`, and so does After hours' sky. So a theme still hands over only values,
and no component names a theme.

One of the drawings is the ring round a button or a switch the keyboard is on. A theme that draws it shows no
other ring. A theme that doesn't still has to show where the keyboard is, so the framework has a plain ring for
it, an outline in the brand's colour, and a name for how thick it is, `--web-plain-ring-width`. The way a theme
names its drawings sets that name too. Glass names every drawing, the ring's among them, and so sets 0. Flat and
After hours name only their mark's, and so set two pixels: a button there shows the plain ring.

The drawings are SVGs with no size of their own: their shapes are written against their own edges, so the browser
draws one fresh at whatever size the piece is. They are in `wwwroot/glass/dark/` and `wwwroot/glass/light/`, one
file each, named for the part and the state. The project is built as a Razor class library, though it holds no
component, so a site that references it serves them at `_content/LouisAgent.Web.Themes/`. The list of drawings
is written once, in `Styles/_theme-art.scss`, and each theme's sheet sets every one of them from it. A drawing's
address is written from the site's root, so it starts `/_content/`. It can't be written from the site's `css/`
folder: a drawing is a value, and Chrome reads a value's address from the sheet of the rule that uses it. A
component's rules are in its library's own sheet, which is served under `_content/`, so from there an address
that starts `../_content/` leads to `_content/_content/` and finds nothing.

### 5. Held to the framework's names

The project's own build compiles `Styles/app.scss` to `obj/css/app.css`, through the same Sass compiler the sites
use, outside what the project serves. That sheet forwards the framework's colours and surfaces, then every theme's sheets, so the
compiled file holds the framework's names and each theme's blocks. No site loads it. It is there so the tests can
ask the framework's `ThemeSheet` which names a theme's block for one style leaves unset, against the names the
framework really sets.

## Structure

| Path | What's in it |
|---|---|
| `Glass/GlassTheme.cs` | The glass theme, its area's name, and `Glass()`, the extension a site names |
| `Flat/FlatTheme.cs` | The flat theme, its area's name, and `Flat()` |
| `AfterHours/AfterHoursTheme.cs` | The After hours theme, its area's name, and `AfterHours()` |
| `Styles/theme-after-hours/_dark.scss`, `_light.scss` | After hours at night and at dusk: a deep violet page with pale words, or a pale lilac one with deep violet words, and in both a card that is a bright lit window with dark words, no edge and a violet glow. A button is a sign with the small corner, hung from two strings. Its mark is flat's disc, served from flat's files, and the page behind is its sky |
| `Styles/theme-after-hours/_lit-card.scss` | The lit card's own values at night: the dark words on it and the light grounds a piece inside it draws, one mixin the night block includes |
| `Styles/theme-glass/_dark.scss`, `_light.scss` | Glass's values in the dark style and in the light |
| `Styles/theme-flat/_dark.scss`, `_light.scss` | Flat's values in the dark style and in the light |
| `Styles/_theme-art.scss` | The list of drawings, written once, and the three ways a theme names them: each to its drawing, each to none, or none but the mark's; each way also says how thick the plain focus ring is |
| `Styles/_theme-card.scss` | A card that is the page's own: the theme's names for a card's words and grounds, each set to the page's, which glass, flat and retro include |
| `wwwroot/glass/dark/`, `wwwroot/glass/light/` | Glass's drawings, one SVG for each part and state, and the page behind, `silk.webp`, served at `_content/LouisAgent.Web.Themes/` |
| `wwwroot/after-hours/dark/`, `wwwroot/after-hours/light/` | After hours' page behind, `sky.svg`: stars and a crescent moon at night, a pale sky and a white moon at dusk |
| `wwwroot/flat/dark/`, `wwwroot/flat/light/` | Flat's three drawings: the mark and the bar's ball, each a disc with the brand's stepped l, and the name's o |
| `Styles/app.scss`, `sasscompiler.json` | The sheet the build compiles for the tests, the framework's names and every theme's sheets, and the compiler's settings (`obj/css/`, not served) |

## Configuration

There's nothing to set. A site references the project, or the package from outside this repository, and names the
themes it offers among its areas.

## Extending it

A new theme is a new folder: a class like `GlassTheme`, with its own id, name and area, and a sheet of values for
each style. The project holds values only. A change to how a component looks is made in the component, reading the
framework's names, never here. A name a theme should set is added in the framework first, in its settings, and then
given a value in every theme, for each style.

What a theme has to set today is listed in `SurfaceNamesTests`, and the steps to add one, with what to copy for a
button's corner and hang, a card's words and grounds, the page's picture and the contrast test, are in
[Add a theme](../../../demos/louis-agent/docs/guides/change-the-web-app.md#add-a-theme). A theme whose card sits on
the page as a panel does, as glass, flat and retro do, includes the shared `page-own()` mixin of
`Styles/_theme-card.scss` for the card's words and grounds. It is one mixin of values, as `theme-art`'s are, so a
name a card gains is added once and every page-like theme has it. A theme with a lit card, as After hours has at
night, writes the names itself: After hours keeps them in a mixin of its own, `own()` in
`Styles/theme-after-hours/_lit-card.scss`, which its night block includes. At dusk After hours includes
`page-own()` too and sets again only what differs: a deeper green and amber for a status, and a plain tag and a
word with no rule of its own in the card's own words.

Among a card's names are a few that are easy to miss. `--web-pane-tag-ink` is the words of a plain tag inside a card.
A plain tag writes in `--web-tag-ink`, which every theme here sets to `currentColor`, the words of what holds the tag,
and After hours gives the card's name a soft dark violet, `#3d3670`, at night, since the tag's chip is light there.
`--web-pane-words` is the colour of a word placed straight in a card with no rule of its own, the same soft dark
violet at night in After hours. A piece's own colour beats it, but a colour handed down from what holds the card does
not, so a holder with words of its own, such as a demo's mocked site, sets the name itself.

A card can also be given a glass colour, white or grey, and a share of it, as the home page's window takes 40% grey.
The theme gives the two colours, `--web-glass-white` and `--web-glass-grey`, and the least share a card shows,
`--web-glass-least`. Glass, flat and retro say 0%, so a card shows exactly the share it asks for. At night After hours
says 100% and makes its two colours the lit card's own pale fills, `#faf9ff` and `#ebe8ff`, because its card words
are dark: a see-through card over the deep violet page would put them dark on dark. So at night a tinted card is a
lit window like every other card, and `AfterHoursInksTests` holds each card word on both colours at the least share. And the status colours and three grounds have a number form, such
as `--web-pane-panel-fill-rgb`, which a see-through colour reads. After hours writes those with the colours tool's
`both()`, so the two forms come from one value.

*Decided in:* [ADR 0124](../adr/0124-a-sites-look-is-a-theme-and-a-style.md).

## Tests

The tests are in `src/tests/web/LouisAgent.Web.Themes.Tests`, on NUnit, a folder per theme as the project has.
`GlassThemeTests`, `FlatThemeTests` and `AfterHoursThemeTests` name each theme on a site's areas and check that they list it by its id and
its name, once, even when it is named twice, and that glass named before flat comes first, and After hours after both. `AfterHoursSheetTests` holds each of its sheets to be one block that sets every name the framework does, and at night a card to be bright with dark words and the mark to be flat's files. `AfterHoursInksTests` measures every word After hours writes on what it stands on, in both styles, as section 3 tells. `AfterHoursSkyTests` holds its page behind, in each style, to be its sky, laid over the whole screen, there on disk, with its version in its address. `AfterHoursSignTests` holds a button, in each style, to have the small corner and to hang from the two strings. `GlassSheetTests` and
`FlatSheetTests` read the compiled `app.css`, through `CompiledThemes`, and ask `ThemeSheet` which of the
framework's names their theme leaves unset, in each style; the answer must be none. `ThemesArtTests` reads the
values: each of glass's drawing names is its drawing's address, and the file is there, and each of flat's is none
but its mark's three, which are there too. `FlatFollowsItsDesignTests` holds flat to its design: the mark, no lights
and no glow, the solid headline, the smaller o, the pane's line that only changes colour under the pointer, the
presses' hovers, the icon's plate, in the dark every line the firmer grey, your message one solid colour, and the
working line plain words, and a tray no card. `FlatInksTests` measures flat's
three inks against the page, a pane and a dialog, the two firmer inks on the menu too, and a listing's comment against its grey, at 4.5 to 1
or more, and the theme's purple on the page in every theme and style; the sum is the W3C's, in the web tests'
shared `Contrast`. `GlassValuesTests` holds glass to its design page in the same way: a pane and a
button their drawing alone, nothing blurred, the silk behind, the header's band, and a tray a card's glass. `GlassMarkDrawingTests` holds
the mark's drifting lights inside its blur, so none is cut. `LightAccentsTests` holds the light accents' contrast,
`WordsOnAnAccentTests` the words on a piece filled with one, and `PicturesWearTheThemesTests` holds the theme
names a picture on a page wears equal to the ids the themes give themselves, and a picture on a flat page drawing
flat's own line. `ThePlainRingTests` holds that each theme, in each style, either draws its own focus ring and
sets the plain one to 0, or draws none and sets it to two pixels, that only glass draws its own, and that where
the plain ring shows, the brand's colour stands 3 to 1 or more apart from the page.

## Limits

The gauge and the dial have no drawing here: they show a number, which a drawing held as a value can't be given.

After hours has limits of its own, listed with the
[known limitations](../work-log.md#known-limitations) of December 2026: a diagram drawn into a page keeps its own palette, a few
pieces no theme reaches, and a phone shows no moon.

## Related docs

[LouisAgent.Web](LouisAgent.Web.md) · [ADR 0124](../adr/0124-a-sites-look-is-a-theme-and-a-style.md)

---
[Projects](README.md) · [Docs index](../README.md)
