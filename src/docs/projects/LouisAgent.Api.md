# LouisAgent.Api — design

> **Kind:** host (a library, ASP.NET Core minimal API) · **Path:** `src/hosts/LouisAgent.Api/` · **References:** LouisAgent.Core, and no web
> app: a demo's program references the one it serves ·
> **Docker services:** `api` in the coding demo (http://127.0.0.1:5082, `API_PORT`)
> **Also shows:** `component`

![The agent over HTTP, and its parts: sessions, the routes, the site's pages, the workspace and the admin's routes](diagrams/LouisAgent.Api.svg)

## Purpose

This is the agent over HTTP. You open a session, send it a message, and the answer streams back as Server-Sent
Events, shaped like Claude's. Beside that, it lets you browse the workspace read-only, has a git interface, serves the
packs' screens and uploads, and keeps the admin's routes behind a door of their own. It also serves the web app.

Other programs and agents, such as the orchestrator, use it to hand louis-agent a whole task.

*Decided in:* CL57.

## How it works

![LouisAgent.Api: How it works](diagrams/LouisAgent.Api-how-it-works.svg)

### 1. Starting up

The API is a library, and a program names it as one part of its web host, in the one call every host makes. Four
programs here do: the coding demo's `LouisAgent.CodingApi`, the starter's `LouisAgent.Starter.Api`, and the two
sites' `LouisAgent.SiteApi` and `LouisAgent.SiteFrameworkApi`. Each is a few lines:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(agent => agent
    .Anthropic().Web().Telemetry()
    .Api().Evals().Budgets()
    .Site<LouisAgent.SiteFramework.App>(FrameworkPageServices.Register, home: FrameworkAreas.Home)
    .AddFrameworkOrbi());
var app = builder.Build();
app.UseLouisAgent();
app.Run();
```

A web host's parts do their work in two phases. While `AddLouisAgent` runs, before the host is built, each part
registers its services on the builder's `Services`. `Api()` adds the services the routes need, through `ApiMap.AddApi`:
the open door, the engine and its engines, `AgentSessions`, and a `WorkspaceBoundary` for checking paths, each taken
from the host's context the first time a service asks, since the builder makes the context lazily. It reads the admin
key once, too, as `AdminOptions`, after the `.env` files are loaded, for every part whose routes are the admin's. Then
it hands in two `HostPart`s for after the build.

Once the host is built, `UseLouisAgent()` runs every part in its stage, in a fixed order: who you are (the accounts),
the key, the files, the pages, then the routes, and within a stage in the order the program named them. So a program
writes no order of its own, and the accounts come before the key whatever order it names them in. In the key stage
`Api()`'s part calls `UseLouisAgentKey()`, which decides on the key with core's `HostAuth`. Without `Api:ApiKey`,
the start-up stops before it listens, unless `Api:Auth` set to `off` says the API is open on purpose, which is logged as a
warning. With a key, it adds `AgentKeyGate`, which asks the open door before it turns a call away. It also stops the
start when the host has accounts and the open door is open, since a host has one or the other. And it stops one that has
accounts and no key check: with the check off every call is the operator's, and a sign-in would mean nothing. So a
program whose settings for development turn `Api:Auth` off, as the starter's do, needs `Api:ApiKey` set to be run with
accounts; once there is a key, it is checked, whatever `Api:Auth` says. Every program calls `UseLouisAgentKey()`, so one
that puts the accounts in by hand is asked too.

One host can serve several products, and the address a request came in on says which one is asked for. A product is
an entry of the `Products` section: the addresses it is reached at, and later the agent, the tools and the people it is
for. Once any product is named, the key gate answers a `/v1` call at an address none of them lists with the same 404
as a route that isn't there. The gate asks this before the door, so such a visitor isn't counted. A call that brings
the key, and no person beside it, is let through whatever its address, since our own programs reach the API at inside
addresses, such as `api:8080`, that no product lists. An API open on purpose has no key gate, and keeps to this machine
as above. An address names a product and nothing more: it gives nobody a right to anything. With no product named, the
gate behaves as though products didn't exist. The settings are read as the gate is put in, and ones that can't be right
stop the start, naming the key.

On a host with accounts, the gate asks one more thing of a signed-in person's call: which tenant they are in here. It
hands `ITenantAccess` the product, the person and the tenant they chose, and the accounts answer from their database,
on every such call. The choice comes from the sign-in's own notes and from nowhere else in the request. The answer, a
`TenantScope`, is kept on the request, and what comes later reads it there. When there is none, the sign-in opens
nothing: the call gets the 404 of a route that isn't there. Which tenants are a person's own is
[the accounts' to say](LouisAgent.Accounts.md#4-the-product-and-the-tenants), and a host whose accounts register no
`ITenantAccess` is asked nothing.

Somebody counts as signed in only once their tenant is found, and from then on they win over the key. A call that
brings both is that person's: it reaches their own chats and nobody else's, and nothing after the gate sees a key. With
no tenant, the key beside them doesn't help, and they get the same 404. That way a key left in a browser, or added by
something in between, never turns a customer into the operator. A cookie on a call the web didn't make isn't weighed at
all, so with the key it is the key's call and with nothing else it is nobody's. The gate writes what it found on the
request, and that mark is the only place the rest of the API learns who a person is. The routes only the key opens,
such as the skills', never look at the cookie.

The address is the request's `Host` header, tidied by `ProductHosts`: lower case, no port, no leading `www.`. The API
reads no `X-Forwarded-Host`, and .NET's `ASPNETCORE_FORWARDEDHEADERS_ENABLED` doesn't process that header either
([Microsoft's page](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer)), so a proxy
in front of the API has to pass the visitor's `Host` through. A proxy that sends its own inside name instead is
refused rather than guessed at.

Open on purpose still means open to this machine only. With no key, every request must be made to `localhost` or a
loopback address such as `127.0.0.1`, and one that names the page it comes from, in its `Origin`, must name a page this
machine served; anything else gets a 403. The reason is the browser. A page on any site can point its own name at
`127.0.0.1` and have a visitor's browser read and change files through an API left open there, which is called DNS
rebinding. Such a read carries no `Origin` header, so the address the request was made to, its `Host`, is the one thing
that shows it. It stops browsers, not programs: one on another machine can write any `Host` it likes, so an open API's
port still stays on `127.0.0.1`. There is no setting for it, and both checks cover every path, `/health` and the web
app's files too. An API that another machine or a container must reach is given a key.

A browser names no `Origin` when a page only loads an address, as it does for a picture or a clicked link. The page
can't read the answer, but the request could still start work, or tell the page whether a file is there. The browser
does say how far away the page is, in `Sec-Fetch-Site`. So under `/v1` a request with no `Origin` that comes from
another site is refused too, and a link on another site to such an address doesn't work; typing or pasting it does. The
web app's pages and `/health` can still be loaded from another site, and a browser from before March 2023 may not send
the header, so it gets through.

The files and the pages are the site's (part 3). In the routes stage `Api()`'s part maps every route with
`ApiMap.MapApi`, and the API's admin routes on the group that returns. A part whose routes sit beside the API's, as
the evals', the budgets' and a site's own do through `Routes(…)`, is handed the same `/v1` group, made once, the first
time one asks.

The routes fail closed. `MapLouisAgentApi` and `MapLouisAgentHostGroup` refuse to map, and the start-up stops, if
`UseLouisAgentKey` never ran; a host built by hand, with those calls in place of the parts, keeps the same rule.
`UseLouisAgent` on a host that named no part is refused too, saying what to call. Before any of that, it looks for
the program's `appsettings.json` in the host's content root, and a host started where there is none stops and names
the folder, as a console host does, rather than run on defaults alone. That's all start-up does; the
routes and the turn's stream live in `Endpoints/` and `Sessions/`.

*Decided in:* FX18, CL57, F140.2, [ADR 0074](../adr/0074-the-folders-say-what-ships.md),
[ADR 0137](../adr/0137-a-host-composes-through-one-builder.md).

### 2. The routes

Every route is under `/v1`, except `/health`, and they're all mapped in one place, `Endpoints/Routing/ApiMap`.
Resources are nouns. A create answers `201` with a `Location`. A delete is `DELETE`. An action is
`POST /v1/{resource}/{verb}`.

A route needs the key unless the code marks it otherwise: `RouteAccess.Open` for the prices, the rates, the feeds and
a site's search, `AdminKey` for `/v1/admin`, which has [a door of its own](#the-admin-routes), and `HostKey` for the
skills routes, which the key opens and a signed-in person's cookie never does. A `/v1` path that no route matches gets a
JSON `404`. `ApiRoutesSnapshot.json` pins the whole table, and `ApiRouteRuleTests` checks the rule on it. On a host
without accounts that is all there is to it.

#### On a host with accounts, a route says who may call it

Once people sign in, "needs the key" says too little: a customer's chat, the host's git and another program's call are
three different things. So a route also says which callers it is for, with `WithCallers` and one or more of
`RouteCallers`, and `Endpoints/Routing/Doors/RouteDoors` holds every call to it.

| A route for | Lets in | Which routes |
|---|---|---|
| `Anyone` | everybody | `/health`, the prices, the rates, the limits, the feeds, a site's files and pages, and signing in |
| `SignedIn` | whoever is signed in, for what is their own account's | the rest of `/account` |
| `Member` | a person in the tenant they chose, which has the product at this address | the chats, with their approvals and budgets, `/v1/model`, `/v1/roles` and `/v1/toolsets` |
| `Operator` | [the operator](LouisAgent.Accounts.md#12-the-operator), at an operator's product | `/v1/admin`, `/v1/workspace`, `/v1/git`, `/v1/identities`, `/v1/llm-profiles` and the decision on a chat's skill |
| `Key` | the agent's key with nobody signed in beside it, which is another program of the host's own | the chats, `/v1/identities`, the skills, and taking back an operation |

The shared folder and its git are the operator's because there is one of each for the whole host, so they belong to no
customer. At an operator's product a `Member` route lets in the operator alone, since being in that tenant doesn't make
anybody one.

A mark of the first kind counts here too, so a route that says `Open`, `HostKey` or `AdminKey` needs no second one, and
the last mark set wins. A route that says neither answers only the operator. It stops nothing: the host starts, and its
log names the route once and says how to mark it. A product that maps a route of its own finds it that way.

**What a refusal says.** A call with nobody signed in gets a `401`, for a chat that exists and for one that never did. A
person who is signed in and not let in gets the `404` of a route that isn't there, word for word, so nothing in it says
what the route is. Outside `/v1` that `404` has no body. A person counts only on the web's own call, with its header,
and wins over a key sent beside them. A bearer token of Identity's is nobody: the only sign-in is the cookie.

*Decided in:* [ADR 0147](../adr/0147-one-account-many-tenants-the-host-names-the-product.md).

#### The admin routes

Everything under `/v1/admin` stands behind one door, `Endpoints/Admin/AdminDoor`, and what opens it depends on the host.

A host has accounts when a program put in what knows whose work a person's call is, `ITenantAccess`, or who the operator
is, `IOperatorAccess`. One of the two is enough, and `RouteDoors.HasAccounts` is the one place that says so, for this
door, for every other route and for the start.

On a host without accounts it is the admin key, `Api:Admin:Key`, or `Api:ApiKey` when that isn't set. With neither, the
door stays closed, and the answer says which setting opens it.

On a host with accounts it is a person: [the operator](LouisAgent.Accounts.md#12-the-operator), signed in at an address
of their own, with a second step that isn't too old. The API finds out by asking `IOperatorAccess`, which the accounts
answer. No key opens a route there, so losing one gives nobody the admin. A call that carries no person gets a 401, and
the web's header has to come with the cookie, as on every route. A person who isn't the operator gets the 404 of a route
that isn't there, word for word, so the answer doesn't say what is behind it.

The door stands around the whole route and not among its filters. A filter runs once the request's body has been read,
and whoever may not come in should learn nothing of what a route takes.

`MapAdminGroup` puts the door there, so a library or a host maps its own admin routes on that group. The mark
`RouteAccess.AdminKey` alone brings no door and opens nothing by a key: on a host with accounts such a route is the
operator's, and on one without them it answers the 404 of a route that isn't there, also with the key check off.

Wherever this doc, or another project's, says a route is behind the admin key, it means this door.

*Decided in:* CL20, [ADR 0039](../adr/0039-api-routes-under-v1.md);
[ADR 0147](../adr/0147-one-account-many-tenants-the-host-names-the-product.md) for the operator.

### 3. Serving a site's pages as HTML

A program calls `MapLouisAgentSite` with its web app's assembly and the services its pages inject, instead of falling
back to a plain `index.html`. Then a page's address, or a section's under it, answers the site's `index.html` filled in
with the page's own title, description, link card, canonical link and body. The canonical link always names the page's
own route, even when a section's address was asked for, so a search engine sees one original per page and not a copy
at every section.

`HtmlRenderer` draws each page the first time it's asked for, and the result is kept until the process restarts. A
page that declares no `PageHead`, or fails to draw (logged once), answers the plain shell. An address that names no
page answers the shell with a 404.

A site names where it lives in `Api:SiteAddress:Address`, a whole https address such as `https://louis-agent.dev`, or its
program passes one. Every canonical link is on that address, and a page asked for on any other host, such as www,
answers a permanent redirect (301) to the same path on it. Only pages move this way: a file and an API route answer on
any host, because Azure's health probes and a chat on another site call them there. With no address named, which is
how a developer runs it on localhost, the canonical link uses the address the request came to. `SiteAddressOptions`
reads the setting.

The page's JSON-LD scripts go into the served head just as they are. And every page under the landing gets a
`BreadcrumbList` with the site's name (`og:site_name`) and the page's title at its route (`PageBreadcrumb`).

**A page can wear a share card of its own.** When someone pastes a page's address into a chat, the chat shows the
picture the head names in `og:image`, and says what it shows with `og:image:alt`. Every site's `index.html` names the
site's own picture and its description, and most pages wear that. A page gets its own by where a file is, with no
code: `/getting-started` wears `social-cards/getting-started.png` in the site's web root, and
`social-cards/getting-started.txt` beside it holds the words that say what the picture shows. `PageCards` looks for
that pair, and keeps what it found for each route, as the handler keeps a rendered page. A picture with no words
beside it is no card, so a picture never shows with another picture's words, and the root always wears the site's
own. The handler asks with the route of the page it matched, never the address that was asked for, so a section's
address gets its page's card and nothing a visitor types reaches the file system. `PageShell` then writes the
card's picture, on the site's own address, and its words into the head. The two size tags stay as the file has them,
since every card of a site is drawn at one size. The price of this rule is that a person has to know it, which is
why it is written here; the framework's site's cards are drawn by a tool and held to their pages by a test, as
[its design doc](LouisAgent.SiteFramework.md) says.

**The pages a site's areas bring are drawn too.** A site may turn on a package of pages, such as the framework's
pages or the account pages, among its areas. The host never names such a package. `SiteRoutes` runs the services the
program hands it, finds the `SitePageAssemblies` the framework's web registered there for the areas, and reads the
pages of those assemblies beside the site's own, the first page of a route winning. `SitePageAssemblies` is a record in
`LouisAgent.Api.Contracts`, which both the web and the API reference, so neither has to reference the other.

**A page can read the site's own files.** Some pages show a file the site publishes beside them, such as the run the
public Evals page reads from `evals/` in the web root. Such a page asks for the file by its path under the web root,
through `ISiteFiles`, and gets nothing back when the site has no such file. The path is the file's own name, such as
`evals/the guide.json`, never an address with its characters escaped. When the host draws the page,
`PagePrerenderer` hands it `WebRootFiles`, which reads the file straight from the web root that `MapLouisAgentSite`
passes it, the program's own `WebRootFileProvider`. So a search engine reads the page with the file's contents in it,
and the host never asks itself over the network. In the browser no `ISiteFiles` is registered, and the public evals'
area falls back to asking the site's own address, so the visitor reads the same file and no site wires either.
`ISiteFiles` sits in `LouisAgent.Api.Contracts` beside `SitePageAssemblies`, for the same reason.

**A page behind a sign-in is never drawn.** A route with a parameter is no page of its own, and neither is one under
`/admin`, behind the admin key. A page behind a sign-in says so with Blazor's `[Authorize]`, as the profile page does,
and is left out too, so it is never rendered for a search engine or offered to the guide as a place. The public
sign-in, register and reset pages have no `[Authorize]`, and are drawn like any other.

**The drawn pages are also an index of places.** `MapLouisAgentSite` reads every section, card and piece of those
pages into one index, `SitePlaces`, rendered once, the first time it's asked. It hands that index to two readers. The
engines get it, so an agent's `FindPlace` tool can find a place, when the host runs agents. And a visitor's search
gets it, through `GET /v1/site/places?q=` (`Site/Places/SitePlaceSearch`). That route answers a `PlacesReply` with
the places that hold the words, the best first, at most the host's `Api:Limits:PlaceResults` (eight by default), each a `PlaceFound` with its own address, its heading
and its first words. No words, or none long enough, answer an empty list. It uses no model, so a search costs
nothing. It is open, since it answers only what any visitor can read on the pages. A place's words leave out what a
style or a script holds, so a diagram's rules and a page's code never turn up as words.

**A page can be read as a message carries it.** `GET /v1/site/page?address=` (`Site/Reading/SitePageRoute`) answers
the page that holds an address the way the guide's widget would send it with a message: the wire's own
`PageRequest`, with the page's address, title, the words of its `main`, its places and its links within the site,
and the focus the site's own rule gives it. `PageReader` reads it from the same render, taking the places from the
places reader and marking a card and a piece as the widget does. An element the markup marks `hidden`, or
`aria-hidden="true"`, is no words and no link (`VisibleMarkup`); what CSS alone hides can't be known on the server and
stays. What needs a screen, the section in view, the open card and the selected piece, is never set. `ReadPages` renders each page once and keeps it for the host's life. An
address with no page, or no address, answers 404. The route is open, like the search, and an eval's run asks it so
its agent gets the page production's agent gets.

*Decided in:* F121, [ADR 0109](../adr/0109-a-page-is-served-as-html.md), F123, F164.1,
[ADR 0110](../adr/0110-a-page-says-what-it-is-in-one-head.md), FX216,
[ADR 0128](../adr/0128-a-site-names-one-address-per-page.md), F169.6.

### 4. Prices and rates, open to anyone

`GET /v1/prices` is public. It gives the price table `AgentHost.Build` loaded for this API's usage ledger, so other
hosts can point `Agent:PricesUrl` at it and price with the same table. The demo's orchestrator does. Without a table, it's a
`404`.

`GET /v1/rates` is public too. It gives the exchange rates `AgentHost.Build` loaded, in our `rates.json` format, for
other hosts' `Agent:RatesUrl` (with `Agent:RatesFormat` set to `rates-json`). `GET /v1/rates/display` gives the web app the server's
display currency and a symbol per currency. `GET /v1/limits`, open as well, gives a client the sizes it checks
before it sends, in bytes: a chat's file, all of a chat's files, and an admin's upload. They come from the same
`ApiLimits` the routes enforce, so the web's upload card refuses a file the API would refuse, and the API still checks
every request itself. Usage objects carry `display_cost`, `display_currency`, `display_symbol`
and `rate_as_of`, beside the charged `cost`.

*Decided in:* F14.

### 5. Feeds

`GET /v1/feeds`, `GET /v1/feeds/{name}` and `GET /v1/feeds/{name}/{id}` are public. They're the data the packs publish
(`AgentCatalog.Feeds`), listed with each one's path, and read as the JSON its pack wrote. The API knows no pack and no
feed's shape. A name no pack publishes, or an item a feed doesn't have, is a `404`. The first feed is `shop-prices`,
and `recipes` gives each item an address.

*Decided in:* [ADR 0070](../adr/0070-packs-publish-data-feeds.md),
[ADR 0082](https://github.com/bosbevk/puls/blob/main/docs/adr/0082-the-recipe-library-is-an-open-feed.md).

### 6. Screens

`GET /v1/admin/screens` and `GET /v1/admin/screens/{name}/rows?search=&page=` sit behind the admin key. They give
what each screen the packs list says about itself (`AgentCatalog.Screens`), and one page of its rows with the total.
A page before the first is the first, and a screen no pack offers is a `404`.

`GET` and `PUT .../rows/{id}` read a row as a form and save it. `POST .../actions/{action}` does what the
description names. Anything else is a `404`, and each save and action is logged with its row.

*Decided in:* [ADR 0086](../adr/0086-a-packs-screens-are-described.md).

### 7. Uploads

`GET /v1/admin/imports`, `POST /v1/admin/imports/{name}/preview` and `/save` sit behind the admin key. They're the
data uploads the packs declare (`AgentCatalog.Imports`). The files come as base64 in the body, at most the host's `Api:Limits:UploadBytes`, 20 MB by default, or it's
a `413`. The pack's report comes back just as the pack wrote it. An unknown upload is a `404`, and no files is a `400`.
The first is `shop-prices`, which takes Stats SA's two spreadsheets.

*Decided in:* [ADR 0071](../adr/0071-packs-take-data-uploads.md).

### 8. Sessions

A session runs in memory, held by `AgentSessions`. It runs one turn at a time, so a second message while one is
running gets a `409`. A turn is cancelled by `POST /v1/sessions/{id}/cancel`, or by the client disconnecting. A
cancelled turn stops the script, build or test run it is in within seconds, a skill's script too. Any other tool that
doesn't listen for the stop finishes first, such as a git command or a package added to a project, each within its own
time limit, and the chat stays busy that long. A call stopped half way is recorded as unknown, since it may have changed
something, and the model is told to check before making it again. A client can leave while a subagent's work is still
streaming, in the middle of one of the turn's steps. The turn is then cancelled and that step waited for, for as long as
its tool takes, before the turn is saved and the chat takes its next message. Each refusal is logged with how long the
running turn has gone on and whether it was already cancelled, which tells a chat that is stuck from one that is only
busy. Idle sessions are dropped from memory after 4 hours, each time a new one opens.

A turn begins before its answer streams, and the stream ends it. Between the two, something can break. So the two routes
that begin a turn, the message's and the go-on, hold it in a `HeldTurn` until they hand it on to its stream. When a
route is left without doing that, the turn ends there and then, before the error goes out, so whoever has the error can
send the next message at once. The response's end ends the turn too, as the last safety, for a stream that was handed
the turn and never ran. It can't do more than that, because ASP.NET runs what hangs on a response only after the caller
has the whole answer. Ending a turn that has ended changes nothing, so a newer turn is never let go by an older one's
end.

A chat answers only to whoever opened it ([ADR 0138](../adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md)).
Each chat keeps its owner as it opens (`ChatOwner`): the key alone, a signed-in person by their id, or, for a chat
the open door let a visitor into, the SHA-256 hash of a secret the API makes for it. That secret is 32 random bytes,
sent back once as `secret` in the created reply and never kept as itself. A chat opened from another, as an agent's
ask opens one with the key and a `parent`, takes its parent's owner, so a visitor's window reaches it with the secret
it already holds; a parent here that isn't the caller's is refused as unknown. Every route that takes a chat's id
reads who is calling (`SessionCaller`): the key, which the gate marks on the request and which reaches every chat;
the id of the signed-in person the gate took; or the secret in the `X-Chat-Secret` header, compared in fixed time. Then
it looks the chat up through `AgentSessions.GetAsync(id, caller)`, and a chat that isn't the caller's is a `404`, as for
one that never was. What comes back is a `FoundSession`: the session, or nothing, or the reason a chat that is there
can't be opened right now, which the route answers as a `503`. Who the chat answers to is read before anything else, so
only its own caller ever learns that it is there. The unscoped lookup is private to `AgentSessions`, so a new route
can't forget to ask. With `Api:Auth` off on purpose, which only a host without accounts can have, every call it lets in
has the operator's rights.

The audit record names whom the gate authenticated, never whom a request's body says it is. The gate marks on the
request what it checked, and `SessionCaller.PrincipalOf` reads only those marks: a signed-in person, a cookie the
web's own call is accepted by, is their account, `{tenant}/{user}`, or `/{user}` on a host that has no tenants to ask
about; the key alone is a shared key named by its setting, `Api:ApiKey`; and when a request brings both, the account is
named, and on a host with accounts the rights are that person's too. A cookie without the web's header is never an
account. The message route and the go-on run their turn for that principal, and
the answer route writes the person's answer under whoever answered. A visitor the open door let in is named by the
engine itself, every line of their turn a visitor's with their day tag, and their values hashed under the process's
own key, nothing readable. With `Api:Auth` off nobody is authenticated, so nobody is named and every line says
*unattributed*; a value a tool marks readable is kept as sent, as for any caller, and the host won't start while
`Agent:AuditHashKey` is set, so what such a caller sends is hashed only under the key made for that run.

When a turn ends with requests for approval, the person answers each on its own with `POST
/v1/sessions/{id}/approvals/{requestId}/answer` and `{"answer": "approved"}`, `"approved_for_this_chat"` or
`"rejected"`, read by its wire name. That only records the answer, under the
session's turn lock so it never meets a turn halfway, and says how many requests still wait; a retried answer is
refused and the first one stands. Once none waits, `POST /v1/sessions/{id}/approvals/continue` takes a turn of its
own and streams it as a message's turn: the approved calls run, the rejected ones are told to the model. It is refused
while a request waits, so recording an answer never runs a call. The two are `ApprovalHandlers`, and the turn is the
same `TurnStream` a message's is, opened by `TurnInput.Answers` instead of the person's words.

Some calls take a yes for this once only, because the host's policy asks about them every time (the core's doc tells
[that story](LouisAgent.Core.md)). The API says so up front, with `each_time` on the `approval_request` event, so a
client can leave the middle answer out. A client that sends `approved_for_this_chat` for such a call anyway gets a 409
that names the two answers the call does take. Nothing runs, and the question still waits for one of them.
`GET /approvals`, below, doesn't repeat the mark.

The API owns where each request stands, and a client shows it. `GET /v1/sessions/{id}/approvals` gives every request
the chat ever asked, in order, with its stage (waiting, answered while its set waits, or done once settled in the
history) and what it came to (approved, approved for this chat, rejected, or written over by a message). It is read
under the session's turn lock, so a turn never shows halfway, and answers 409 while one runs. Done is the decision's,
not the tool's: whether a call went well is its result's to say. When a message writes an incomplete set over, its
stream says so first, with an `approvals_written_over` event naming each request, and a typed command, answered here
without the model, writes nothing over.

A skill the agent makes in a turn waits for the person's decision, and the turn's stream ends with a `skill_drafted`
event for it, its name, what it does and the hash of its version, before the turn's own end. The person decides
with `POST /v1/sessions/{id}/skills/{name}/decide`, `approved`, `this_chat_only` or `rejected`, read by its wire
name, and the hash the event carried; it is the engine's one decision, the one the typed `/approve` and `/reject`
take, under the same turn lock as an answer. An approval or a keep with no hash is a 400, since it would bind to
nothing the person read, and one whose hash isn't the draft's now is a 409, the draft still waiting; a rejection
needs no hash.
A visitor's chat may decide nothing, neither about a skill nor about a call, and each of the three routes answers it
with a 403, once its secret has shown the chat is theirs. It is never asked either. A session the open door tagged as its own, or one another agent opened under
it, which carries the same tag, runs its turns with `IsVisitor` on its `TurnIdentity`, set once when the session is
made. Core's gate then refuses, in that turn, any call the host's policy would ask about, so no question waits in a
visitor's chat for an answer the visitor may not give.

Beside memory, every session is written to a store, so a restart doesn't end it. The store is one seam,
`ISessionStore`, with two implementations: `InMemorySessionStore`, for tests and a developer's machine, and
`MongoSessionStore`, for a site. `Api:Sessions:Store` picks one when the host starts, and a store the host registers itself
wins. With `mongo`, the database `Api:Sessions:Url` names is a service of its own, `IMongoDatabase`, and the session
store is built on it, so whatever else the host keeps there, such as its budgets, uses the same client and setting.
A session is written as it opens, as how it opened (`StoredSession`): the request it was asked with, when, the
system prompt it opened with, and the identity the open door admitted it as, for a visitor's chat. Then each finished
turn is appended (`StoredTurn`): its number, when, the messages it added to the history, the text attachments it
brought, and a fingerprint of the tools it was sent with (`ToolsFingerprint`, each tool's name, description and schema,
hashed). Nothing written is ever
rewritten, as the history itself is append-only (ADR 0008). A photo or a PDF is never written; it stays in memory
only. A replayed eval's session isn't written at all.

When a call names a session the API doesn't hold in memory, after a restart or an idle drop, `AgentSessions.GetAsync`
reads it back from the store. It opens it again through the same `SessionOpening` a new session goes through, under
its old id, so it comes back with exactly the toolsets, identity and role it had. Its conversation opens with the
system prompt it was saved with, not today's, because the model checks the thinking in its earlier turns against the
prompt it was sent, and a release may have changed it since. It takes today's tools, and compares their fingerprint
with the one each of its turns was saved with. Every turn counts, not only the last: a chat that lived through one
release holds turns sent the older tools and turns sent today's, and the older turns' thinking no longer matches. If
any turn's fingerprint differs, the provider's strategy deals with the stale thinking. Then it puts the turns' messages
back after the system prompt, with their attachments, and the turn goes on as if nothing happened. The calls the
person approved for this chat come back with it, since the answers in its history carry that mark. Answers kept
before their set went on are not in the history yet, so a set left half answered is asked again. A turn that sends
the answers on, the continue route's or a message's over a whole set, keeps them first, as a stored turn of their own
under the turn's number, with anything the chat added just before them, before any call they approve runs, and saves
the rest of the turn under the next number (`TurnSave.KeepAnswersFirstAsync`). So a host that stops mid-call
still has the answers, and the engine closes a call whose result it never kept before the chat's next turn, rather
than run it again. Its turn count
goes on from the number of its newest kept turn, not from how many are kept: a command such as `/usage` takes a
number and keeps nothing, and a turn is written once under its number, so counting the kept turns would reuse one.
Saving a turn happens just before the turn lets the session go, and a save that fails is logged and lets it go all the
same, so a store that refuses never leaves a chat busy. What is saved is what the turn added to the chat, so a turn that
failed, was cancelled or lost its client is saved with the tool calls it made and their results, and without the answer
it had half written. Two messages at once resume it once. A session neither memory nor the store has is a `404`, as
before. Deleting a session deletes it from the store too.

Opening a stored chat again can be refused, because the host may have changed since. A toolset the chat asks for may
have lost the setting it needs, or its pack or its identity may no longer be on the host. The chat is still there, so
calling it unknown would be wrong, and so would calling it a fault of the API. Every route that would open it answers
`503` instead, and the host logs one warning with the chat and the reason. The operator, with the key, and a signed-in
person read that reason, such as a toolset and the setting it needs. A visitor reads only that the chat is kept and to
try again later, since the reason names the host's own settings and packs. Nothing is changed in the store, so once
the setting or the pack is back the same chat goes on where it was, and until then its owner can still delete it. Only
a refusal `SessionOpening` gives on purpose is answered this way (`SessionOpening.IsRefusal`). Anything else that
fails while the chat opens is an error, as it is on any route.

A new chat can be refused for the same reasons, and there it is a `400`, since nothing was opened that could be kept.
Who reads the reason is the same rule, held in one place (`SessionCaller.DescribeRefusal`): the key and a signed-in
person read it, and a visitor reads only that the chat can't be opened right now and to try again later. The host then
logs a warning with the reason, so the operator learns what the visitor wasn't told.

MongoDB keeps a session in two collections: `sessions`, one document per session, and `turns`, one document per turn,
so no document grows with the conversation. A turn's messages are kept as Microsoft.Extensions.AI's own JSON, which
reads every kind of content back, with two marks of the store's own on a tool result: that it failed, and that it was
plain text. Microsoft's JSON drops both, so a chat read back would tell the model that a failed call worked, and would
send a text result wrapped in quotes; with the marks it sends what it sent the first time. A failed result is read back
with an exception that carries the result's own text, never the original's type or stack. Each turn moves the
session's `last_activity` on in both collections, and a TTL index on it in each deletes a session and its turns
together once it has been idle for `Api:Sessions:Retention`, 30 days by default.

Those indexes, and the one a session's turns are read in order by, are made before the store's first call, once for
the whole process. Calls that arrive together wait for the same attempt. If it fails, because the database is away,
each of them gets that failure, and the next call starts one new attempt. So a host that started before its database
works as soon as the database is back, with no restart. However many calls come in while the database is down, only one
attempt runs at a time. A caller who gives up stops waiting, and the attempt goes on for the others. That rule is a
small class of its own, `StoreSetup`, which knows nothing of MongoDB.

When `POST /v1/sessions` comes in, its handler reads the body into one record of what is asked for
(`SessionRequest`): the toolsets, the usage tags with the parent, the depth, the role or identity, the user's place,
the model and effort it runs on, a lookup agent's one tool, the stream's format, a replay and who opened it. Anything
left out keeps its default, so a caller names only what it sets. The store hands that record to an opening (`SessionOpening`), made
for this one request, which does the work in steps you can read top to bottom.

First it finds the identity, if one is named, and opens in its voice unless a role is named too. Then it checks the
depth is between 0 and `Limits:Delegation:MaxDepth`, and works out the level: a voice at the top, and below it the level the
role is found at. A lookup agent is checked next: it must name its tool and its parent, the parent must run on this
instance, the tool must be one that may be handed down, and the parent must have it. Those five checks are their own
small class (`LookupChecks`). Any other session that names a tool is refused. Then come the toolsets, with the role's
own added, and a lookup agent may never load the `agents` toolset. Last, the chain of asks is found, so an agent
already in it is refused, and the engine is got from the factory.

Every refusal happens before anything is made, and each is a `400` with its reason. Only when all the steps pass is
the session made, and the store keeps it.

The model a chat runs on is named by a pair: the request's `model`, the host's alias for a model such as `haiku`, and
its `effort`, one of `off`, `low`, `medium` and `high`. Both or neither, and a half or an effort that isn't one is a
`400` that names the effort words. A request that names none runs on the host's own pair, and a pair the host has no
profile for is a `400` that lists the pairs it does have. The reply says which pair the session runs on, in `model`
and `effort`, and so does `GET /v1/sessions/{id}`; `GET /v1/llm-profiles` lists the host's pairs, its own marked.

The session keeps the pair it opened on, the host's own too, so a later change of the host's model can't move a chat
under its person. That has a cost: a chat stored on a pair the host no longer offers is brought back by nobody. It
answers as a chat that never was (a `404`), and the host logs a warning that names the chat and the pair. A visitor's
chat and a signed-in person's go further: they may run only on the host's default, so one stored on any other pair
answers as gone in the same way, even when the host still lists that pair. Only a chat the key alone reaches keeps a
stored pair off the default. So changing the default profile's alias or effort, which makes a new pair of it, strands
every chat stored on the old pair, and switching `Llm:Profile` to another listed profile strands every visitor's and
person's chat stored on the old default, while the operator's own chats on it still come back. A host that names no
profile of its own offers no pairs, keeps none, and opens every chat on whatever it runs.

A chat whose stored words no longer read back is gone the same way. The store keeps the pair as its two words and the
stream's format by its wire name, and it reads them back strictly. Neither pair word means the chat opened on no pair,
and both read make the pair. Anything else, such as half a pair or an effort that isn't one, marks the pair as
unreadable, and a format that isn't one marks the format (`StoredSession.Unreadable`). Such a chat answers `404` to
every route that would open it, and the host logs a warning that names the chat, the part (`model and effort` or
`format`) and the words the store holds there. Its owner can still delete it, since deleting only reads who it answers
to.

### 9. Toolsets per session

`POST /v1/sessions` takes `toolsets`; with none, the session gets `skills` only. It gets that profile's engine from
core's `AgentEngineFactory`, and keeps it for the session's whole life. An unknown or unavailable name, a `depth`
below 0 or past `Limits:Delegation:MaxDepth`, or a lookup agent asking for the `agents` toolset, is a `400`. `parent` tags a
sub-session's usage records with the turn that opened it.

`GET /v1/toolsets` lists the names, descriptions and whether each is available, but never the tool definitions. The
code-review web app opens chats with every available toolset.

Engines are shared by every session with the same toolsets, role and level. The least recently used of 16 is dropped,
though a session keeps its own.

*Decided in:* F5.

### 10. Roles

`POST /v1/sessions` takes a `role`: a built-in one at the session's level. That's a mode such as `triage/voice` at
depth 0, or a subagent named by its address, such as `triage.sorter`, below it (ADR 0133). With none, you get the
default mode, `louis-agent/voice`. An invalid or unknown name is a `400`, before any engine is built. `GET /v1/roles`
lists them by level, `agent`, `subagents` and `lookups`, with the default.

A sub-session (depth 1) gets no routing, and takes the role its parent names. With none, it gets the default mode's
voice. A role is never worked out from the toolsets.

*Decided in:* F21, CL14, CL10.

### 11. The user's place

A session can carry `location` (only when the user shared it) and `time_zone` (IANA; an unknown one is a `400`). They're
kept with the session, so `GetToday` and "near me" mean the user's day and place.

The location is said once, in front of the session's first message, as `ApiModelText.UserPlace`:
`[The user is in {Location}; their time zone is {TimeZone}.]`. It's not in the system prompt, because engines share
that. Without a `time_zone`, the note and `GetToday` use the host's zone, `Agent:HostTimeZone`, and without that the
machine's own.

Files attached to a message are remembered by name. That way `AskAgent` can forward them to the agent it asks, without
the model having to copy them. The case of a name's letters makes no difference, and of two texts with one name the last
is kept, in the chat and in its store alike. An attachment that comes without a name is refused with a 400
(`AttachmentUnnamed`) before the turn starts, and nothing beside it is kept.

*Decided in:* F22.

A message can also carry a photo or a PDF, as its bytes (base64 in the message's JSON) and its media type, for a
pack's tool to read. The API checks every file in a message before it keeps any, and before the turn starts, so a
refused file starts nothing. A file must be one of the five kinds a model reads (a JPEG, PNG, GIF or WebP picture,
or a PDF), it may weigh at most the host's `Api:Limits:FileBytes`, 10 MB unless it says otherwise, and a chat keeps
at most its `Api:Limits:ChatFileBytes`, 20 MB, in all. A file that fails one of those
is refused with a 400 that says which: `UnknownFileKind`, `SessionFileTooLarge` or `SessionFilesFull`. The files that
pass are kept in memory with the session, as its history is, by name, and the same name again replaces the file it
had. They are never written to a log or to disk. The checks and the limits live together on the session's
`SessionFileStore`. A tool may hand the store a file too, as a server's read tool does with a picture it read. The
file meets the same size and total checks, and a refusal goes back to the tool as a `FileNotKept`, with its reason
and both numbers, rather than as a 400.

The model running the conversation never gets the bytes. The turn's prompt holds one line in their place,
`ApiModelText.AttachedFile`: the file's name, its kind and its size, and that a tool that reads files is given that
name. The turn's ambient values set the session's files for each step (`TurnAmbience`), so when the model hands the
name to a pack's tool, the tool finds the file through its pack context (core's part 15).

*Decided in:* F171.1.

### 12. Recording and replaying the web for evals

`POST /v1/sessions` takes `replay` (`{ web, of, model }`), but only on a session with a run tag. **Sending it, even as
an empty `{}`, is what marks a session as an eval.** A run tag alone marks nothing, since the orchestrator sends one
on every fix session. So with no `replay`, the session is left alone, whatever `Agent:WebReplay` says.

`ReplayResolution` decides before any engine is built, and each refusal is a 400. It refuses a `replay` with no run
tag, an unknown `web` (listing the supported names), `model: true` with any web but `replay` (the model's answers
come from a recording, with its web), `record` or `replay` on an instance with no replay folder, and `replay`
without `of`.

The instance's `Agent:WebReplay` is read once at start-up, so a bad value stops the API. It only fills in a `web` the
eval didn't send. A recording without `of` is written to `{run tag}/{task}`. A sub-session is sent its parent's `of`
and keeps it, so it never works out a key of its own. A child of a parent that said `off` is sent nothing, and stays
live. The session keeps the result, and `TurnStream` sets it for each turn, the same way it sets the user's place.

A recording that names no `of` is a new attempt at its trial, so it starts the trial afresh: what an earlier attempt
recorded under that key is removed, and a replay meets only the new one. That clearing waits until every check of
the create has passed and the session has opened, and it happens before the session can be reached. So a create
refused for any reason, a parent that isn't the caller's, a pair the caller may not open or this host doesn't have,
a depth past the limit or an identity it doesn't run, leaves the recording it named as it was, for a replay to meet.
A sub-session, sent its parent's `of`, never clears it.

*Decided in:* F18, F199.

### 13. Streaming the answer

The writer is `ITurnStreamFormat`, in `Sessions/Streaming/`. The turn and the session view only ever call that. Its one
format is `Claude/ClaudeStreamFormat`. `"stream"` on `POST /v1/sessions` picks the format (`StreamFormat`, Claude by
default), and the session keeps it.

The engine's updates become `message_start` (which names the session's id, toolsets, role, and the model and effort it
runs on, each `null` when the session names none), then `content_block_start`, `delta` and `stop` (for thinking, text,
tool_use and tool_result), then `message_delta` (the stop reason and the turn's `usage`), and `message_stop`. A call
the host's policy asks about first doesn't run: it comes as an `approval_request` event of its own, with the
request's id the person answers by, the call's id, the tool's name, its arguments and `each_time`, which is `true`
when the call takes no yes for the chat, after any open block is closed. It isn't one of Claude's events, so a client
made for Claude skips it.

A failure becomes an `error` event in Claude's shape, with the turn's `usage` if a request had come back. The error's
`type` says what kind of failure it was (`StreamErrorKind`, in `LouisAgent.SessionStream`). It's `api_error` for any
failure, `replay_miss_error` when the engine's replay had no recorded answer (`ModelReplayMissException`), and
`account_limit_error` when the model's account reached its limit (`AccountLimitException`), and `budget_error` when
one of the site's own budgets reached its limit and the request was never sent (`BudgetReachedException`), all
mapped by `Sessions/Streaming/StreamErrorKinds`. So a client can tell a replay miss, a spent account and a spent
budget from the agent's own failure. An account limit's words are ours: the agent can't answer until the time it
lifts, or until its owner raises it. The provider's own sentence, which names its workspace and its limits, stays in
the log. A budget's words say the same of the site's own limit: a day's or a month's budget can't answer until it
opens again, at the date and hour given in UTC, and a chat's budget can't answer any more in that chat. A budget
whose action is ask stops with its own kind, `budget_ask_error` (F7.3), and its words depend on whose chat it is,
which `TurnStream` hands over: in a visitor's chat, that the site's owner was asked for more and the chat can go on
once they agree; in the owner's own chat, that they can go on to give it one more of its limit.

The budgets are asked before each of the turn's model requests. When a site takes them (`LouisAgent.Api.Budgets`),
the message route finds their `IBudgetCheck` among the app's services and `TurnStream` puts it on the turn's
`UsageScope`, where core's pipeline asks it. A site that takes no budgets has none, and its turns ask nothing.

A warning the check gives waits on the turn's scope until the step it came in has been sent. Then `TurnStream` takes
it, writes every one to the log for the admin (`Sessions/Budgets/TurnWarnings`), and says the visitor's own in the
chat as a `budget_warning` event, while the answer goes on: a day's budget speaks of today ("You've used 80% of
today's spending limit."), a chat's of the chat. A warning on everyone's or all the visitors' day or month is the
admin's, so it goes to the log alone. A warning given just before a request that stops the turn is still said,
before the error.

`/help`, `/tools`, `/skills`, `/approve`, `/reject` and `/usage` are answered without the model, for whoever runs the
agent; `/help` lists them all, and a mistyped one, such as `/usgae`, is answered with the command it looks like. They
are answered for the identity the chat runs as, so `/tools` says which tools wait as the host's rule has it for that
one. A command is the operator's line in the operator's own chat, so before each turn `TurnStream` asks the session
whether it takes any (`AgentSession.TakesCommands`). Two kinds of chat don't, and send those words to the model like
any other message.

The first is a site visitor's chat. The open door tags it as the door's for the ledger, and a session so tagged
(`AgentSession.FromAVisitor`) takes no commands, so a visitor never sees the operator's or what they report. An
operator's run through the door, an eval's, goes untagged and keeps them.

The second is a chat an agent asked for: another agent's, a lookup agent's or a step of a sequence. What arrives there
was written by the agent that asks, so it is words to the asked agent's model, and what waits for a person's yes goes
on waiting. The session knows by two things core writes when it opens such a chat, never the model: how deep it sits
(`Depth`, 0 for a chat a client opens) and the turn it was asked from (its `parent` tag). Either one is enough. It
holds for the whole chat, so an operator who carries on in an asked agent's chat gives their commands in their own.

When the host turns the engine's `Agent:StreamPace` on, the engine hands out the turn's text at a steady pace in whole
words, and the API says so: it answers the turn with the header `Stream-Paced: on` (`ApiHeaders.StreamPaced`), before
the first event. A page that reads it leaves its own pacer off, so the words are paced once. The events themselves are
the same either way, still Claude's shape; only when their text arrives changes. With the setting off there is no
header, and a client paces as it likes.

*Decided in:* F18, F3, FX6, FX26, F156.

### 14. Usage

Each session keeps its finished turns' records (`UsageSession`), for `/usage` and for the `usage` of
`GET /v1/sessions/{id}`. The turn is added in the stream's `finally`, so a turn that disconnected or failed still
counts.

A message can say why its turn runs, in `cause`, such as the event that woke a watcher up. The API puts it on the
turn's tags, so it goes on the turn's ledger rows and on every audit line the turn writes, and a night's calls and
their cost can be found together. The session keeps the last message's cause for the turns that follow on from it
without a message of their own: a turn that goes on after the person's answers carries it, while one after the API
restarted carries none, since the session keeps it in memory only. A message with no `cause` has none, and its turn
never borrows the session's id in its place. `SendMessageRequestReading` refuses a cause longer than a session's tag
may be (`Api:Limits:TagLength`, 200 by default) or holding a control character, and refuses any cause in a chat a
visitor opened, saying `cause` is for the host's own messages; each refusal is a `400`.

*Decided in:* F3, F42.3.5, [ADR 0144](../adr/0144-auditable-tool-execution.md).

### 15. Workspace and git

Every path goes through core's `WorkspaceBoundary` and `SensitiveFiles` (`Guardrails/`). So the API keeps to the same
boundary and secret-file rules as the agent itself. Git runs without a shell, with a 30-second timeout.
The limit holds for what git starts too: a hook that leaves a program running can't keep the request waiting past it.
The answer is then that git timed out, or that a program it started may still be running when one couldn't be stopped.
The commit itself may have been made either way, so look at the log before making it again.

A `GET` here only reads, so it stops when the client that asked has gone. A change never does. It finishes though nobody
is waiting any more, because git killed half way through a change can leave the repository locked.

The workspace is the agent's to write, so git there runs with no more rights than a child of the agent has. Every git
call starts from `ProcessRunner.CreateStartInfo`, as the account the engine names for its children
(`engine.ChildAccount`, which `Agent:Scripts:RunAs` sets) and with every host setting taken out of its environment. A
hook or a program a child plants in the repository's configuration then runs as that account, with no key. A read
goes further and runs none of them: `GitRunner.ReadAsync` lists the driver programs the configuration names and
passes each empty through `--config-env`, which keeps a name that holds an `=` whole, and turns off the file monitor,
the signature check and the optional lock, with no external diff or textconv on a diff, from the same `GitReads` the
git pack uses. A status or a diff doesn't look inside a submodule's own files, whose own configuration the list
never sees, and shows a submodule that moved by its commits alone. When the programs can't be listed, the read
doesn't run, and says why. The writes, staging, unstaging, discarding, committing, merging and deleting a branch, keep
their hooks, which run as the runner, and git's input is closed, so a hook that asks for some finds none ([ADR 0141](../adr/0141-one-process-owns-the-skills.md)).

Every diff the API sends goes through one filter, `GitRunner.SafeDiff`, which lists a secret file and drops its content
(`SecretDiffs`, in `LouisAgent.Abstractions`), then cuts the rest at the host's length. That goes for the Changes tab's
diff too: a secret file asked for by name is refused with a 403. When a git that was stopped may still be running, the
answer says so, with git's error output.

Some settings of git's name a file git reads for itself. The list git gives before each call, a change too, holds those
settings beside the programs. While one names a secret file, no git runs, and the answer is a `git_error` that says
which setting it is (`GitSettings`, in `LouisAgent.Abstractions`).

For history and merging (`GitCommitsEndpoints`, `GitBranchesEndpoints`), you get branches with their ahead and behind
counts, the log across branches, and commit and branch diffs, with secret files' content removed. A commit is read by
its hash. Merges are
`--no-ff` and abort cleanly on a conflict, and merged branches can be deleted. A branch name is only accepted if the
branch exists, and it keeps its slashes in the route (`/v1/git/branches/feature/x`).

The full reference for every endpoint and event is in
[How the agents and endpoints talk](../AGENT_COMMUNICATION.md#the-http-api-louis-agentapi).

### 16. Identities, and the open door

A host runs the identities its catalogue holds. A session's request may carry `identity`, and the session opens in
that identity's default voice, unless it names a role. The replies say who answered, and `GET /v1/identities` lists
them, the default first.

That list says each one's voice and packs too, for every product on the host. So on a host with accounts the operator
reads all of it, and another program, which brings the key alone, reads the names and which is the default: `voice` is
null and `packs` is empty. That is all an agent on another server needs before it asks one of them, and nothing the key
couldn't find out by opening a chat, which it can do as any of them. The handler goes by the gate's mark: only a person
the gate let in reads the whole. On a host without accounts the key reads the whole.

A host may name some identities as open, with a cap: `Api:Door:Identities` (a list) and `Api:Door:SessionsPerDay`
(a whole number; one that isn't stops the start). With no identity named, or a cap of 0, the door stays shut. The key gate asks
`OpenDoor` first. A visitor with no key and no sign-in may then open a session with one of
those identities, a few times a day from one address, counted across them all. The request is narrowed in code to the
identity the door let in and its own toolsets, and it's tagged `open-door` on the ledger. The calls on that session
pass, and past the cap the answer is a 429.

A chat the door let in has two limits of its own, so one chat never goes on without end. It takes
`Api:Door:MessagesPerChat` messages, 50 by default, and each may be `Api:Door:MessageCharacters` long, 24,000 by
default. The message route asks both of them before it reads the message into a prompt, keeps a file or starts a turn
(`VisitorLimits`), so a refused message costs nothing and counts for nothing. One past the count is a 429 of kind
`rate_limit_error`: *"This chat has reached its 50 messages. Start a new chat to carry on."* One that is too long is a
413 of kind `request_too_large`: *"That message is too long for this chat. Send a shorter one."* The chat takes a
shorter one straight after.

The count is the chat's own number of turns, which the store brings back, so a restart or another address doesn't begin
it again. A message whose answer failed or was stopped is one of them, and so is one that only carries an answer on
past a budget.

The length is one sum over the whole message (`CountCharacters`): the words, the page the visitor is reading with its
address, title, text, places and links, the page of each agent's window on their screen, and what is attached. A page's
script cuts that page's text at 6,000 characters, which leaves most of the 24,000 for the visitor's own words.

Whatever a message can carry many of counts as the prompt writes it, our own lines around it included, and the count
asks the code that writes the prompt for it (`TurnPrompt.AttachmentsOf`, `PageBlock.Lines`). So an attached text counts
as its whole block, cut at `Api:Limits:AttachmentCharacters`, a photo or a PDF as the one line that names it, and each of
a page's places and links as its line. The bytes of a photo or a PDF have sizes of their own (part 11).

Only a visitor is held to these: someone with no key and no sign-in, in a chat the door let in. The operator with the
key, a signed-in person and an agent that asks with the key are not. Both numbers are whole ones of 1 or more, and
anything else stops the host as it starts, naming the key, so neither can come to mean no limit.

What is counted for the day is an opening the route could read, so only one sent as JSON. A page on another site can make a
visitor's browser post plain text or a form here, but not JSON, which the browser asks this API's permission for first
and doesn't get. So such a page can't use up a visitor's chats. An opening sent as JSON that is then refused, for a time
zone nobody knows for example, still counts, which keeps a flood of failed ones under the same cap.

The address counted is the connection's own, worked out in one place (`VisitorAddress`). Behind a proxy that would be
the proxy's, so a host there sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, as both sites in Azure do, and ASP.NET puts the
last forwarded address, the one the proxy added, in its place. Nothing here reads the header itself, since everything
before that last address is whatever the caller wrote. The switch belongs only where a proxy really is in front: without
a proxy it lets any caller name an address, and behind one without the switch, all visitors share one count. One home on
IPv6 has more addresses than could ever be counted, so its whole network, the first 64 bits, counts as one visitor. A
connection with no address counts under one name shared by all such connections.

When an admitted session's turn asks for another session (its `parent` tag) of an identity the door lists, that one
counts as the same visitor's and is let in for them, so the visitor's window can carry on in it, with the secret of
the chat it was asked from, and its turns carry the visitor's day tag. An ask of an identity the door doesn't list, or
of an agent on another server, is still a visitor's turn on the record, since a visitor's ask stays a visitor's, but
it carries no day tag: it is tied to its visitor only by its `parent`, in the session store and the ledger. Each
admitted session remembers which visitor it counts for, for 24 hours.

A host that sets `Api:Door:VisitorSalt` also tags each visitor's session with who they are for the day, so the ledger can add
up one visitor's spending. It is made in two steps, both HMAC-SHA256 keyed by the salt (`VisitorTag`), never from
the address itself. First the visitor's stable key, a hash of the address the door counted with no date
(`VisitorTag.KeyOf`); then each day's tag, a hash of that key and the UTC day (`VisitorTag.Of`). The same visitor has
the same tag all day and a new one the next, and without the salt nobody can try every address to find whose a tag
or a key is. The session handler takes it from the door,
never from the body, so nobody can name another visitor's tag. It joins the session's usage tags, so every request
of that session carries it on its ledger line, and the MongoDB session store keeps it, so a chat read back after a
restart still carries it. An operator's run, and a host with no salt, tag none. The door also answers the tag of the
visitor a session it opened counts for (`VisitorTagOfSession`), so the budgets can tell a visitor their own day by
their session (`LouisAgent.Api.Budgets`); a session it didn't open has none.

The tag a chat opened with is a day's, but a chat can stay open past midnight. So each turn works its tags out
again: the message route asks the door for the chat's tags for this turn (`OpenDoor.TagsForTurn`), which give a
chat the door let in today's tag, and hands them to the turn (`TurnStream.StreamTurnAsync`). The turn's usage scope
carries them, so the budgets check each request under them and the ledger writes each request under them, the same
tag in both. The chat facts the budgets' ask routes read (`SessionChatFacts`) give the same tags. A chat the door
didn't let in keeps the tags it opened with.

The day's tag is made from the visitor's stable key, and the chat keeps that key, so the tag stays the visitor's
across a restart. The door remembers the chats it let in only in memory, so the session store keeps the key beside
the identity the chat was admitted as (`StoredSession.VisitorKey`, `visitor_key` in MongoDB). After a restart the
door lets a stored visitor's chat in again under that key, never under the address that resumes it, so a chat opened
from one address and resumed from another still counts for the first. The day's cap is the one count that follows the address: the door remembers the resumed chat under the address that resumed it, so a child it opens counts against that address's cap, while its tags stay the stored key's. A chat stored with no key, one kept before
keys were, counts as no visitor's: its turns drop the day tag it opened with rather than keep a stale one, and keep
its visitors' service tag, so it still counts toward the visitors' budgets but toward no one visitor's. A child a
visitor's chat opens, asking another agent, takes its parent's key, never one made from the address that resumed the
parent, so a parent and its children always count for the same visitor. The key is a lasting pseudonym, but only for as long as the chat is kept; the ledger only ever gets the
day's tag.

An operator's run is no visitor. A request that presents the instance's key and names a run (its `run` tag), as an
eval's does, still gets the open identity exactly as a visitor does, its own toolsets and nothing the body asks for,
so the agent an eval measures is the one visitors get. But it keeps its run tag, its task and its replay request, is
not counted against the day's cap, and isn't tagged `open-door` on the ledger. A keyed request that names no run, as
the guide's own calls to the showroom's businesses, is narrowed as a visitor's is.

A chat an agent asks for in an operator's run keeps two things more: how deep it sits and the turn it was asked from.
So it is an asked chat like any other. It is refused past `Limits:Delegation:MaxDepth` or when its agent is already in
the chain of asks, it takes no commands, and its prompt keeps to the sub-session's budget.

Which model a chat runs on is a right of its own, since another model can cost more. A chat names its model as a
pair, `model` and `effort`, and only the operator's own chat may name one other than the host's default. Two checks
in the create handler hold that (`ModelGate`), and both run before anything is made. The first runs at the door,
before a visitor's request is narrowed, because the narrowing would otherwise drop the pair without a word. An
opening the door let in that names another pair is refused unless it is an operator's run: a keyed one is told to
send its run tag, anyone else that only the operator may. The second runs once the chat's owner is known. Another
pair passes only when the call brought the key and the chat isn't held to the default. A chat is held when it is
tagged `open-door`, when it answers to someone besides the key, or when its create said `default_pair_only`. A chat
asked for from another takes its parent's owner, read from the store when the parent can't open, so the chats and
lookups a signed-in person's chat or a visitor's asks for on this server are held to the default too, even when the
agent that asks brings the key. On another server the parent can't be found, so the mark travels instead: every turn
of a held chat is marked held, and each agent it asks is opened with `default_pair_only`. The partner then keeps that
child on its own default, and the child's turns are held as well, so the agents it asks in turn stay there too. The
asking side doesn't wait for the partner's answer either: in a held turn, core refuses a pair other than its own
host's default before anything is sent. Each refusal is a 400 that names the default pair, the one pair the caller
may open, and a chat is never moved onto it quietly. An operator's run that the door narrows keeps the mark, since it
only narrows.

When a stored chat comes back, who it answers to is read first, from how it opened, so a stranger's call opens nothing
and logs nothing. For its owner, the gate asks once more, from the same opening: a held chat (a visitor's, a person's,
or one opened with `default_pair_only`, which the store keeps) stored on a pair other than the default answers as gone,
a `404` with the same warning as a pair the host no longer has, while a chat only the key reaches and not held keeps
the pair it was stored on.

The door's list of the sessions it let in lives in memory, so a restart forgets it, while the sessions themselves
come back from the store. So the door asks the host about a session it didn't let in, in memory or in the store. One
the host has nowhere goes on to its handler, which answers that it is gone (a 404), and the page ends the chat with
its own words for a restart. A visitor's session the store says the door let in before is let in again, as it was
used. Any other session the host has still needs the key, so a chat opened with the key can't be resumed without it.

A session knows who it runs as (`AgentSession.Who`), and each turn sets that in the background (`TurnIdentity`, with
the user's place and the rest, in `Sessions/Streaming/TurnAmbience`). That way a pack can tell a demonstration's turn
from a real one.

*Decided in:* F109.3, F127.2, F127.4.2, FX157, F126.3.1, F199, [ADR 0117](../adr/0117-one-address-for-every-agent-call.md),
[ADR 0099](../adr/0099-the-guide-answers-without-a-sign-in-within-a-cap.md),
[ADR 0116](../adr/0116-a-showrooms-demos-can-be-tried-live-through-the-open-door.md).

Here's the main route: opening a session, and asking it something.

![A session and a message to it: the key gate, the session with its shared engine, and the turn streamed back as Server-Sent Events](diagrams/LouisAgent.Api-diagrams.svg)

These are the types involved:

![The types: a program adds the API, the handlers open a session per conversation, the turn streams in the format it picks, and the open door counts the public's](diagrams/LouisAgent.Api-interface.svg)

### 17. The skills it owns

The API is the one process that owns the agent's skills: every other host, the MCP server, Rider's server and the
terminal, opens no skills folder and asks the API instead
([ADR 0141](../adr/0141-one-process-owns-the-skills.md)). It asks through the skills routes, under `/v1/skills`,
and every answer comes from the API's own library, under its one lock. Only the agent's key opens them: they're
marked `HostKey`, so a person signed in to the web app can't reach them, even on the app's own call. A person drafts
and decides through a chat, whose routes keep the approval card and the ledger in the loop.

`GET /v1/skills` lists the approved skills with an ETag, the tag of that list. A host that sends the tag it has back
in `If-None-Match` gets a `304` and no body when nothing changed, which is how a host polls cheaply.
`GET /v1/skills/drafts` lists the drafts waiting, `GET /v1/skills/drafts/{name}` reads one with its hash, and
`POST /v1/skills/drafts` takes a draft to prove and keep, answering whether it was kept or what to fix, and whether its
script was cut off, so the host that asked records that outcome as unknown.
`POST /v1/skills/drafts/{name}/decide` approves, keeps or rejects a draft by the hash the person saw: `404` when there
is no draft and `409` when it changed since. `GET /v1/skills/{name}/snapshot` hands back the files of the version a
chat may run, the approved one or, with `?kept=` and its hash, only that version of a draft, and `404` when there is
none. `POST /v1/skills/reload` reads the folder again, for a skill changed by hand. And `POST /v1/skills/seed`, with
the seed's version, takes a newer seed in: `404` when the API has no seed and `409` for a version that isn't the
seed's.

A request's body is read with ASP.NET's own JSON defaults, as every route of the API reads one, and a reply is
written in the sessions API's snake case.

*Decided in:* FX329, [ADR 0141](../adr/0141-one-process-owns-the-skills.md).

## Structure

| File | What's in it |
|---|---|
| `Hosting/` | The API as a part of a web host (part 1, F140.2): `HostStage` (who you are, the key, files, pages, routes), `HostPart` (a part's stage and what it adds to the built host), `HostStageContext` (the host, and the API's group in the routes stage), `HostStages.UseLouisAgent` (every part run in its stage), `ApiPart` (`Api()`) and `SitePart` (`Site<App>()`, `Pages(…)`, `Routes(…)`) |
| `ApiStartup.cs` | The calls a part makes, and a host built by hand: `AddLouisAgentApi` (the services), `UseLouisAgentKey` (the key check, FX18), `MapLouisAgentApi` (every route and the admin routes) and `MapLouisAgentHostGroup` (the `/v1` group for a host's own routes), the last two refusing to map without the key check |
| `Endpoints/Info/InfoEndpoints.cs` | `/health`, `/v1/prices`, `/v1/rates`, `/v1/rates/display`, `/v1/limits`, `/v1/feeds`, `/v1/feeds/{name}`, `/v1/feeds/{name}/{id}`, `/v1/toolsets`, `/v1/model`, `/v1/roles`, `/v1/llm-profiles`: what this instance is and has |
| `Endpoints/Sessions/SessionEndpoints.cs` | `POST /v1/sessions` (`201` with `Location`; with `"stream"`, the format, refused as a 400 when unknown), `GET` and `DELETE /v1/sessions/{id}`, `GET /v1/sessions/{id}/work` (its steps from its history, without its thinking; `Sessions/Work/SessionWorkReplyFactory`, F127.4.2), `POST /v1/sessions/{id}/cancel` and `/messages` (the turn as SSE, through `TurnStream`) |
| `Endpoints/Skills/SkillEndpoints.cs`, `SkillHandlers.cs` | The skills routes under `/v1/skills`, through which every other host reaches the skills the API owns: the approved list with its ETag, the drafts, a draft with its hash, drafting, a decision by hash, a snapshot of a version to run, reload and a seed's upgrade by its version (part 17) |
| `Endpoints/Sessions/ApprovalHandlers.cs` | `GET /v1/sessions/{id}/approvals` (where each request stands, read under the turn lock), `POST /v1/sessions/{id}/approvals/{requestId}/answer` (records one answer, a JSON receipt, runs nothing), `POST /v1/sessions/{id}/approvals/continue` (the turn the answers send, as SSE, refused while a request waits) and `POST /v1/sessions/{id}/skills/{name}/decide` (a decision about a skill the agent made); each finds the chat for its caller, and a visitor's own chat gets a 403 from each |
| `Endpoints/Sessions/HeldTurn.cs` | A turn a route began, held until its stream takes it over: one that breaks before that is over before its error goes out, and any other at the latest when the response is done (part 8) |
| `Endpoints/Sessions/SessionErrors.cs` | What the sessions' routes answer when they have no session to work on: the 404 for one that isn't there for this caller, the 503 with the reason for one that can't be opened right now, and the 400 for a new one this host can't open, with the warning when a visitor isn't told why |
| `Sessions/Requests/TurnInput.cs` | What opens a turn: the person's words, or their kept answers, and the engine's stream for it |
| `Sessions/Requests/VisitorLimits.cs`, `SendMessageRequestReading.cs` | A visitor's chat held to the door's limits before a message goes any further, its 429 and its 413 (part 16), and how long a message is |
| `Endpoints/ApiErrors.cs` | The one error body every endpoint returns |
| `Site/` | A site's pages as HTML (F121): `SitePages.MapLouisAgentSite`, the one call; `SiteRoutes`, the page an address names, among the site's pages and those its areas bring through `SitePageAssemblies` (F164.1) (an address under `/admin` names none: a site's own admin page is never rendered for a search engine or listed for the guide, F142; nor does a page with `[Authorize]`, F164.1); `SitePageHandler`, the endpoint with the rendered pages it keeps; `PageShell`, the page put into `index.html`; `Cards/`, a page's own share card found by where its file is (`PageCards`, `PageCard`, F169.6); `Rendering/`, the page rendered with `HtmlRenderer` and a `HeadOutlet` (`PagePrerenderer`, `PrerenderRoot`, `RenderedPage`, and the stand-ins for navigation and scripts); `Files/`, the site's own files a drawn page reads from the web root (`WebRootFiles`, the server's `ISiteFiles`); `Places/` (F127.7, ADR 0121), every section, card and piece of the site's pages, read from those renders (`SitePlaces`, rendered once when first asked; `PlaceReader` and `HtmlTag`, plain string reading; `PlaceSearch`, word matching), which `MapLouisAgentSite` hands the engines' context for the site pack's `FindPlace`, and `SitePlaceSearch`, the open route a visitor's search asks (F164.2); `MarkupText`, the words of some markup both readers ask; `Reading/` (F126.3.3), a page as a message carries it (`PageReader`, `PageLinks`, `VisibleMarkup`, `ReadPages`, and `SitePageRoute`, the open route an eval's run asks) |
| `Endpoints/Workspace/WorkspaceEndpoints.cs` | `GET /v1/workspace/entries`, `GET /v1/workspace/file` (text within the host's `Api:Limits:WorkspaceFileBytes`, 1 MB by default; secret files listed but not readable) |
| `Endpoints/Git/Changes/GitChangesEndpoints.cs` | `GET /v1/git/status`, `GET /v1/git/diff`, `POST /v1/git/stage` · `unstage` · `discard`: the working tree and the index |
| `Endpoints/Git/Commits/GitCommitsEndpoints.cs` | `POST /v1/git/commits` (`201` with `Location`), `GET /v1/git/commits?count=` (the log across branches), `GET /v1/git/commits/{sha}` |
| `Endpoints/Git/Branches/GitBranchesEndpoints.cs` | `GET /v1/git/branches`, `GET` and `DELETE /v1/git/branches/{name}`, `POST /v1/git/merge` |
| `Endpoints/Git/GitRunner.cs`, `Output/` | The git runner, built by each git endpoint with the API's limits: as the engine's `ChildAccount` with the cleaned environment, every read through `ReadAsync` (`GitReads`), no shell, stopped after `Api:Limits:GitTimeout` (30 seconds by default), a diff with secret files' content dropped and cut at `Api:Limits:DiffCharacters` (500,000 by default); git's output parsed (`GitOutputParser` and its records) |
| `Endpoints/Routing/` | `ApiMap` (the services and every route, the `/v1` group, the JSON 404, and `MapHostGroup`, the same group handed to a host for routes of its own through `MapLouisAgentHostGroup`, F142), `RouteAccess` and `WithAccess` (who may call a route), `WithCallers` (the same on a host with accounts), `AgentKeyGate` (the key check and the 404 at an address no product lists) |
| `Endpoints/Routing/Doors/` | A host with accounts: `RouteDoors` (weighs a call against its route's mark, and finds the tenant a person's call is for), `OperatorSignIn` (whether they are the operator, which the admin routes ask too), `UnmarkedRoutes` (the log's line for a route that says nothing) |
| `Endpoints/Routing/OpenDoor.cs`, `SessionHolding.cs`, `Visitors/VisitorAddress.cs`, `Config/OpenDoorOptions.cs` | The open door (part 16): who it lets in without a key, counted per address per day, what it learns of a session it didn't let in, and its settings |
| `Endpoints/Answers/CreatedJson.cs` | A `201` with its `Location` and its JSON body |
| `Endpoints/*/…Handlers.cs` | Each route's named handler beside its `…Endpoints.cs` (sessions, info, admin) |
| `Messages/` | The API's own texts as enums (ADR 0009): errors, log lines, what the model reads (`ApiModelText`), what the user reads (`ApiUserText`, with the git tabs' answers in `ApiGitText` and approvals' in `ApiApprovalText`), and their holes |
| `Sessions/Owners/` | Who a chat answers to (part 8): `ChatOwner`, kept with the chat, the key alone, a person's id or a visitor's secret's hash; `SessionCaller`, who a request is, read once from the gate's marks and the `X-Chat-Secret` header; `OpeningOwner`, a new chat's owner, its parent's when it has one here; `FoundSession`, what a caller who asks for a chat gets: its session, nothing, or why it can't be opened right now |
| `Sessions/SessionOpener.cs` | Who opened a session when a signed-in person did: their id from the sign-in, and the tenant the gate found for the request; a session a key opened has none (ADR 0147) |
| `Sessions/Prompts/` | `TurnPrompt`, the message a turn sends the model, opened by our words asking it to carry on when the message carries on past a budget (`CarryOn`, F7.3), `PageBlock`, the page the visitor is reading, cut at the host's page length, and `AttachmentCut`, the one rule that cuts an attached text, as the prompt shows it and the session keeps it |
| `Sessions/AgentSession.cs`, `AgentSessions.cs` | One conversation (id, engine, toolsets, depth, role, place, attachments, files, history, turn lock, cancellation), and the sessions in memory, read back from the store when one isn't there (part 8) |
| `Sessions/Store/` | Where a session is kept beyond the process (part 8): `ISessionStore`, the seam; `InMemorySessionStore`; `TurnSave`, a turn's append |
| `Sessions/Store/Records/` | What is kept: `StoredSession` (how a chat opened), `StoredTurn` (a finished turn), `SavedSession` (a chat read back whole), and `UnreadableStored` with its `StoredField`, the part of a stored chat whose words don't read back |
| `Sessions/Store/Setup/` | `StoreSetup`: what a store needs made before its first call, made once and tried again after a failure |
| `Sessions/Store/Mongo/` | `MongoSessionStore`, its two collections and TTL indexes, and their records, `SessionDocument` (the chat's owner among its fields, `owner_user` and `owner_secret_hash`, so a chat read back answers to the same caller) and `TurnDocument` |
| `Config/SessionStoreOptions.cs`, `SessionStoreKind.cs` | `Api:Sessions`: `Store`, `Url` and `Retention`; a setting that can't be read stops the host |
| `Sessions/Files/SessionFileStore.cs` | F171.1: a chat's photos and PDFs, kept by name in memory for a tool to read; checks that each of a message's attachments has a name, and its files before it keeps any (a kind a model reads, the host's file size each and its total a chat, 10 MB and 20 MB by default), refusing with its reason; also keeps a file a tool hands over (`TryKeep`), under the same checks, refusing it as too large or the chat full; what core's `SessionFiles` hands a tool for the turn |
| `Sessions/Opening/` | How a session opens (part 8): `SessionRequest`, what is asked for, as one record; `SessionOpening`, its steps in order, from the identity to the engine; `LookupChecks`, a lookup agent's five checks; `ModelGate`, who may open a chat on a pair other than the default (part 16) |
| `Sessions/Streaming/` | The stream formats (F18): `ITurnStreamFormat`, the writer's seam; `StreamFormat`, the enum `"stream"` names; `StreamFormats`, which makes a turn's format; `TurnUsage`, a turn's usage computed once from the ledger; `Claude/ClaudeStreamFormat.cs`, the Claude-style events |
| `Sessions/TurnStream.cs` | A turn as the API streams it: the prompt from the message, its attachments and the page the visitor is reading (F115, ADR 0104, one block cut at `Api:Limits:PageCharacters`, 6,000 characters by default), the engine's updates as Claude-style events, a sub-session's events live among them, the usage at the end, and (F127.8) the turn's line in the turn log |
| `Sessions/Facts/` | `IChatFacts` (F7.3): the one public seam through which a library outside the API learns of a chat by its id, whether it is there and the caller's, whether it's a visitor's and its tags, as `ChatFacts`; `SessionChatFacts` answers it from the chat in memory, or from how it opened in the store, and never opens it: a chat that can't open right now still has its facts, so its waiting budget ask is kept. The sessions themselves stay the API's own |
| `Sessions/Budgets/` | `TurnWarnings` (F7.2): a budget's warning written to the log for the admin, and its words for the chat, a day's speaking of today and a chat's of the chat |
| `Sessions/Log/` | The turn log (F127.8): `TurnLogRecord`, one finished turn (when, the session and turn, who answered, the page and the part of the site, the tools it called, whether the admin's own browser had it, never what was said), and `TurnLog`, which appends it to `turns-{yyyy-MM}.jsonl` beside the ledger and reads a month back; nothing without a log folder or with the ledger off |
| `Endpoints/Admin/Overview/` | `GET /v1/admin/overview?day=` behind the admin key (F127.8): `OverviewReader` joins the month's turn log and ledger by session into `OverviewReply` (today and the month, the talks by part and by who answered, the latest twenty), costs as the ledger charged them, an unpriced one null, a period with no talks 0 and one with talks the ledger holds nothing of null, a talk marked the admin's when any of its turns was; `OverviewHandlers` reads the two files |
| `Endpoints/Admin/Sessions/` | `POST /v1/admin/sessions/{id}/mine` behind the admin key (FX207): the admin's own browser says a session it opened is theirs, and `AgentSession.FromTheAdmin` carries that into the turn log, so the overview can tell the admin's talks from visitors'; an unknown session is a 404, and one that can't be opened right now a 503 |
| `Sessions/SessionReplyFactories.cs`, `SessionCreatedReplyFactory.cs`, `Sessions/Requests/` | A session as the API shows it; how it reads the request bodies, which are shared records in `LouisAgent.SessionStream`'s `Wire/` (`CreateSessionRequestReading`: `CreateSessionRequest`, `SendMessageRequest`, `AttachmentRequest`, `PageRequest`, `ReplayRequest`), and what `replay` resolves to (`ReplayResolution`, F18) |
| `Admin/AdminGate.cs`, `AdminAccess.cs` | What a key opens on `/v1/admin` of a host without accounts (F27): the admin key, else the agent's, else closed; what it decided |
| `Endpoints/Admin/Imports/ImportHandlers.cs`, `ImportEndpoints.cs` | The packs' uploads (F55, ADR 0071), behind the admin key: `GET /v1/admin/imports` lists each with its files, `POST …/{name}/preview` and `…/save` hand the files to the pack and return its report, all in the contract's `Admin/Imports/ImportRows.cs` |
| `Endpoints/Admin/Screens/` | The packs' described screens (ADR 0086), behind the admin key, naming no pack: `ScreenHandlers` the list and a page of rows, `ScreenRowHandlers` a row's form, `ScreenActionHandlers` an action |
| `Endpoints/Admin/Prompts/PromptsHandlers.cs` | `GET /v1/admin/prompts` (CL27, ADR 0063), behind the admin key: every built-in prompt from core's `PromptCatalog` as its header says it, a `PromptRow` each (path, name, description, level by its wire name or null, the toolsets it always loads) in the contract's `Admin/Prompts/PromptRows.cs` |
| `Config/Limits/ApiLimits.cs`, `Config/Settings/ApiLimitsValidator.cs` | The API's own limits, `Api:Limits`, bound on their own and checked at start: how long an idle chat stays in memory, the longest attachment and page a message carries, the longest tag, the sizes of files, uploads and workspace files, how many places a site's search answers, how long git may run and how much of a diff is sent; handed whole to the sessions, the prompt, the routes and the git runner |
| `Config/SiteAddressOptions.cs` | Where a site lives, `Api:SiteAddress:Address`: every canonical link's host, and where a page on another host is sent; only a whole https address counts |
| `Config/AdminOptions.cs` | The admin key, `Api:Admin:Key` else `Api:ApiKey`; neither closes the admin routes. On a host with accounts it opens nothing |
| `Endpoints/Admin/AdminGroup.cs`, `AdminDoor.cs`, `AdminEndpoints.cs` | The `/admin` group the API hands out (CL57), and its door: the operator on a host with accounts, the admin key on one without; a group per library that maps on it; the API's own admin routes are the overview, the prompts, the imports and the screens |

## Configuration

The API runs inside the program that adds it, one container per demo, reached on the PC's own address.

![Where the API runs: in the demo's program in its container, reached by a browser on 127.0.0.1, reaching a model, the collector and its mounted folders](diagrams/LouisAgent.Api-deployment.svg)

It uses core's settings, including `Agent:WebReplay` and `Agent:ReplayDirectory`, which it reads through `ReplayResolution` and
`AgentOptions.KeepsRecordings`. On top of those:

`Api:ApiKey` is required on every `/v1` route except the open ones: the prices, the rates and their display, the
feeds and a site's search of its places. Without it, the API
refuses to start, unless `Api:Auth` is `off` and the host has no accounts. `API_PORT` is the host port in Docker, bound to `127.0.0.1`.
`GIT_AUTHOR_*` and `GIT_COMMITTER_*`, in the container's environment, are who commits and merges from the web app are made
as. Outside Docker,
`ASPNETCORE_URLS` and `ASPNETCORE_ENVIRONMENT` matter too: an unpublished `dotnet run` only serves the web app in
`Development`.

`Products` names the products the host serves, by id, and is empty unless a program fills it (part 1). Each has:

| Key under `Products:{id}` | Means |
|---|---|
| `Hosts` | The host names the product is reached at, without scheme, port or path; an IPv6 address in square brackets |
| `Identity` | The agent the product's chats are with; unset, none named |
| `Toolsets` | The toolsets its chats may use |
| `Audience` | `customers`, the default, or `operator` |
| `Tenant` | For the operator's product, its one tenant |
| `OpenTenant` | For a customers' product, the tenant a new account joins, when it has one |

An id and a tenant are lower-case letters, digits and dashes, 64 at most, which is the room the accounts' database has
for one. The start refuses a longer one, a product with no address, an entry that isn't a host name, one address on two
products, an operator's product with no `Tenant` or with an `OpenTenant`, a customers' product with a `Tenant`, and an
`OpenTenant` that is the `Tenant` of a product for the operator. Today the address and the tenants are acted on, the
tenants by the accounts ([how a new account joins one](LouisAgent.Accounts.md#4-the-product-and-the-tenants)).
`Identity` and `Toolsets` are read and checked, and nothing else reads them yet.

On a host without accounts the admin routes use `Api:Admin:Key`, or `Api:ApiKey` when that's not set; on one with
accounts, `Accounts:Operators` says who opens them. `Api:Sessions:Store` keeps sessions in `memory`, the default, or in `mongo`, the MongoDB `Api:Sessions:Url` names, for `Api:Sessions:Retention` after their last
message; a value that can't be read stops the host as it starts. As the skills' owner it reads core's
`Agent:SkillsDirectory`, its live skills folder, and `Agent:SkillsSeedDirectory`, the seed planted into it once.
[SETUP](../SETUP.md) has the full list.


## Extending it

The steps are in [Change the API](../guides/change-the-api.md). In short: a new endpoint goes in its concern's
`*Endpoints.cs`, with a `Map…` extension, mapped from `ApiMap.MapApi` under `/v1`. It needs the key unless it's marked
open on purpose, and the route golden is written again. It also says who may call it on a host with accounts,
`.WithCallers(RouteCallers.Member)` for a customer's own, and `RouteDoorsTests` fails until its table has it. Use the
endpoint's `GitRunner` for git, and `ApiErrors.Result` for errors, in Claude's error shape.

A new session option goes in `CreateSessionRequest`. New stream content goes through `ITurnStreamFormat` (its Claude
format is in `Sessions/Streaming/Claude`), so every client sees the same event shapes; new events are added, never
changed. And anything that changes how the agent behaves belongs in core, not here.

## Tests

The tests are in `src/tests/hosts/LouisAgent.Api.Tests`. They cover the sessions' toolsets, the default, unknown
names, the depth and the lookup agent's toolsets, shared engines with separate histories, roles, a role opening only at its own
level, and a sub-session with no role getting none. The model client in these tests is never called.

For the session store, `StoreSetupTests` hold that a crowd of callers shares one attempt, that a failure reaches each
of them and is tried again once, and that a caller who gives up doesn't end it for the rest.
`MongoSessionStoreIndexesTests` hold the same on the store itself, with a database that is away and comes back. That
database is `MongoStandIn`, so they need no MongoDB. What the store keeps is tested on a real one, in
`LouisAgent.Api.IntegrationTests`.

For the routes, `ApiRoutesSnapshot.json` pins every route, its method and who may call it, and `ApiRouteRuleTests`
checks ADR 0039's rule on that table. `RouteDoorsTests` holds who a call is taken for on a host with accounts: the
person, the key or a visitor, whatever else the call brings. It also walks every route of the API, the evals and the
budgets as six callers, against the table of who may call what, and fails on a route without a mark. `RunningRoutesTests`,
in `LouisAgent.Api.IntegrationTests`, walks a running host with real accounts, `/account` among its routes, and
`DemoRoutesTests` asks the coding demo's program, whose site adds files and pages. The in-memory host, `ApiTestHost`, runs the key gate
(`AgentKeyGateTests`), a session's `201` (`SessionCreatedTests`), and the git resources in a temporary repository
(`GitResourceTests`).

For the site's pages, `PagePrerendererTests` draw a sample page, and `PageShellTests` fill the code-review site's real
`index.html`. `SitePagesTests` ask the test server for a page, a section, a page with no description, one that throws,
and an address with no page. They check that a section's canonical link names its page, that with no site address it
comes from the request's own, and that with `Api:SiteAddress:Address` a page on another host is sent there while a file and an
API route are not, and that a page whose card is in the web root names it, at a section's address too, while a page
with none wears the site's own. `PageCardsTests` hold where a card is looked for, and that a picture with no words, the
root and a page with neither file have none. `SiteAddressOptionsTests` hold which settings count as an address. `SitePlaceSearchTests`
hold the search: a word finds its places, a word too short finds none, and the route is open. `PlaceReaderTests` hold
how a place's words are read.

For the site's own files, `WebRootFilesTests` read a file back from a temporary web root, find one with a space in its
name by that name, and find none where there is no file, and `PagePrerendererTests` draw a page that shows a file's text from the web root it was given.
`SiteFilesOnTheHostTests` start a test server whose web root holds a published run, with the public evals among the
site's areas, and check that `/evals` and a conversation's deep link answer with the run in the page, and that the
run's file answers as JSON.

A streamed turn is still checked by hand, in the browser.

*Decided in:* CL20, F121.

## Limits and plans

Sessions survive a restart on MongoDB; the rest of the session's state, its lifecycle and its context building, is
the [session architecture](../specs/SESSION_ARCHITECTURE.md). A sub-session whose parent was dropped from memory still
finds its parent in memory only. Azure's free DocumentDB tier has no backup, so a session lost there is gone.

A usage API over the ledger (`/v1/usage` endpoints, `/v1/estimates`) is
[F11](../features/F11-usage-tab-and-reconciliation.md) and [F6](../features/F06-estimates.md); the budgets and their
errors are [LouisAgent.Api.Budgets](LouisAgent.Api.Budgets.md).
Settings per role and per session are [F10](../features/F10-route-settings.md).

## Related docs

[How the agents and endpoints talk](../AGENT_COMMUNICATION.md) · [LouisAgent.CodeReview](../../../demos/louis-agent/docs/projects/LouisAgent.CodeReview.md) ·
[Architecture § HTTP API](../architecture/05-building-block-view.md#http-api-and-web-app)

---
[Projects](README.md) · Previous: [LouisAgent.Acp](LouisAgent.Acp.md) · Next: [LouisAgent.CodeReview](../../../demos/louis-agent/docs/projects/LouisAgent.CodeReview.md)
