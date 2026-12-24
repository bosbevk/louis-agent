---
name: check-a-page
description: Looks at what a visitor sees, at exactly 1920 by 1080 and 390 wide, before a change is shown or pushed. Use when a page, a component, a style or a print layout changed, when Louis asks how something looks, after a deploy of such a change, or when a change must be proven to leave a page exactly as it was. Holds how to run a site locally, the three ways to look (Louis's Chrome, headless Chrome at an exact size, a real print), and the look at the live page.
---

# Check a page

A test can pass on a page that looks wrong, so a change a visitor sees is looked at. Five stops come first.

1. **Look before you show the step, and before you ask for the push.** Louis, 2026-11-08: "can't you test it
   locally first, in the browser". The deploy is never the check.
2. **Restart the local site after a build.** An old run still answers 200 and still sends a page. But a fresh
   browser can show Blazor's error bar on it, and a print of it came out as one page where there are four.
3. **Never load the site inside one of its own pages in Louis's Chrome.** Chrome crashed twice during such checks,
   and a crash takes his whole browser down while he works in it.
4. **No real key and no real mail on a local run.** A Development run reads your user secrets, so start it with
   `Packs__Leads__ApiKey=not-a-real-key` and a made-up `Api__Admin__Key`, which win over them (ADR 0139). A lead
   sent then fails at the mail service, so only its failure is seen; say so. Never type a real key into a page.
5. **Say what you did not look at.** A size, a page or a browser that was not checked is named when the step is
   shown. It is Louis's to look at.

## Run it locally

| Site | Command | Address |
|---|---|---|
| louis-agent.dev | `dotnet run --project src/site/LouisAgent.SiteApi --launch-profile site` | `http://127.0.0.1:5083` |
| The framework's own site | `dotnet run --project src/site/LouisAgent.SiteFrameworkApi --launch-profile site-framework` | `http://127.0.0.1:5085` |
| Code review | `dotnet run --project demos/louis-agent/hosts/LouisAgent.CodingApi --launch-profile api` | `http://127.0.0.1:5081` |
| The starter | `dotnet run --project demos/starter/hosts/LouisAgent.Starter.Api --launch-profile starter` | `http://127.0.0.1:5101` |

Start it in the background, with stop 4's two settings before the command, and wait for its `Now listening` line.
With Docker paused, or to see words arrive one by one, [tests.md](tests.md#a-release-build-without-docker) says how.

## What to look for

- **At 390 px wide**: no sideways scroll, and the menu wrapped.
- **At 1920 by 1080**: every page and every section. Louis, 2026-11-09: "the agent should page through each step
  remember that when checking 1080p". A section that pages sideways is gone through page by page, 1 of 3, 2 of 3,
  3 of 3, and not only its first.
- **A section further down, at its own address.** A picture is the first screen of an address, in headless
  Chrome and in Playwright alike, and every section has its own address, so each is shot at its own.
- **The whole page, after one section changed.** Go through it top to bottom once more and ask whether the
  changed section still belongs: its sizes, its gaps and its shapes answer the sections round it. A builder
  that works a section at a time skips this look (Lakenan, in `/design-a-graphic`'s references).
- **Nothing cut off, and nothing on top of something else.**
- For changed layout or controls, check [reflow](https://www.w3.org/WAI/WCAG22/Understanding/reflow.html) at 320 CSS pixels.
  Tab both ways past sticky bars. Record width, control and [hidden focus](https://www.w3.org/WAI/WCAG22/Understanding/focus-not-obscured-minimum.html) or mark untested.
- **No error in the browser's console.**
- **A new page, or a changed title, description or address**: what a search engine reads is checked on the
  HTML the site serves, by `/get-a-page-found`'s *The checks on a served page*.
- **In dark, a colour that looks made for a light page.** No page sets `data-bs-theme`, so a Bootstrap value the
  theme doesn't set stays Bootstrap's light one, as a code word's pink did. Measure it.

## Three ways to look, and one in a cloud session

### Louis's Chrome, for clicking through

The browser tools drive his Chrome. Use it to click, to page through a section and to run the guide. Open a new
tab, and leave his tabs alone.

Its window does not change size while it is maximised. So it is not a check at an exact size: say which size it
was looked at.

The guide's 1920 by 1080 walkthrough covers every page of a paged section. Get approval for the model call first.
Report its cost or say the walkthrough was skipped.

### Headless Chrome, for an exact size

A second Chrome with no window, which touches nobody's browser. It takes a picture of the first screen of an
address.

The site is shown inside a frame of exactly the size wanted, held by `frame.html` beside this file. The frame is
what makes the size exact, so the same line serves the desktop and the phone.

```bash
CH="/c/Program Files/Google/Chrome/Application/chrome.exe"
OUT="<a folder in the scratchpad>"
python -m http.server 5098 --bind 127.0.0.1 --directory .claude/skills/check-a-page    # in the background

# Desktop: the page at exactly 1920 by 1080.
"$CH" --headless=new --disable-gpu --user-data-dir="$OUT/profile" --window-size=2000,1200 \
  --virtual-time-budget=25000 --screenshot="$OUT/desktop.png" \
  "http://127.0.0.1:5098/frame.html?w=1920&h=1080&u=http://127.0.0.1:5083/demos"

# Phone: the page at exactly 390 wide.
"$CH" --headless=new --disable-gpu --user-data-dir="$OUT/profile" --window-size=600,1000 \
  --virtual-time-budget=25000 --screenshot="$OUT/phone.png" \
  "http://127.0.0.1:5098/frame.html?w=390&h=844&u=http://127.0.0.1:5083/demos"
```

Then read each picture. The site is its top left corner, on grey.

- **Start a check with a new `$OUT/profile`, and keep it for that check.** One kept from before a build serves
  the old stylesheet, so delete it first.
- **Run a line once to warm the profile, and take the picture on the second run.** A cold run can catch the
  site on its loading screen, `BOOTING LOUIS AGENT`. Three of twelve cold runs did, and none of seven warm
  ones.
- **Look at every picture.** One that shows the loading screen is taken again.
- **The window is only asked to be larger than the frame.** A window's size is not the page's size. Asked for 390
  wide, this Chrome lays a page out at 500. Asked for 1920 by 1080, it lays it out at 1904 by 985. The picture is
  the window's size either way, so it hides the difference.
- **The frame's scrollbar is inside the frame**, so the page gets a little less than the width asked for, as it
  does in a desktop browser's window.
- **`frame.html` works only over http.** Opened as a file, or written into the address, the site inside it never
  gets past its loading screen.

### In a cloud session, Playwright

A cloud container has no Louis's Chrome and no Windows Chrome, but Playwright and its Chromium are installed:
`require('playwright')` works from any folder and `chromium.launch()` needs no options. Open a page with
`viewport: { width: 1920, height: 1080 }` or `{ width: 390, height: 844 }`, which is the page's own size, so no
frame is needed. Check `document.documentElement.scrollWidth` against the width for a sideways scroll, and read
each picture. Start the site with made-up keys before the run command, the two of stop 4 among them, as
`Llm__Profiles__anthropic__ApiKey=not-used-for-a-page-look Api__ApiKey=local-look-only Api__Auth=off
Packs__Leads__ApiKey=not-a-real-key Api__Admin__Key=local-look-only`. The guide then can't answer, so a look at the
guide's own answers waits for Louis's Chrome.

A container reaches only the hosts its network allows, and that changes what a page shows.

- **Bootstrap may not arrive.** A site's `index.html` asks `cdn.jsdelivr.net` for it. When that host is refused,
  the page draws with no grid and no menu sheet. That is the container's, not a broken layout. Fetch the version
  `index.html` names once, as `npm pack bootstrap@5.3.3`, unpack it in the scratchpad, and hand it to the page:

  ```js
  await page.route('**/cdn.jsdelivr.net/**', r => r.fulfill(r.request().url().endsWith('.css')
    ? { path: dist + 'css/bootstrap.min.css', contentType: 'text/css' }
    : { path: dist + 'js/bootstrap.bundle.min.js', contentType: 'application/javascript' }));
  ```

- **Light or dark is the browser's memory.** Set it before the page loads, as
  `context.addInitScript(() => localStorage.setItem('site.style', 'dark'))`.
- **Wait for the loading screen to leave**, as `page.waitForSelector('.loading', { state: 'detached' })`, before
  a picture or a measure.
- **.NET may be missing.** `apt-get update && apt-get install -y dotnet-sdk-11.0`, then build the one host
  project the table names.
- **The live site may be refused too.** Then the look after a deploy is made in a browser on Louis's computer,
  where the session has one. Where it has none, say so: the look is Louis's.

### Prove nothing changed

A change that should leave every page as it was, such as a new name a theme sets to today's value, is proven by
pictures, not judged by eye. `shoot.js` and `compare.js`, beside this file, do it with Playwright.

1. On the code before the change, take the pictures twice, into two folders:
   `BASE=http://127.0.0.1:5083 PAGES=/,/contact THEMES=glass,flat node shoot.js before` and again into
   `before-again`. Name every page the change could reach, a demo and its inner pages among them.
2. Make the change, build, restart the site (stop 2), and take them once more, into `after`.
3. `node compare.js before after before-again`. For each picture it counts the pixels that differ, the pixels
   left once what differs between the two "before" sets is taken out, and the elements whose colours differ as
   the browser works them out.

How to read it:

- **Flat holds still.** Two sets of one build give 0 pixels, so any pixel that differs is the change.
- **Glass moves by itself.** Its lens and lights differ by hundreds to thousands of pixels between two sets of
  one build, and not the same pixels twice. So in glass the colours decide: 0 elements differ. A pixel count no
  higher than the two "before" sets show against each other is the page's own motion.
- **A colour that differs names its element.** Read which rule gave it before deciding it is noise. A piece on a
  timer, such as the orb's states, shows as a few elements that come and go between runs of one build.
- **A page behind a click** is not reached by an address. Open it in a script of the step's own and say so.

The proof's numbers go in the step's explanation: which pages, which themes, and each count.

### Headless Chrome, for print

A page that is printed, or saved as a PDF, is checked by a real print.

```bash
"$CH" --headless=new --disable-gpu --user-data-dir="$OUT/profile" --virtual-time-budget=25000 \
  --print-to-pdf="$OUT/page.pdf" http://127.0.0.1:5083/cv
```

Start with a new `$OUT/profile` here too. Then read the PDF: count its pages and its links, and look at each
page. A print that is one page where more were expected was made before the app had drawn: restart the site
if it has been built since it started, and print again.

The live site can't be printed this way. Over a real network headless Chrome prints before the app has started.
A print of the live page is Louis's, from his own print dialog, and so is scanning a QR code with a phone.

## After a deploy

`gh run list --workflow deploy-sites.yml --limit 1` shows the deploy that followed the merge, which releases both
sites. When it has succeeded, open the changed page on the site it belongs to, `https://louis-agent.dev` or
`https://framework.louis-agent.dev`, in a new tab of Louis's Chrome and look at it.

## An example

FX204, checked in a cloud session. The site ran against a small fake model that streamed at a person's pace, with
made-up keys. Playwright opened `/free-websites` at 1920 by 1080 and at 390 by 844 and played five talks: a
nonsense entry, a good entry through to its card, a greeting before the form, an error halfway through an answer,
and a plain hello. Each run counted the console's errors and looked for Blazor's error bar, and every picture was
read. What was not looked at was said: the guide's real answers, since no real model ran.

## References

- [ADR 0107: every section has an address](../../../src/docs/adr/0107-every-section-has-an-address.md), why a
  section further down is shot at its own address
- `frame.html`, beside this file, for an exact size in headless Chrome
- `shoot.js` and `compare.js`, beside this file, for *Prove nothing changed*
- Playwright's own docs, for the cloud session: https://playwright.dev/docs/screenshots
