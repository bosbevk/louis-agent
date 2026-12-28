# LouisAgent.Web.Accounts — design

> **Kind:** Razor library (`net11.0`, runs in the browser) · **Path:** `src/web/LouisAgent.Web.Accounts/` ·
> **References:** LouisAgent.Web, LouisAgent.Accounts.Contracts, Microsoft.AspNetCore.Components.Authorization ·
> **Used by:** a site that has accounts, each naming `.Accounts(layout)` among its areas: LouisAgent.Starter,
> LouisAgent.CodeReview
> **Also shows:** `component`, `sequence`

![The account pages, and their parts: the pages, the client and passkeys](diagrams/LouisAgent.Web.Accounts.svg)

## Purpose

This library is everything the browser does for accounts. It has the pages for signing in, registering, confirming
an email, resetting a password and editing your profile, with their forms and sections. It also has the client that
talks to the API's `/account` routes, the words, the styles and the passkey script.

It sits apart from the framework's web on purpose. A site that has accounts references it and names it among its
areas, `.Accounts(typeof(AccountLayout))`, just as its API references `LouisAgent.Accounts`. That one call
registers the services (through `AddLouisAgentAccounts()`), brings the pages to the site's router
(`AccountLibrary.Assembly`), and names the layout the pages draw inside and the part that asks whoever runs the host
for their second step. A site without accounts ships none of
it, and its chat header simply draws the guest's menu, through the one seam `LouisAgent.Web` keeps for that. The
server side is [LouisAgent.Accounts](LouisAgent.Accounts.md).

The rest of this doc walks the library from the bottom up: the client that talks to the API, the seam the
framework keeps for the chat's menu, the pages, the operator's sign-in, passkeys, two-factor, and the words and styles.
It ends with the folders, to look things up, the tests and what is still missing.

*Decided in:* CL30, F127.6, [ADR 0089](../adr/0089-the-account-client-is-a-library-a-site-opts-into.md).

## How it works

The profile page is a good example of how the pages are put together. It's one page with a section for each kind of
change, and each section asks the account API for its own data.

![The profile page holds a section for each change, hands each the person signed in, and the last says back when the account is gone](diagrams/LouisAgent.Web.Accounts-components-profile.svg)

### 1. The client

`AccountApi`, in `Client/`, talks to the API's `/account` routes, both Identity's and ours. Every call is marked as
the app's own with `X-Requested-With`. That marker is what lets a signed-in person's cookie count instead of a key.
When the API says no, the client throws an `AccountApiException` carrying the route's `AccountProblem`. Two refusals are
told by their name, with `AccountProblem.Is`: `SecondStepNeeded`, when an operator's sign-in may not or no longer change
their second step, and `NoProductHere`. A server error names neither. An answer that holds nothing where something was
promised is no answer, like one that isn't JSON.

A person can belong to several tenants, such as two households. `ReadTenantsAsync` gives their own for this product and
says which one they are in, and `ChooseTenantAsync` picks another. The two pages about homes and companies call them,
and so does `OwnTenants`, in `Client/Tenants/`. It reads the list once for each person who signs in, for the parts that
show the name of the one they are in and whether there are more. Before that read, after one that failed, and once
somebody else signs in, it says nothing.

The client also copes with a host that has no accounts at all. Such a host doesn't map `/account`. The API's own
site answers an address it doesn't know with its page and a 404, which the client reads as nobody signed in and no
accounts, and the providers' refusal shows no providers. A host that serves only the web app, such as the WebAssembly
project's own development server or a static host, answers every address with its page and a 200, as Blazor's
hosting guide asks of it. The account routes always answer JSON, so the client treats a reply that isn't JSON the way
it treats the 404: nobody is signed in, the instance has no accounts, and it offers no sign-in providers. The login
page then draws without an error, instead of failing on a page it tried to read as JSON. Any other refusal, such as a
server error, says nothing about accounts, so the client never takes it for "no accounts". One 404 says the opposite: a
host with accounts, asked at an address of none of its products, answers `NoProductHere`. There are accounts then, and
nobody is signed in, so no key is asked for, none goes along, and nothing of the admin is drawn.

`AccountState` is the one truth about who's signed in. The pages, the menu and Blazor's `AuthorizeView` (through
`CookieAuthenticationStateProvider`) all follow its `Changed` event. Its `Loaded` says whether what it holds is what
the API last said. A read that gets no answer sets it to false and throws nothing, so a page goes on, as for a guest
when nobody was known yet, and the next part that asks reads again. Reads can overlap, and somebody can sign out while
one is going. The state then keeps whatever was begun last, and lets go of an older answer that comes in after it.

The state is also where the old keys leave the browser. A host without accounts can ask for a key, one for its chat and
one for its admin, and the browser keeps both. Once that host has accounts, a sign-in does what the keys did, and they
have no more use. Every way to learn that there are accounts ends in the state, whichever page opened first, so the
state has the store forget both right there. A store that reads the browser later doesn't bring them back either. Some
pages ask nothing of the accounts: the ones for registering, confirming an email and a forgotten password, a landing
page that only draws the arrival notice, or a page that only calls the API. For those the accounts' own frame
(`AccountFrame`), the notice and the API's client have the accounts read, but only when the browser still keeps a key,
so a visitor without one costs no extra call. A host without accounts keeps its keys, and so does one that gives no
answer, since nothing is known then. The calls of the web's client carry no key until it's known that there are no accounts.

`AccountServices.AddLouisAgentAccounts()` registers all of this, plus the seams the framework's web asks, plus the
English `AccountText`, unless the site registered its own words first.

### 2. The seams the framework keeps

The framework's web declares two interfaces that this library fills in. The first is `IAccountMenu`, next to its profile
menu. It asks: are there accounts, who's signed in, which home or company are they using, do they have more than one,
is the way to the admin shown, and what are the labels. It also gives the whole sentence that names where they are,
"You're using X.", and none while the name isn't known. It offers load, changed and sign out. This library implements
it, in `Client/Menu/AccountMenu`, over the state, the client, the person's own tenants, the access below and the words.
A read that fails shows nothing and is tried again the next time a part asks. A sign-out that gets no answer signs
nobody out, and the menu has no place to say so, so it takes the person to their profile, which does.

The second is `IAccountAccess`, in the web's `Access/`, about what a person may do here. `AccountAccess`, in `Access/`,
answers its four questions from what the API says of the person:

- **Is their choice gone?** When a home or company is taken away from somebody, the server refuses their next call as
  one that isn't found. The web can't see why from that, so it asks here, and `AccountAccess` reads `/account/me`
  anew. Signed in with none chosen means that the choice is gone. Nothing more is then sent from the page, and the
  person goes to `/choose`, loaded fresh in the old page's place, so nothing they had written goes along. In any other
  case, an answer that didn't come among them, the page stays as it was. Calls that were refused together share one
  question. An API that turned out to have no accounts isn't asked again for this.
- **May they see what belongs to the host?** The workspace's git, its files and the models' profiles answer only the
  operator on a host with accounts. A view asks this to know whether to show itself. It's yes for the operator once
  their second step is done, yes for everybody where the API has no accounts, and no while it isn't known.
- **What stands between them and the admin?** With accounts, a sign-in opens the admin and no key does. The answer is
  an `AdminDoor`, read from the `operator` field of `/account/me`. `ready` is `Open`, and `second-step-needed` is
  `SecondStep`, which means that the operator still has to give theirs. A person without the field gets `NotThere`, and
  so does a guest: to them the admin reads as pages that don't exist. An API without accounts leaves the admin to its
  key (`Key`). Before the first answer, and after a read without one, it's `NotKnown`, and nothing of the admin is
  shown. The menu shows the way to the admin on `Open`, `SecondStep` and `Key`. A second step grows too old after a
  while, also while an admin page is open. The API then refuses the page's next call, the web asks here anew, and
  `AdminDoorChanged` says that the answer is another one. A tab that was already open when its host got accounts learns
  of them the same way: after a refused admin call, an API that had no accounts is asked again whether it has them.
- **What should the page say on arrival?** After a change, the next page says once where the person is now. The old page
  leaves a note in the tab's own storage (`TenantChangeNote`), which says only how it happened: they switched, or it
  happened by itself. The name always comes from the API. Reading the notice takes the note away, so a reload doesn't
  say it again, and so does signing out. The framework's `ArrivalNotice` draws the words.

Somebody who comes back later, or signs in through a provider, with several and none chosen meets the same first
question: the chat's first call isn't found, and they go to choose.

Without this library, the menu holds `NoAccounts` and the web `NoAccountAccess`, each a Null Object (a stand-in that
does nothing). The guest's menu is drawn with its way to the admin, which has its key, everything the host shows may
be seen, and nothing is asked of the API. This
is the Separated Interface pattern from Fowler: the interface lives where it's needed, the implementation lives where it
exists. That way the dependency points the same way the libraries ship.

### 3. The pages

The pages, in `Pages/`, are framework pages on `AccountFrame`. That frame draws inside the layout the site named in
`.Accounts(layout)`, which the area builder keeps in `SiteFrames.Account`. It is the same Bridge the admin's frame
uses: a page's layout is fixed when it's compiled, and a page in the framework can't name a layout in a site. `AccountShell` is the frame itself: one centred card
with the site's brand. `AccountFrame` is also what has the accounts read while the browser still keeps an old key,
as part 1 tells. The page is drawn meanwhile and never waits for the answer.

The forms (`Components/`) and the profile's sections (`Components/Profile/`, `Passkeys/`, `TwoFactor/`) each do one
thing over the client. The sign-in buttons for Google and the other providers draw each provider's own logo
(`Components/Providers/`). When something goes wrong, they say so in the site's own words, through `AccountErrors`, a
switch on Identity's codes. And after every write, they read again, so what you see is what's really stored. Somebody
with more than one home or company also reads at the top of their profile which one they're using, with a link to
switch, for a site that has no chat to switch from.

The sign-in page takes an address to go back to, in `?returnUrl=`. `SafeReturn` checks it before it's followed: a
page of this site is, and anything else becomes the site's home. The server holds the same rule for its own redirects
(`LocalPath` in [LouisAgent.Accounts](LouisAgent.Accounts.md)).

A provider's sign-in ends at the API, which may send the browser back to this page with a word in the address
(`LoginQuery`, in the contracts). With `?failed=`, `ProviderNotice` says over the usual form why it stopped: the
email already has an account, the provider doesn't prove the email, or it simply didn't work. It names the provider by
the label the API lists, never by the word in the address. A provider the API doesn't list is spoken of without a
name.

With `?step=code`, the second step is left, and the page shows `ExternalCodeForm` alone. The cursor starts in its one
box, and the code goes to `POST /account/external/code`. On a yes the person goes on to where they came from. A no is
said in words about the code, since there's no password on this form to be wrong. Someone already signed in is normally
sent on from this page, but not while a code is asked for. Somebody signed in who is in no home or company yet goes to
`/choose` first, and the page they were going to goes along in the address.

Two pages, in `Pages/Tenants/`, are about which home or company a person uses. `WhichOnePage`, at `/choose`, lists their
own by name, and one press picks one. Nothing is picked beforehand, and the one they are in now says so. For somebody
who switches, a line says that their other open tabs change with it. Pressing the one they are in takes them back and
changes nothing. While a pick is on its way every row is off, and the pressed one says that it's
opening. The next page is then loaded fresh, so nothing of the one before stays on the screen. Somebody with only one
goes straight in without seeing the list. When the one they picked was taken away in the meantime, the page says so and
shows what is left, with the cursor on the first row.

`NoAccessPage`, at `/no-access`, is for somebody with none. It says whom to ask and which email to give them, and never
why or for what. *Try again* reads the list anew: one that was given meanwhile opens, and several are picked from. Both
pages offer to sign out, and that leads to the sign-in page, where another account can be used.

*Decided in:* [ADR 0042](../adr/0042-the-web-shows-the-live-results.md).

### 4. The operator's sign-in

Whoever runs the host gives a second step before the admin opens. Until they have, the framework's admin draws
`OperatorSignIn`, in `Components/Operators/`, in the place of the page they asked for. The area names it, so the
framework's web never has to know it. An ordinary sign-in stays as it is, and only the admin asks for more.

The operator is already signed in, so the form names their account and asks for the password again with a code from
their app. A passkey does it in one press, and an account without a password goes through its provider. Once the second
step counts, `AccountState` knows it, the admin's door changes, and the page they wanted draws by itself, with the focus
on its heading. An operator whose account has no second step reads how to set one up, with a link to
[the guide](../guides/spawn-a-site.md#become-the-operator).

A recovery code signs in but is no second step. It does let the operator set a new one up, for as long as the host
allows (`Accounts:RecoveryMaxAge`). The API alone knows whether a sign-in may still do that, so the page asks it, and
shows `OperatorSetUp` on a yes. That offers an authenticator app or a passkey, with the profile's own two sections, and
says first how long the old app and its recovery codes go on working (part 6). The app's button asks for a new key with
each press, so it also helps when a key didn't arrive or no longer counts. When it's done, one button leads back to
signing in with the new step.

When a part fails, the set-up asks the API whether this sign-in may still change the second step. Only a refusal named
`SecondStepNeeded` means that the time has run out, and then the page says so and starts again at the sign-in. After any
other failure the person stays where they are and can try again.

*Decided in:* [ADR 0147](../adr/0147-one-account-many-tenants-the-host-names-the-product.md).

### 5. Passkeys

Passkeys live in `Components/Passkeys/` and `wwwroot/js/passkeys.js`. The script is a module with three functions,
which the two components import through `JsModule` (`Scripts/AccountScripts` names its path). They pass the API's
options to `navigator.credentials`, and hand the browser's credential back, untouched. A browser without the parsing
helpers just doesn't see the form. `PasskeyList` tells whoever draws it when a passkey was added (`OnAdded`) and when
adding one was refused or got no answer (`OnFailed`), which the operator's set-up goes by.

*Decided in:* CL31.

### 6. Two-factor

Two-factor lives in `Components/TwoFactor/` and `Client/TwoFactor/`. It shows the key as text, plus an
`otpauth://` link with the site's host as the issuer (`OtpAuth`). The sign-in form has one second box for it, and so
does the form after a provider's sign-in. Both read it the same way (`SecondStep`): digits are the app's code, and
anything else is a recovery code.

On the profile, `TwoFactorSection` turns the app on and off and gives new recovery codes. The operator's set-up draws
the same section with `IsStartingOver`: it then shows a new app's key at once, and that app takes the old one's place
only with its first code, which also brings the new recovery codes. Whoever stops before that keeps the old app
([what the API does](LouisAgent.Accounts.md#9-two-factor)). It offers nothing to change after that. The section tells
whoever draws it when the first code turned the app on (`OnTurnedOn`), and when a change was refused or got no answer
(`OnFailed`).

### 7. Words and styles

The words are `AccountText`, in `Text/`, in English. A site can register its own copy before
`AddLouisAgentAccounts()`, in its own language, as Puls does with its Afrikaans in its own repository. The words about
homes and companies are in it too, so a site with another kind of customer says "practice" or "farm" instead, and so are
the operator's. A word names no time that a host can set, such as how long somebody is locked out.

This library has no styles of its own. The card (`AccountShell`), the form boxes, the notices and the buttons are all
controls of the framework's web, each with its styles beside it there. The build scopes and bundles them, so a site
lists none of them, and colours only ever come from variables.

None of those sheets draws a surface itself. The card is a pane, a box you type in is a field, the main button is a press
and the second one a quiet press, each included from the framework's surface tool
([the framework's web](LouisAgent.Web.md)). So the account pages wear whatever theme the site's page wears, and on
a site that names no theme they keep the site's own colours.

*Decided in:* CL58, [ADR 0094](../adr/0094-a-components-styles-sit-beside-it.md).

![LouisAgent.Web.Accounts: what a site uses, and what the library uses in the framework's web](diagrams/LouisAgent.Web.Accounts-diagrams.svg)

![The profile menu: with no accounts it shows the guest's menu, otherwise it asks /account/me and shows the person](diagrams/LouisAgent.Web.Accounts-diagrams-2.svg)

These are the types involved:

![The types: one area adds the pages, a client for the accounts API, the state every page reads, and the framework's account corner filled in](diagrams/LouisAgent.Web.Accounts-interface.svg)

## Structure

The place to look a file up.

```
src/web/LouisAgent.Web.Accounts/
├── AccountArea.cs       # .Accounts(layout), the area a site names
├── AccountLibrary.cs    # the assembly a site's router lists
├── Access/              # AccountAccess, what the web asks about what a person may do
├── Client/              # AccountApi, AccountApiException, AccountProblem, AccountState, CookieAuthenticationStateProvider, AccountServices;
│                        # Errors/ (AccountErrors), Navigation/ (SafeReturn), TwoFactor/ (OtpAuth, SecondStep), Menu/ (AccountMenu),
│                        # Tenants/ (OwnTenants, TenantChange, TenantChangeNote)
├── Components/          # ProviderButtons, ProviderNotice, LoginForm, ExternalCodeForm, RegisterForm;
│                        # Profile/ (details, email, password, set password, linked logins, delete), Passkeys/ (list, sign in), TwoFactor/ (section),
│                        # Providers/ (ProviderBrand, ProviderLogo), Operators/ (OperatorSignIn, OperatorSetUp)
├── Layout/              # AccountFrame, on SiteFrames.Account
├── Pages/               # login, register, confirm-email, forgot-password, reset-password, profile; Tenants/ (choose, no-access)
├── Scripts/             # AccountScripts, the passkeys module's path named once
├── Text/                # AccountText
├── _Imports.razor
└── wwwroot/js/          # passkeys.js, a module served at _content/LouisAgent.Web.Accounts/js/passkeys.js; no site lists it
src/tests/web/LouisAgent.Web.Accounts.Tests/   # the same folders; AccountTestContext scripts the API
```

## Tests

The tests are in `src/tests/web/LouisAgent.Web.Accounts.Tests`. The client's logic runs on plain NUnit: the error
words, the return address, the authenticator link and the second step. The components and pages run on bUnit, over
an API the test scripts (`AccountTestContext`, which keeps every request). The passkey components run on bUnit's JS
interop in strict mode. `AccountMenuTests` covers the menu's real side, and `AccountAreaTests` the area a site names.

`Access/` holds what a person may do, over `TenantsHost`, one load of a page whose API answers a test changes as it
goes. `ChoiceGoneTests` hold when somebody is taken to choose and that it happens once, `MaySeeHostTests` who may see
what belongs to the host, `AdminDoorTests` what stands before the admin for each person and when the menu shows the way
there, and `ArrivalNoticeTests` what the next page says. `KeptAdminKeyTests`, in `Access/Keys/`, hold that the old keys,
the admin's and the chat's, go once there are accounts, for each way into a site, that they stay without them, and that
no call carries one.
`WhichOnePageTests` and `NoAccessPageTests` hold the two pages, and `Components/Operators/` the operator's sign-in and
set-up. `AccountStateTests`, in `Client/`, hold which answer is kept when two reads overlap.

The framework's own rule tests, in `LouisAgent.Web.Tests`, read this library too. They check that it names no
site, that its Razor holds no code, that its styles hold no fixed colour, and that every passkey call is in its
script.

## Limits

The authenticator key shows as text and a link, with no QR code to scan. A passkey can be added and removed, but its
name can't be changed after it's made.

The old keys go once a page of the site learns of the accounts, and every account page does. A site's own page
outside `AccountFrame` that asks nothing of the accounts, calls no API and draws no arrival notice leaves them where
they are, unused, until a page that does. An API that gives no answer leaves them too, until the accounts are read
again, at the latest when the next such page loads.

## Related docs

[LouisAgent.Web](LouisAgent.Web.md) · [LouisAgent.Accounts](LouisAgent.Accounts.md) ·
[Change the web](../guides/change-the-web.md) · [ADR 0084](../adr/0084-every-site-is-built-on-the-frameworks-web.md) ·
[ADR 0089](../adr/0089-the-account-client-is-a-library-a-site-opts-into.md)

---
[Docs index](../README.md) · Related: [Projects](README.md) · [Plans](../plans/README.md)
