# Change the framework's web

> **How-to.** Change `src/web/LouisAgent.Web`, the Razor class library every site is built on: decide what belongs
> here, change the chat's frame or the account pages, add a style or a script, add an API call, follow a new event in
> the stream, add a component, keep the web fit for a website and an app, raise a carried library, and test it.
> **Elsewhere:** how it works in [LouisAgent.Web](../projects/LouisAgent.Web.md);
> the apps in [Change the code-review web app](../../../demos/louis-agent/docs/guides/change-the-web-app.md) and
> [Change the Puls web app](https://github.com/bosbevk/puls/blob/main/docs/guides/change-the-puls-app.md), in Puls's own repository.

![The framework's web at a glance: LouisAgent.Web holds the API client, the chat and a turn's life, the components, the text rules and the styles, and every site fills it with its own words and data](diagrams/change-the-web.svg)

This library is what makes a site on the framework work the same everywhere. It holds the API client (`Api/`), the
chat as data and a turn's life (`Chats/`), the components, from the chat's frame to a site's bands (`Components/`),
safe markdown and the chat's words (`Text/`), usage and currency (`Usage/`), what the browser keeps (`Storage/`), and
the shared Sass (`Styles/web/`). A site keeps only its own pages, words, brand and data.

## Does it belong here?

Ask whether it would be the same on every site. If it would, it belongs here, even if only one site uses it today.
What differs comes in from the site, as a parameter, a slot or an area the site names, and the framework never names a
site.

*Decided in:* [ADR 0084](../adr/0084-every-site-is-built-on-the-frameworks-web.md),
[ADR 0125](../adr/0125-a-site-is-configured-framework-components.md).

## Change the chat's frame

The frame is `Components/Chat/Shell/ChatShell.razor`, and each part of it is a component in the folder of its
concern. Something every site should get is a change here. Something that differs per site is a slot or a parameter
on `ChatShell`, which the site fills, and never a check of which site this is. A new word goes in `ChatText`, in
English. State the frame keeps goes in a small plain class in `Shell/`, with its own test.

One trap: a site's page redraws for its own reasons, and that sets the frame's parameters again. So
`OnParametersSet` there can't assume the address changed.

## Change the account pages

The sign-in, registration, confirmation, reset and profile pages belong to the account library,
`src/web/LouisAgent.Web.Accounts` ([its doc](../projects/LouisAgent.Web.Accounts.md)), and they're the same on every
site that has accounts. So are the two pages about which home or company somebody uses, `/choose` and `/no-access`
([what people see there](spawn-a-site.md#when-somebody-belongs-to-more-than-one)).

A site opts in by naming the area, `.Accounts(typeof(AccountLayout))`, among its areas, beside a project reference and
two `@using` lines in `_Imports.razor` (`LouisAgent.Web.Accounts` and `LouisAgent.Web.Accounts.Components`). That one
call registers the services, brings the pages to the site's router, and names the layout they draw inside. The pages'
styles travel in the site's bundle, and the passkeys script is a module the components import themselves, so neither
`app.scss` nor `index.html` lists anything for them. The starter has all of it.

After that, a site changes three things only. Its words are a copy of `AccountText`, registered in its `Program.cs`
before `AddSiteAreas`, as Puls registers `PulsAccountText.Afrikaans`. Its frame is a small `AccountLayout` on
`AccountShell` with its brand in the slot. And whether it has accounts at all is the API's `Accounts:SqlUrl`, not the
site's: without it, every account call is a quiet no. With it, the API also needs a product
([Spawn a site](spawn-a-site.md#name-your-product-when-accounts-are-on)).

A new field or section goes in the library: a component under `Components/` with its bUnit test in
`LouisAgent.Web.Accounts.Tests`, its call in `Client/AccountApi`, and its words in `Text/AccountText`. The chat learns
about accounts only through `IAccountMenu` in the framework's web. The server side is `LouisAgent.Accounts`
([its doc](../projects/LouisAgent.Accounts.md)).

## Change the styles or scripts

Where a rule goes depends on who draws what it styles. A rule one component draws goes beside it, in `X.razor.scss`
next to `X.razor`, and the build compiles it scoped and bundles it, so nothing is listed anywhere. A rule several
components draw goes in their nearest common ancestor's file, under `::deep`. A rule every page shares, one a site's
own pages draw too, or one a theme overrides, goes in a partial under `Styles/web/`. Colours come from variables only,
which `FrameworkStylesTests` holds, and a component reads the theme's names and never names a
theme. What repeats becomes one piece under `Styles/web/tools/` ([the rules](../../../.claude/rules/css.md)).

A component that needs the browser gets an ES module beside it, `X.razor.js`, with `export function`s and no global.
What several components share is a module under `wwwroot/js/`, its path named once in `Scripts/FrameworkScripts`. The
component holds a `JsModule` on that path, calls its functions, and lets it go in `DisposeAsync`. A button calls a
method with `@onclick`, never a global inline. A test plans the module with bUnit's `SetupModule` and sees the calls.

`FrameworkModulesTests` holds all of that: every module a class names is on disk, every function it invokes is
exported there, nothing but `first-paint.js` writes to `window`, and of ours a site's `index.html` lists only
`first-paint.js` and the scripts carried from other projects under `wwwroot/lib/`. A script holds no words for the
person. It names the problem, and `ChatText` says it.

*Decided in:* [ADR 0093](../adr/0093-a-script-is-a-module-beside-its-component.md),
[ADR 0094](../adr/0094-a-components-styles-sit-beside-it.md),
[ADR 0124](../adr/0124-a-sites-look-is-a-theme-and-a-style.md).

## Add an API call

`Api/AgentApi.cs` is the only code that calls the API. A call every site makes is a method there, built on
`GetAsync<T>`, `PostAsync` or, for a turn's events, `StreamPostAsync`, rather than a new `HttpClient` call. A call only
one part makes is an extension method beside what uses it, as the git pack's views have `AgentApiGit`.

A reply that isn't JSON comes back as the same error as a failed call, so a page shows it. A failed call throws
`AgentApiException`, and `ChatRunner` turns that into the site's words.

## Follow a new event in the stream

![Following a new event: map it in the session stream first, write the test in TurnStreamTests, fold it in TurnStream, then show it in a view](diagrams/change-the-web-flow.svg)

The API streams a turn as events, and the web folds them into a `Turn` the views draw. A new event has to exist in
the reader before the web can see it.

1. **Map it** to its record in `src/engine/LouisAgent.SessionStream/SessionEventMapper.cs`, with the record in
   `SessionEvents.cs` and a test in `src/tests/engine/LouisAgent.SessionStream.Tests`. The reader hands the web
   `SessionEvent`s, so the event exists there first.
2. **Write the test first** in `src/tests/web/LouisAgent.Web.Tests/Chats/TurnStreamTests.cs`, with the event as the
   API sends it ([the event stream](../AGENT_COMMUNICATION.md#the-event-stream)).
3. **Fold it** in `Chats/TurnStream.cs`, which builds the `Turn` and its `Block`s. A subagent's events arrive wrapped
   in `sub_session` and go to that call's `Delegation`. Keep an unknown event harmless: it's ignored, never an error.
4. **Show it**, if a view must: add it to the `Turn` or `Block` record and to the view (`TurnView`, `BlocksView` or
   `DelegationCard`).

## Add a component

1. **A `.razor` with markup only**, its C# in the `.razor.cs` code-behind, under `Components/` in the folder of its
   concern. Logic that needs no component goes in a plain class with NUnit tests. `RazorHasNoCodeTests` fails on an
   `@code` block.
2. **Its words** go in `Text/ChatText.cs`, as a property whose default is English. A site in another language sets
   its own copy, as Puls does with its Afrikaans in its own repository, so a new property shows in English there
   until that site sets it.
3. **Slots** (`RenderFragment` parameters) go where a site adds its own parts, as `Composer` and `MessageList` have.

## Drop a chat into a page

`<ChatWidget Identity="the-identity" Title="…" Greeting="…" Placeholder="…" ButtonText="…" />` goes anywhere in a page
or a layout, and a site's frame has a `Corner` slot, fixed lower right, for it. The identity is one the host's
catalogue runs (`GET /v1/identities`). A site with no identity of its own leaves `Identity` out, and the host's own
agent answers. A visitor with no key or sign-in reaches it only through the host's open door,
`Api:Door:Identities` and `Api:Door:SessionsPerDay` ([ADR 0099](../adr/0099-the-guide-answers-without-a-sign-in-within-a-cap.md)).
Their chat takes a set number of messages, each of a set length (`Api:Door:MessagesPerChat`,
`Api:Door:MessageCharacters`).

A site wraps the tag once, with its own words, as a component of its own, so a page places that and nothing is
configured twice. `ChatWidgetTests` pins it folded and open.

To give the guide a place on one page, put a widget of the same identity in that page,
`<ChatWidget Layout="WidgetLayout.InPlace" />`, inside a box whose size you set in the site's Sass. It fills the
box, always open. When the site's frame has a widget of its own, the two share one talk, since every site keeps
its guide, and only one answers: while the place is on screen it does and the site's widget folds to a
button; scrolled away, the site's widget answers again. The starter's landing shows the widget in place on its own.

## Make a page move

A page in a site's frame gets the frame's motion for free. A block with the class `reveal` plays the reveal once,
when a quarter of it comes into view, and `data-delay="1"` to `"3"` staggers it by a tenth of a second each. A `Band`'s
title and summary already have it. The frame draws the progress line itself, and a `SectionIndex` with a link per area
when a page has more than one, which it keeps in step with the scroll. An in-page link lands its section centred.

The look is the framework's too: the keyframes `site-rise` and `site-unmask` are in `Styles/web/base/_elements.scss`.
When the visitor's system asks for less motion, every block shows at rest.

## Markdown and links

`Text/Markdown.cs` is the one Markdig pipeline, and it keeps a model's answer from doing anything a page didn't mean.
Raw HTML shows as text, and links survive only to `http(s)` and `mailto`. An image loads only when its address is
exactly one a tool returned in this turn, or when its host is one of the shops' own image hosts. Any other image
becomes a link, loaded only if the person clicks it, because a browser loads an image by itself and a model-written one
could send the chat's data anywhere. Widen any of these only with a test in `MarkdownTests` that shows the case is
safe.

## The link card

A link to a site pasted anywhere (Facebook, LinkedIn, Slack, a chat) shows a card: a title, a line and a picture. The
crawler that builds it runs no script, so the card is read from the site's `wwwroot/index.html`, never from a page.
It reads `<meta name="description">`, the Open Graph tags `og:title`, `og:description`, `og:url` and `og:image`, and
`twitter:card`.

The picture and the address are absolute, on HTTPS, because a relative path shows no picture. A large card wants a
picture of about 1200 × 630, and a small one a square icon. A site's picture is its own file under its `wwwroot`, a
copy, never a link into the framework's docs ([ADR 0074](../adr/0074-the-folders-say-what-ships.md)).
`SiteLinkCardTests` holds every site to it, and the starter's page has the tags with placeholders to fill.

## Keep it fit for a website and an app

The same web has to run as a website and inside a *web view*, the part of an app that shows web pages. A website's
page is the whole program. An app can open one view after another while the program keeps running.

**What remembers something of a person is one per view.** `AddSiteAreas` and the areas register the chats, the keys,
`AgentApi`, the currency, the guide's door, windows and bar, the draft an admin screen hands to the chat, and the
admin's access as *scoped*. That means one for each view, so what the program holds in memory for one view is never in
another. What the browser keeps is different. A saved key lies in the browser's storage, and every view that shares
that storage reads it, so all the views of one app do. A view is one person's only where it has storage of its own.

**`AddSiteAreas` checks a site's own parts.** If a site registers one of those per-view parts itself and it isn't
scoped, the program stops at start and names the part. `AddSiteAreas` sees only what was registered before it, so
register your own before it, with `AddScoped`. One registered after it isn't seen.

**What the whole program shares is a named list.** When you add a service, ask whether two people may share it, and
register it scoped if it holds anything of one person. `WhatTheWholeProgramSharesTests` reads the source of all of
`src/web/`, `packs/web/` and our four sites. A new program-wide registration in any of them fails it until somebody has
asked that question and added it to the list. It doesn't see what a package registers inside its own call.

**Both hosts are built in tests.** `SiteServices`, in `LouisAgent.Web.Testing`, builds a site's services as a website
has them and as a web view has them, with .NET's own checks on, and asks a view for every service once.
`BothHostsBuildTests` does it for the areas of `LouisAgent.Web`, and each website has a `SiteBuildsInBothHostsTests`
for the areas it names. What a component asks for by itself, and what a site registers outside its areas, isn't
covered.

**No browser-only package in the shared web.** Nothing under `src/web/` or `packs/web/` takes
`Microsoft.AspNetCore.Components.WebAssembly`, by name or through another package. A website names it in its own
project. `NoBrowserOnlyPackageTests` holds that, and reads what each project restored, so restore the solution first.

## Raise Bootstrap's or highlight.js's version

`LouisAgent.Web` carries both, unchanged, in `wwwroot/lib/`, so no page asks another server for them. Their addresses
hold no version, so a site keeps its layout when it raises the package. Raising a version is yours to do:

1. **Replace the files** with the maker's own, byte for byte: `bootstrap.min.css` and `bootstrap.bundle.min.js` in
   `lib/bootstrap/`, and `highlight.min.js` and its `languages/` in `lib/highlight/`. Git never changes their line
   endings (`.gitattributes`). A new file also goes in `FrameworkModulesTests.CarriedScripts` if a page lists it.
2. **Bring the licences along** beside the files. Bootstrap's script bundle holds Popper without naming it, so
   `LICENSE-popper.txt` is there too.
3. **Check each file against the maker's fingerprint, then set it** in `SitesCarryTheirLayoutTests`. Bootstrap
   publishes its own in the [Quick start](https://getbootstrap.com/docs/5.3/getting-started/introduction/) of its
   current version, and cdnjs lists highlight.js's, such as
   [11.11.2's](https://api.cdnjs.com/libraries/highlight.js/11.11.2?fields=sri). Check what you downloaded against
   it before you commit: a hash you worked out from the download proves only that the file hasn't changed since. The
   test holds each carried file to its hash, and each licence to its holder's name.
4. **Change the versions in `THIRD-PARTY-NOTICES.md`**, Popper's too.

The fonts are raised much the same way. They were taken from Google Fonts. You replace the `.woff2` files in
`wwwroot/fonts/` and each family's `OFL.txt`, change the letter ranges in `Styles/web/settings/_fonts.scss` if the new
parts cover other letters, and change the date in `THIRD-PARTY-NOTICES.md`. In the test, a new file joins
`CarriedFonts` and every changed one gets its new hash. Those hashes are our own, worked out from the files we took,
so they show only that a file hasn't changed since.

Then look at the sites, as a changed layout is looked at.

*Decided in:* [ADR 0085](../adr/0085-styles-are-written-in-sass.md).

## What a site outside this repository changes

A site built on the packages changes this much:

- **Its own project names `Microsoft.AspNetCore.Components.WebAssembly`** if it runs in a browser, since the shared web
  no longer brings it. A site made from the starter already does.
- **A per-view part it registers itself is scoped, and registered before `AddSiteAreas`**, with `AddScoped`: the
  settings with the keys, the chats, `AgentApi`, the currency, the guide's parts, the handed-over draft and the admin's
  access. `AddSiteAreas` stops the program at start on one that isn't, and names it, but it can't see one registered
  after it. Nothing made once for the whole program takes one of them. Our test of what the whole program shares reads
  only our own source, so yours is yours to check.
- **`AgentApi.StreamLinesAsync` is gone.** `StreamPostAsync` streams a turn's events.
- **The carried files are its own choice.** Links it already has to Bootstrap and the fonts keep working. To use the
  framework's, link `_content/LouisAgent.Web/lib/…` in `index.html`, and for the fonts add
  `@forward "web/settings/fonts";` to `Styles/app.scss`. That sheet expects your CSS at `wwwroot/css/app.css`, since
  its paths to the font files are written from there. A site that takes a theme from `LouisAgent.Web.Themes` adds the
  line too: every theme names Geist and Geist Mono, and the sheet is what declares them.

## Test it

```bash
dotnet test src/tests/web/LouisAgent.Web.Tests
LOUIS_UPDATE_GOLDEN=1 dotnet test src/tests/web/LouisAgent.Web.Tests   # after a deliberate markup change
dotnet test demos/louis-agent/tests/LouisAgent.CodeReview.Tests  # the app renders through it
```

The tests mirror the folders. `Chats/` holds the stream, the runner, delegations and a subagent's status and answer.
`Components/` holds the bUnit tests, each pinned to an `.html` golden beside it, drawn from the recorded Puls turn in
`src/tests/engine/LouisAgent.SessionStream.Tests/Fixtures/session-stream.sse`. Then there are `Text/` and `Usage/`.
What the web test projects share is in `src/tests/web/LouisAgent.Web.Testing`: `FixtureApi`, `SessionStreamFixture`,
`Snapshots` and `RecordingJSRuntime`.

`Usage/UsageFormat` repeats core's `UsageText` number rules, because the web doesn't reference core, so a change to
one is made in both. Then rebuild the image of each app that uses the library.

## Before you ask for a review

- [ ] It would be the same on every site; nothing of one site crept in.
- [ ] New words are in `ChatText`.
- [ ] The apps' tests pass, and every golden diff is the change you meant.

---
[Guides](README.md) · [Docs index](../README.md)
