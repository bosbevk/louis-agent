# The louis-agent brand

> **Reference.** What the mark is, how the name is written with it, which colours and type go with it, and where
> each file is used, so the site, the docs and anything we hand out agree.

![The louis-agent brand: the mark and the name, what the site shows, the files, then colour, type and voice](diagrams/brand.svg)

## The mark: the ball with the l

<img src="mark.svg" width="96" alt="The louis-agent mark: a violet disc with a white l" />

The mark is a ball with a small l in it, the l of louis, drawn as the Geist typeface draws it at weight 650, with the
little curve at its foot. On the site it is the agent: the same mark sits in the agent's bar, breathing while it
waits, and it follows the look the visitor picked. In glass it is a glass bubble with the l in it, or a violet ball
inside clear glass. In flat, and everywhere the mark is small or printed, it is a flat disc in the brand's violet
with a white l. That flat disc is the one in this folder, and the one in the browser's tab and on a phone's home
screen. The card a link shows when it is shared carries no ball: its name's o is the plain violet dot, as the
next part says.

There is a one-ink version for paper and for anything that can only print one colour: a black disc with a white l.

In a terminal the mark is drawn in blocks, ten cells wide and five rows high: the violet disc with the white l. Where
the terminal shows no 24-bit colour it is in one ink, the terminal's own text colour with the l left empty and without
its foot. So on a dark terminal it is a light disc with a dark l. Beside it, it keeps five cells clear.

## The name, with the mark as its o

The name is `louis-agent`, always lowercase and always with its hyphen. Where there is room, it is written in
Geist at weight 650, set tight, with the mark standing in for its o: `l`, the ball, then `uis-agent`. The ball
sits on the line, like a letter, and it has one size wherever the name stands, in the header, the footer or a
slide: a share of the name's own letters that each look says. In flat and in After hours the o is a plain violet
dot with no l in it, 0.41 of the letters, about the height of a small letter. Glass's and retro's ball is 0.62 and
shows its l. The site's header draws it that way with the framework's `Wordmark`, which takes the letters before the
mark and after it, and tells a screen reader the whole name once. The name under every picture in the docs is one
line of Geist, its ball Geist's own bullet at 0.41 of the letters, the same share as flat's, sitting on the line.
The share card's name has the plain dot too, at a small letter's size.

The mark on its own stands where the agent is. On the framework's site it opens the Overview, 64 pixels across
on a desktop and 48 on a phone. Orbi wears it too: 20 across on its button in the header, 22 in its panel's head,
and 28 on the button that opens it on a phone. Each of them stands still, with none of the rings the agent's orb
wears while it works.

Give the name or the mark clear space of half the mark's height on every side. The mark on its own is never smaller
than 16 pixels. Don't recolour the disc, tilt or stretch it, or set the name in another font ("Louis Agent").

On a page, the mark never stands beside the name as well as inside it. A post's picture and a video are the exception.
There the disc stands to the left of the name, twice its height, because a phone shows the picture small and the disc
is what people see first. In a video the disc may also roll and squash as a ball does, and it always comes to rest
round and upright.

## In a video

Every video of ours opens with the intro and closes with the outro. Each takes five seconds, and both have their own
sounds, made for them, so no one else holds a right to them.

In the intro the disc drops in, bounces and turns out to be an eye. It looks left and right and blinks, and the blink
becomes the l. It rolls to its place, and the name pops up without its o. Then a small ball jumps out and pushes itself
in between the letters. At the end that ball grows until the whole picture is the brand's violet, and the video starts
from there.

The outro starts on the same violet, which shrinks back into the o. The address, louis-agent.dev, comes up under the
name. The disc opens its eye, looks at the address, winks and is the l again.

So a video goes between the two, with nothing else needed at either end.

| Shape | Size | Files | Where it goes |
|---|---|---|---|
| Wide | 1920 by 1080 | [intro-wide.mp4](video/intro-wide.mp4), [outro-wide.mp4](video/outro-wide.mp4) | YouTube, a website, a screen |
| Tall | 1080 by 1920 | [intro-tall.mp4](video/intro-tall.mp4), [outro-tall.mp4](video/outro-tall.mp4) | Reels and stories |
| Square | 1080 by 1080 | [intro-square.mp4](video/intro-square.mp4), [outro-square.mp4](video/outro-square.mp4) | A post on Facebook |

All six are H.264 at 60 frames a second, with AAC sound.

## What the site shows

louis-agent.dev opens on After hours, a small-town street after closing time. Every shop wears a CLOSED sign but one,
the guesthouse, whose window is lit, with its name on a violet sign above it. The site's guide answers in that window,
and that is the whole story the brand tells in one picture: the doors close at five, the website doesn't. The street
is drawn in three lights, all in the one purple. At night the sky is near black with a moon and stars, and that is
After hours' dark style. At dusk the sky turns pale, and that is its light style. The morning picture, further down the
landing, is the same street by day, when the request is waiting for the owner.

A first visit takes the look from the visitor's own clock: night from five in the afternoon until eight in the
morning, dusk the rest of the day. A visitor can still pick glass or flat, light or dark, on the look switch, and
their pick always wins. The pictures are the site's own files, `street-night.svg`, `street-dusk.svg` and
`street-morning.svg` in `wwwroot/images/landing/`, and the share card is drawn from the first two, so the card's
street and the page's can't drift apart. The card's opening line, its sign and its lit window are the card
template's own copies, so the card is drawn again when the landing's opening line changes.

## The files

| File | What it is | Where it goes |
|---|---|---|
| [mark.svg](mark.svg) | The flat violet disc `#6b4dff` with the white l, on a 120 by 120 grid | The README, the docs, anything on screen |
| [mark-light.svg](mark-light.svg) | The one-ink mark: a black disc with a white l | Print, and anything that can only take one colour |
| [nuget-icon.png](nuget-icon.png) | 128 by 128, the disc on a clear ground | The NuGet packages' `PackageIcon`, when they ship (F74) |
| [avatar.png](avatar.png) | 512 by 512, the disc on a violet square, so a round crop shows it whole | The GitHub avatar, any square profile picture |
| [social-card.png](social-card.png) | 2400 by 1260, drawn at twice its 1200 by 630 points, the size a link preview asks for: the street at night with the guesthouse's lit window, the name with the plain dot as its o, the landing's opening line "Your doors close at five. Your website doesn't." and the site's address | The site's `og:image`, link previews |
| [social-card-light.png](social-card-light.png), [social-card-dark.png](social-card-dark.png) | The same card on the street at dusk, with dark words, and at night, with white ones | To choose between; the dark one is the site's |

The framework's site keeps its own copies, since a site references no docs folder: `wwwroot/favicon.svg` and
`wwwroot/brand/mark.svg` are `mark.svg`, `apple-touch-icon.png` is the disc at 180 by 180 on violet with no
transparency, as Apple asks, `icon-192.png` the disc at 192 by 192, and `social-card.png` the card.

The SVGs are drawn by hand: a circle of radius 60 at the middle of a 120 by 120 grid, and the l as Geist's own outline
at weight 650, moved with `translate(44 92) scale(.09 -.09)` to the middle of the disc. The PNGs are drawn from
`mark.svg` by headless Chromium, the browser Playwright drives: the SVG laid at the size wanted on a page of that
size, over the ground each row of the table names, and the page photographed.

The social card is drawn by the repo's own tool, `film-export`, with `social-card`. It reads the site's street
picture, at night for the dark card and at dusk for the light one, and lays it into the card's page, a template beside
the tool (`Cards/social-card.html`) with Geist and Geist Mono loaded as the site loads them. Then it photographs the
card at twice its size, and writes it to the site's web root and to this folder. It starts no site, so it needs only
a browser. Every word on the card passes WCAG's 4.5 to 1: on the dark card the line is 16.6 to 1 on the sky's
lightest part and the address 10.0 to 1, and on the light one the line is 11.8 to 1 and the address 9.6 to 1. Each
card is under 400 KB. The guide to changing the site says how to run it.

framework.louis-agent.dev has cards of its own, kept with that site rather than here, in
`src/site/LouisAgent.SiteFramework/wwwroot/`: `social-card.png`, the name large with "The AI bootstrap for .NET" under
it, and `social-cards/`, one card a page. They are flat and light, as that site opens, and their name is photographed
from that site's header, so its o is flat's violet dot. The same tool draws them, with `framework-cards`.

## Colour

The brand's colour is one purple, Ultraviolet, in five steps from light to dark. The middle one, `#6b4dff`, is the
disc and the main button. The framework's three themes, glass, flat and After hours, set the five as its violet
names, `--web-violet-0` to `--web-violet-4`.

| Step | Hex | Used for |
|---|---|---|
| 0 | `#e2dfff` | The lightest touch: a glint, a soft ring |
| 1 | `#9282ff` | Hover on the main button; the purple on a dark page |
| 2 | `#6b4dff` | The mark's disc, the main button, what is the brand's to press |
| 3 | `#3a22c4` | Pressed, the deep side of the ball, and the purple on glass's light page |
| 4 | `#110a40` | The darkest: shade inside the ball |

Everything else is the page's own: black or near black with white words in the dark, a pale page with black
words in the light. There is no rainbow. A gradient stays within the one purple, white into it or the purple into a
lighter step of itself. In a diagram a colour says what a box is: six tones mark six kinds of part, so they stay on
every page, flat ones too, where the fades and the glows go and only the tones' solid colours are left.

## Type

Geist, at 400 to 700, is for the words people read: headings at 600 and above, set tight, and body text at 400.
Geist Mono, at 400 and 600, is for numbers, code, the address and the small uppercase labels above headings. It is
never used for body text.

A docs page has three ranks of heading, so a reader tells the page's top from a section and a section from a part:
74, 40 and 28 on a desktop, and 40, 32 and 24 on a phone, three of Geist's own heading steps. A page of slides keeps
one size for its headings, up to 74.

## Corners

A card's corner is the theme's own, 22 in the framework's two themes. Everything else takes one of four corners,
by what it is: small, 6, for a menu's row, a word of code or a label; a block, 10, for a listing of code; a window,
18, for what opens over the page, such as the search or the agent's panel; and a pill, round at its ends, for a link
or a small button.

## Voice

The slogan is "The website that answers." It stands under the name in the header and in the footer, and it speaks
to a business owner. The landing and the share card open with the line that tells the story, "Your doors close at
five. Your website doesn't." Say things like "Every number here comes from the ledger or an eval run" and "Build
agents, not infrastructure."
Use plain words, explain a term the first time, and only talk about what works today. Stay away from
"revolutionary", "magical" and "next-gen", from any number nobody measured, and from robots, brains and sparkles.

---
[Docs index](../README.md) · Related: [the themes' design doc](../projects/LouisAgent.Web.Themes.md)
