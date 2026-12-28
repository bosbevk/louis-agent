# LouisAgent.Accounts — design

> **Explanation.** How the framework's accounts work: who a person is to a site, which tenants they belong to, how they
> sign in and what the browser app reads. **Elsewhere:** why in [ADR 0087](../adr/0087-identity-is-the-identity-server.md)
> and [ADR 0147](../adr/0147-one-account-many-tenants-the-host-names-the-product.md); how to change the web in [Change the web](../guides/change-the-web.md).
> **Kind:** host (a library, ASP.NET Core Identity) · **Path:** `src/hosts/LouisAgent.Accounts/`
> **Also shows:** `component`

![Accounts, and their parts: ASP.NET Core Identity, our routes beside it, the tenants, and the operator](diagrams/LouisAgent.Accounts.svg)

## Purpose

Puls's chat spends the API key, so a public site needs to know who's asking. `LouisAgent.Accounts` is the
framework's answer: sign-in, registration and a profile, on ASP.NET Core Identity.

A person has one account, whichever of the host's products they come to. What they work in is a **tenant**: a
household, a company, or whoever runs the host. A person can belong to several, and each time that is a row, a
**membership**, not another account. A second company is just another row too, not another deployment.

A demo's program calls three methods beside the API's, and the framework's web draws the pages.
`LouisAgent.Accounts.Contracts` holds the records the browser reads and sends, just as `LouisAgent.Api.Contracts`
does for the API. Three programs turn accounts on today: Puls's API, the coding agent's API and the starter's API.

The rest of this doc starts with the three calls a program makes, then follows a person through Identity's routes and
ours, the cookie, the product and the tenants, the agent's key gate, confirming an email, the three ways to sign in that aren't a
password, mail and storage. It ends with the files, the settings and the tests, to look things up.

*Decided in:* F61.2, [ADR 0045](../adr/0045-typed-answers-and-a-shared-contract.md).

## How it works

A program names the accounts as one part of its web host, `.Accounts(AccountsOptions.From(builder.Configuration))`, which reads the host's `Accounts` section, among the
others in `AddLouisAgent`. The part lives in `LouisAgent.Accounts.Hosting`, a small bridge between this library,
which references no engine, and the API, whose stages it runs in. It does what three calls did by hand, each in its
place:

```csharp
services.AddAccounts(options);       // while AddLouisAgent runs: Identity, the product, the cookie, its keys, the database
app.UseLouisAgentAccounts(runner);   // the who-you-are stage: check the keys' folder, migrate, then the product, who the cookie says, what they may do
app.MapLouisAgentAccounts();         // the routes stage: /account/*, Identity's routes and ours
```

The `runner` is the user that whatever the agent starts runs as, `Agent:Scripts:RunAs`. The part takes it from the
agent's own settings, and the accounts need it for one question about the sign-in keys (part 3).

The who-you-are stage runs before the API's key stage, whatever order the program names the parts in, so the key
check reads the person the cookie names. Without `Accounts:SqlUrl`, each quietly does nothing: one warning, no
accounts, no `/account` route. With it, here's what you get.

Accounts belong to products, so a host that turns them on has to name at least one in its `Products` section
([what a product holds](LouisAgent.Api.md#configuration)), or it stops before it touches the database. Under
`/account`, an address no product lists gets a 404, whoever calls, and that is asked first, so such a request
reaches no database either. The 404 says one thing, `NoProductHere`: the host has accounts, and no product at this
address. The web goes by that, since without accounts it would ask for the admin's key. Which addresses there are, it
doesn't say. The same part refuses a start with accounts on and the API's door for visitors open
(`Api:Door:Identities`): a host has one or the other. That check lives in `LouisAgent.Accounts.Hosting`, so it comes
before the database is touched. A program that wires the accounts and the API by hand doesn't pass there, and is
stopped by the API's own key check instead (`UseLouisAgentKey`), which asks the same.

### 1. Identity is the identity server

Identity's routes under `/account` are Microsoft's own: `register`, `login?useCookies=true`, `confirmEmail`,
`resendConfirmationEmail`, `forgotPassword`, `resetPassword`, `manage/info` and `manage/2fa`. A person can't sign in
until they've clicked the link in the confirmation mail.

Signing in gives a cookie and nothing else. Microsoft's routes can also give a bearer token, for an app that can't keep
a cookie, and Identity has a route that renews one, `refresh`. A host here has no tokens, so `AccountRoutes` leaves that
route out: a request for it gets the answer of any address that isn't there. It does so with a mark on the route that
tells ASP.NET Core to match no request to it, since `MapIdentityApi` maps its routes all together. The other place where
Identity would give a token is a sign-in that asks for no cookie, and the filter below refuses that one.

Before any route under `/account` runs, one filter looks at what the request carries: `Endpoints/AccountRequestGuard`,
on the whole group, Identity's routes and ours alike. Only the request decides, and no account is looked at, so its
answer says nothing about who has an account. It is always a 400 that names the field and says what is wrong with it,
in the same words on every route.

The first thing it asks is whether what the route can't do without is there. Registering, signing in, a forgotten
password, a reset and a confirmation sent again all need an email address, and one that is empty or only spaces is none.
Registering and signing in need a password, a reset needs its code, a passkey needs its credential, and a new
authenticator app its proposal and its first code. What a route can
do without stays its own affair: `manage/info` with no new address says who the person is, and a passkey's options are
given without an address too. An empty password, or a missing new one, is there for Identity's own password rules to
answer. A body that leaves one of Identity's own required fields out altogether never gets this far: ASP.NET Core can't
read it, and answers a 400 with nothing in it.

The second is that a sign-in asks for its cookie: `useCookies=true` for one that outlasts the browser, or
`useSessionCookies=true` for one that ends with it. Without either, the answer says so before the password is looked at,
so no failed try is counted and no recovery code is used up.

The third is that an email address is at most 256 characters. That is no setting but a fact of the database: Identity
makes the columns that hold an address that wide, and `LouisAgent.Accounts.Tests` holds the number to the model's own.
An address is kept as it was typed and once more in the upper-case form Identity looks people up by, and both have to
fit. An address that has no such form, because of a character .NET can't normalize, is refused here too.
`Endpoints/Addresses/AddressLimit` knows both, and the provider's callback asks it as well, since the address there
comes from the provider and not with the request. A browser that follows a link with such an address in it lands on the
web's page, failed (part 6), and one that comes from a provider goes back to the sign-in page (part 7).

Where an account is to get an address, the characters in it matter too: on registering, on asking to change it, on the
link that makes the change, and in the provider's callback. The address becomes the account's user name as well, and
Identity allows only some characters in one, by its own setting `AllowedUserNameCharacters`. A change is two saves, the
address first and the user name after, so an address the second would refuse is refused before the first. The other
routes take such an address, so whoever has one can still ask for a new password.

Two people can ask for one address at the same moment. Identity looks whether it is free and saves after, so the
database's own unique index has the last word, and `Store/AccountUserStore` turns its refusal into the answer somebody
gets who came later: the address is taken.

*Decided in:* [ADR 0087](../adr/0087-identity-is-the-identity-server.md).

### 2. Our routes beside them

A few routes are ours, in `Endpoints/AccountHandlers`, as named static methods. `GET /account/me` gives the
`AccountInfo` the profile shows. `PUT /account/profile` changes the display name. `POST /account/logout` signs out.
`DELETE /account` lets a person delete their own account, as POPIA asks. And `GET /account/providers` lists the
sign-in providers this instance has keys for. Two more, in `Endpoints/Tenants/TenantHandlers`, are for choosing a
tenant: `GET /account/tenants` and `PUT /account/tenant` (part 4). And two, in
`Endpoints/TwoFactor/AuthenticatorHandlers`, put a new authenticator app in the old one's place:
`POST /account/authenticator` and `POST /account/authenticator/confirm` (part 9). Each route says who
may call it, as the API's do: anyone, or whoever is signed in. Identity's own get theirs from whether Identity asks for
the sign-in there. The whole table is pinned in `AccountsRoutesSnapshot.json`.

*Decided in:* [ADR 0051](../adr/0051-flat-conditionals-and-named-endpoints.md).

### 3. The cookie

The cookie (`Config/AccountCookies`) is HttpOnly, SameSite Lax, secure wherever the request is, and lasts 14 days,
sliding. It names no domain, so a browser sends it back only to the address it came from. A call without it gets a
401, never a redirect.

A sign-in belongs to one product. As a person signs in, the product they are at is written in the sign-in's own notes
(`SignInNotes` in the contracts), which ASP.NET Core seals inside the cookie beside the person. On every request the
host compares that note with the product the address names. When they differ, or there is no note, nobody is signed in
and the cookie is cleared. So a person with two products signs in at each of them, with the same account.

That check comes before Identity's own and never instead of it. Identity's looks at the account again every half hour,
and ends the sign-ins made before a password was changed.

One thing follows for whoever runs a host. The note holds the product's id, so when a product gets another id, the
people signed in there have to sign in again.

**The keys behind it.** ASP.NET Core protects the cookie with keys it makes itself, and a new one takes over every 90
days. A host reads a cookie only when it has the key the cookie was made with. So the keys have to outlast the
program, and every copy of the program has to read the same ones. `Accounts:SignInKeysDirectory` names the folder they
are kept in (`Config/SignInKeys`). With it, a restart signs nobody out, and somebody who signed in at one copy is signed
in at the other. The keys also belong to the program by its name, not by the folder it runs from, so a program that
moved still reads them.

Think of that folder as the key to the front door: only the app itself may reach it. The start makes it when it isn't
there, on Linux with mode 700, which means its owner reads it, writes in it and goes into it, and nobody else. Then
`Config/SignInKeysGuard` asks about the user that whatever the agent starts runs as
([ADR 0141](../adr/0141-one-process-owns-the-skills.md)). It runs four small checks as that user: does it own the
folder, can it read it, write in it, go into it? Owning counts, since an owner can always open a folder to itself. The
host starts only when each check answers no. A check that fails counts as a yes, and so does one that answers too late.

A good lock on the door doesn't help when somebody can swap the door. A user who may write in the folder above the
keys' can move the keys' folder away and put its own there, with a key it made itself. The app reads that key the next
time it looks, and then takes every cookie sealed with it. So the start asks about each folder on the way too
(`Config/Folders/FolderOnTheWay`): does that user own it, or write in it? One yes stops the start, and the error names
the folder to change. A link on the way counts twice, by the folder it lies in and by the folders on the way to where it
leads. A sticky folder, such as Linux's `/tmp`, is the exception. Everybody may write there, but only its owner takes a
folder away, so the app's own stays where it is. That holds for a folder and not for a link, since a link there may be
anybody's. `/tmp` is still a poor place for the keys, because a machine empties it.

`Accounts:SignInKeysCheckTimeout` says how long each check may take, of the folder and of those above it: ten seconds,
and anything from one second to a minute for a machine that needs less or more. No value leaves the checks out. Zero,
a time below zero, one over a minute and a word such as `infinite` each stop the start, with the range in the error,
and an empty one is the ten seconds.

When `Agent:Scripts:RunAs` is empty there is no other user to ask about, so nothing is asked. What the agent starts then
runs as the app itself, and nothing keeps the keys from it. Outside Development the log says so in one warning, which
names that setting.

The agent's own file tools run inside the app, so a user of its own doesn't hold them off. They keep to the workspace
instead, and so the keys may not lie in it. `SignInKeysWorkspaceGuard`, in `LouisAgent.Accounts.Hosting`, follows every
link on the way to both folders, and stops the start when the keys' folder is the workspace or lies inside it. It also
stops when no workspace is named or a path can't be followed, since then nobody can tell. It is the same check that
keeps the audit record out of the workspace. A program wired by hand, without the part, has to see to this itself.

The start also asks for a key right there, because ASP.NET Core only logs a folder it can't use. So a folder that
can't be written, or a file in it that can't be read, stops the host with an error that names the folder. All of this
comes before the database is upgraded, since an upgrade has no way back.

**Only one copy makes the first key.** Think of two copies that start at the same moment and find no key to use. Each
would make one of its own. For two minutes after its start a copy still looks in the folder for a key it doesn't know,
and after that only about once a day. Until then, somebody who signed in at one copy is a stranger at the other.

So a copy that finds no key waits for its turn (`Store/Locks/FirstKeyLock`). The first makes the key, and the next finds
it in the folder before it would make another. What counts is not how many files there are but whether ASP.NET Core
would protect a cookie with one of them. A key that is expired or revoked, or that it can't open, is no key, so copies
that were all off for months take turns too. A copy that does find a key waits for nobody.

The turn is a lock in the accounts' database, the one place every copy surely shares. It belongs to the copy's
connection, so a copy that dies keeps nobody out. A lock on a file in the folder would do nothing on a network share
that has no such locks, and .NET says nothing of it. A copy waits a minute at most: making a key takes well under a
second, and SQL Server needs about half a minute to notice that a whole machine is gone. After that the start stops.
The log says why, and the error says what to do. It doesn't go on trying, because by then something is wrong that a
person should see, and starting the program again is another try. When there is no database yet, the copy makes an empty
one first, to hold the lock. If two copies do that together, one of them stops on the database's own error, with no key
made, and has to be started again.

The next key, about every 90 days, needs no lock. A running copy makes it two to three days before the old one ends and
reads the folder at least once a day, so every copy knows the new key before it is used
([ASP.NET Core's key ring](https://github.com/dotnet/aspnetcore/blob/v11.0.1/src/DataProtection/DataProtection/src/KeyManagement/KeyRingProvider.cs)).

Without a folder the host refuses to start, since nobody would notice until the next restart signed everyone out. Only
Development starts without one, and the log says what that means: the keys are wherever ASP.NET Core keeps them for the
user running the program, if anywhere.

**The keys aren't encrypted where they lie.** Name a folder, and ASP.NET Core writes them there as plain XML, and
says so with a warning in the log when it makes one. What protects them is where they are and who may read them. In Docker they
stand in a named volume that only the API mounts, at `/sign-in-keys`, beneath no folder another service or the agent's
tools share. The image makes that folder root's with mode 700, and the empty volume takes over both. The app runs as
root, and whatever the agent starts runs as somebody else. Nothing more than that protects them, so the volume, and
any copy of it, is kept like a password. Encrypting them would take a certificate, which then needs a safe place
itself.

*Decided in:* [ADR 0147](../adr/0147-one-account-many-tenants-the-host-names-the-product.md).
*Read on:* [where ASP.NET Core keeps its keys](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-11.0),
[how they can be encrypted at rest](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/implementation/key-encryption-at-rest?view=aspnetcore-11.0),
and [SQL Server's named locks](https://learn.microsoft.com/en-us/sql/relational-databases/system-stored-procedures/sp-getapplock-transact-sql).

### 4. The product and the tenants

The address a request came to names the product, and nothing more. It says what somebody asks for, never whose data
they may read. `Products/CurrentProductMiddleware` looks the address up among the host's products and fills in the
request's `CurrentProduct`, before any account route runs.

Finding a person doesn't depend on it. An email and a user name each stand once in the whole table, so the same person
signs in at every product with the same account.

*Making* an account does. A product may name an open tenant, `Products:{product}:OpenTenant`, and then
`Store/AccountUserStore` puts everybody who registers there in it, as a member. Think of a public site, where anybody
may walk in. The account and its membership go to the database in one save, so there is never an account that was
meant to be in a tenant and isn't. A product that names no open tenant takes a new account into none. And an account
made with no product known is refused.

A membership (`Tenants/Membership`) says this person belongs to this tenant, as an `owner` or as a `member`. It goes
when the account goes. The other way round is refused: a tenant that has people or products can't be deleted from under
them. A tenant (`Users/Tenant`) has an id, a name, and a state, `active` or `paused`. `Tenants/TenantProduct` is a row
for a product a tenant has: since when, and until when once it's taken away.

Those rows say which tenants a person may work in. A tenant is theirs at a product when three things hold now: they
are a member of it, it is active, and it has the product. `Tenants/TenantAccess` is the one place that asks, and it
asks the database each time. It never looks at a product's `OpenTenant`: that setting says where a new account goes,
and gives nobody a way in. The API knows it only as `ITenantAccess`, an interface in
[LouisAgent.Abstractions](LouisAgent.Abstractions.md), so the API needs no reference to the accounts.

Somebody with exactly one tenant is in it, without choosing. Somebody with several is in none until they say which.
`GET /account/tenants` lists their own for this product, by name, and marks the one they are in. `PUT /account/tenant`
takes the id of one of them. Any id that isn't theirs here now gets a 404, and the answer doesn't say why.

The choice is kept in the sign-in's notes, beside the product (`Tenants/ChosenTenant`). It stays when the cookie is
renewed, and goes when the person signs out. It is a wish and not a right. On every call to the agent the key gate asks
`ITenantAccess` whether the choice still holds, so when somebody leaves a tenant, or it is paused, or it loses the
product, their next call finds nothing (part 5). They aren't moved to another tenant by themselves, not even when just
one is left, since work would then land where nobody asked for it. They choose again.

The cookie's claims say who the person is, and never a tenant. `GET /account/me` gives the tenant they are in now, or
none. And when the API opens a session, it takes who opened it from the sign-in and the tenant from the gate's answer
(`SessionOpener`), never from the request's body, its address or a header.

The products' own tenants come from the settings. At every start, `Tenants/ProductTenants` goes through the host's
products and makes the tenant each one names, if it isn't there yet: a customers' product's open tenant, and the
tenant an operator's product has of its own. It goes by its id until somebody renames it. Then the start gives that
tenant the product, but only when there was never a row for the two. So a product somebody took away stays away, and a
new name or a pause stays too.

Two hosts may start at the same moment, and each row is still made once. Asking whether it's there and adding it are one
statement, which locks the row's place even while the row isn't there. The second host waits for the first, and then
finds it.

A tenant can also be left with people and no product. That happens after the upgrade below, when a tenant had an
address of its own and no product lists that address yet, or later, when its product is taken away. The start writes a
warning for each, with the tenant's id and how many people it has, and never an email. Until the tenant gets a product,
its people can sign in, and are in no tenant.

A site by invitation only has no open tenant, yet its old tenant needs the product too. So for one start it names that
tenant as its `OpenTenant`, and the start gives it the product. Then the setting is emptied again. The tenant keeps the
product and its people, since the start never takes away what no setting names, and whoever registers from then on
joins nobody. While that one start runs, though, anybody who can reach the site can join.

And the operator's tenant is nobody's open tenant. If a customers' product named it as one, whoever registers there
would join it, so the host doesn't start and names both settings.

*Decided in:* [ADR 0147](../adr/0147-one-account-many-tenants-the-host-names-the-product.md).

### 5. A signed-in person gets past the agent's key gate

A `/v1` call gets through with the API's key, `Api:ApiKey`, or with the cookie *and* the header
`X-Requested-With: LouisAgent.Web`. The framework's web sends that header on every call, and a form on another site
can't. The accounts' middleware runs before the gate, so the gate already knows who the person is.

Being signed in isn't enough by itself: the person also needs a tenant here (part 4). When they have none, or several
and no choice, a call that rests on their sign-in gets the answer of a route that isn't there. The `/account` routes
still work for them, so they can see their tenants and choose.

*Decided in:* F61.2.

### 6. Confirming an email

When a browser follows the confirmation link, it lands on the web's own page: `/confirm-email?done=true`, or
`?failed=true`. That's `Endpoints/Confirmation/ConfirmationRedirect`, a filter on the account routes. A client that
asks for JSON gets Identity's own text instead.

### 7. Signing in through a provider

`External/IExternalProvider` is one way to sign in through someone else; that's the Strategy pattern. Each provider
is only on when both its keys are set. `External/Providers/` holds Google and Microsoft, on Microsoft's own handlers,
and LinkedIn, on the generic OpenID Connect handler against LinkedIn's discovery document.

`GET /account/external/{provider}` sends the browser off to the provider. `GET /account/external/callback` reads
what it said, from Identity's external cookie, and clears that cookie: what a provider said is good for one answer.

The browser first comes back to the provider's own address, such as `/signin-google`, where Microsoft's handler reads
the answer. When there is no sign-in in it, because the person said no at the provider or the answer can't be read,
`External/ProviderFailure` sends the browser to the sign-in page, and the handler has logged why. Somebody who was
linking the provider goes back to their profile instead: the challenge marks that in the state, which the provider sends
back unread.

LinkedIn's handler first reads what LinkedIn publishes about itself, so a sign-in can't start while that can't be read.
The person then lands on the same page, without having left, and the host logs an error with the provider's name.

A login we know signs its person in, and asks for the second step first when their account has one (*Two-factor*,
below). If that account can't sign in now, because it's locked for example, it ends there.

A login we don't know is a first time, and then the email decides. We ask the provider which email it proves, and each
one answers by its own rule, `FindProvedEmail`. Google speaks for a Gmail address, and for an address of a company on
Google Workspace that it marks as verified. LinkedIn proves an email only when it says it verified it, and it may
leave that out. Microsoft says the email it gives isn't guaranteed, so a sign-in through it proves none.

With a proved email that has no account yet, the person gets one, confirmed, with the name the provider gives them, in
the product's open tenant when it names one. The account, its membership and its login are written in one save, so
there's never one without the other. When the database refuses what is in that save, nothing is kept and the person goes
back to the sign-in page. That happens when the same new person's sign-in arrives twice at once: the first makes the
account, and the next try finds it. A database that fails is the host's error instead, here and when a provider is
linked.

With a proved email that has an account, nothing is joined: they sign in the way they did before, and then add the
provider on their profile. With an email the provider doesn't prove, the person signs in or registers with their email
first, and then adds the provider.

Adding `?link=true` attaches the provider to the account that's already signed in, whatever email it carries, and the
person is back on their profile. When it can't be attached, they land on `/profile?failed=link` and nothing is kept: the
person said no at the provider, the login is someone else's already, or the database can't hold it, as with a provider's
id for a person that is longer than the 128 characters its column takes.

The sign-in page learns which of these it was from its own address. It names the provider at most, never the email or
the account. The words are `LoginQuery` in the contracts, and `SignInPage` writes the address:

| The page's address | It means |
|---|---|
| `/login?failed=external` | The provider couldn't be reached, the browser came back without a sign-in, the provider's answer named no person or no email, the account can't sign in now, or a new one couldn't be kept |
| `/login?failed=unproved&provider={name}` | The provider doesn't prove the email |
| `/login?failed=sign-in-first&provider={name}` | The email has an account: sign in to it, then add the provider |
| `/login?step=code&returnUrl={path}` | The second step is left |

`DELETE /account/external/{provider}` unlinks one, but refuses if it's the last way in and there's no password.
`POST /account/password` sets a first password. Every answer to a browser is a redirect to a path of ours
(`LocalPath`). Registering the apps with each provider is in [a guide](../guides/register-a-sign-in-provider.md).

*Decided in:* F61.3.

### 8. Passkeys

A passkey is a key pair the person's device holds: a fingerprint, a face, or a security key. The server keeps the
public half, and never sees a secret.

Identity does the WebAuthn part; schema version 3 adds its table. Our routes under `/account/passkeys`
(`Endpoints/Passkeys/PasskeyHandlers`) hand the browser Identity's creation or request options as JSON, take back the
credential the browser made, and keep it under the name the person gave it, at most 256 characters as a person's own
name. There's also the list, a delete, and `POST /account/passkeys/login` to sign in with one.

Identity checks the browser's `Origin` against the request, so a credential made for another site is refused. An
attestation sent when no options are under way is a 400, with Identity's reason.

A sign-in with a passkey that can't be taken is a 401, in the same words whatever was wrong: no options were asked for,
they were the ones for adding a passkey, the text is no credential, or the passkey is nobody's here. A passkey or an
account that is taken away while its sign-in is under way gets the same answer and doesn't come back: the store only
updates a passkey the request has read, and the save finds it gone. `Users/AccountSignInManager` and
`Store/AccountUserStore` hold this, each a subclass of Identity's own.

A database that doesn't answer is another matter. Identity counts every error of the check as a passkey that failed, so
`Store/Faults/DatabaseFault` looks for one of the database's behind it and throws that instead. The person then gets the
host's error, not a no to a passkey that is right, and what the database said stays in the host's log.

An account has at most ten passkeys, as in Microsoft's own template, and a host changes it with `Accounts:MaxPasskeys`,
from 1 to 50. Somebody at the limit is told so when they ask for the options, before their browser asks for a
fingerprint, in words that say to take one off first. The save asks again, because the options may have been handed out
while there was still room. Two that come at the same moment take turns: the save waits in the account's own line
(`Store/AccountQueue`, part 9), counts what is there when its turn comes, and only then keeps the new one. So the last
place goes to one of them, and the other reads the same words. An account that has more than the limit, because it had
them before or the number was lowered, keeps them all and signs in with each. It just can't add another until it is
under the limit.

*Decided in:* F61.5.

### 9. Two-factor

Two-factor is Identity's own `POST /account/manage/2fa`. An empty body reads the state: the shared key, whether it's
on, and how many recovery codes are left. `enable` with the app's first code turns it on, and answers with the ten
recovery codes, once. `enable: false` turns it off, and `resetRecoveryCodes` makes a new set.

Turning it off ends the key and the recovery codes that went with it. Setting it up again starts with a new key and
gives ten new recovery codes, and nothing of the old set signs in. The host holds that itself, whatever a client sends:
`AccountUserStore` takes both off the account in the save that turns the code off, so there is never one without the
other. Turning it on or off also ends the person's other sign-ins. The operator's doors close to those at once, and the
sign-ins themselves end when Identity next looks at the account, at most half an hour later. Identity's route doesn't
write this browser's sign-in anew, so the person signs in again here too by then. An operator's account is the
exception, and it has rules of its own for all of this ([who may change it](#who-may-change-an-operators-second-step)).

**A new app in the old one's place** goes another way, because turning the code off first would leave somebody who stops
in the middle with no second step at all. `POST /account/authenticator` answers with a key for the new app and a
proposal, and changes nothing. The person puts the key in their app, and `POST /account/authenticator/confirm` takes the
proposal back with the first code the app shows. Only then does the new app count. The old app, its recovery codes and
the person's other sign-ins end in that same save, and the answer has ten new recovery codes. So there is never a moment
without a second step, and a save that fails leaves the old app as it was.

The database holds nothing of a proposal. The browser keeps it, sealed by the host with the keys that also protect the
sign-in's cookie (`Endpoints/TwoFactor/ProposedAuthenticator`). In it are the new key, whose account it is for, the
account's security stamp and the time. So it works for that account only. Confirming it renews the stamp, and so does a
new password or turning the code on or off, which makes it work once and not after such a change. It lasts as long as a
recovery code's way back, `Accounts:RecoveryMaxAge`, an hour unless the settings say otherwise. Identity has sealed
tokens of its own, and they don't fit here: Identity writes what a token is for in its debug log, which would be the
key, and lets one last a day.

Confirming counts wrong codes as signing in does, towards the same lockout, and a locked account confirms nothing. A
proposal that no longer counts is a 400 named `AuthenticatorProposalGone`, and a wrong code one named
`AuthenticatorCodeWrong`. Neither changes the app that is there.

Once the code is on, the password alone answers 401 `RequiresTwoFactor`, and `login` takes `twoFactorCode` or
`twoFactorRecoveryCode` beside it. A recovery code works once. The key goes to the person as text and as an
`otpauth://` link; there's no QR code yet.

Signing in through a linked provider asks for the same second step. The callback sends the browser to the sign-in page
with `?step=code`, and Identity keeps who is waiting in a cookie of its own for five minutes. The page then sends the
code to `POST /account/external/code`, in the same two fields. A right one is a 200 with the sign-in cookie. A wrong
one is a 401 whose `detail` is Identity's word: `Failed`, `LockedOut`, or `RequiresTwoFactor` when no code was sent.
`Failed` is also the answer when nobody is waiting, such as after those five minutes.

A wrong code counts towards the lockout, an app's or a recovery one. Identity counts only the app's codes, so our
route counts the recovery ones, and a locked account takes neither kind until the lockout ends. The fifth wrong code
locks the account for five minutes, which are Identity's own numbers. A right code before that signs in, and the count
starts again at nothing.

One request at a time works on an account's second step, across every instance of the API. The line forms in the
database (`Store/AccountQueue`): a request locks the account's row, reads it as it is now, does its work, and lets go.

`login` with `useCookies=true` remembers the browser once a code from the app has signed in there, and then neither the
password nor a provider is asked for a code in that browser again. Our code route doesn't remember the browser. For an
operator no browser is remembered, at any address.

*Decided in:* F61.5.

### 10. Mail

Mail goes through Identity's `IEmailSender<AccountUser>`. `Mail/LogEmailSender` writes the link to the log, decoded
from Identity's HTML, and hashed unless `Agent:LogContent` is `full`. A real sender would be one class behind that seam.

### 11. Storage

It's EF Core on SQL Server. `Store/AccountsDbContext` is Identity's context plus three tables of ours: `Tenants`,
`Memberships` and `TenantProducts`. Identity makes its user name index unique, and we make the email's unique too, so
both stand once in the whole table. A role and a state are kept by their names, `member` or `active`, and a name the
code doesn't know stops the read instead of passing for the first one (`Store/WireNameConverter`).

![Accounts: the browser's calls through Identity's routes and ours to the store](diagrams/LouisAgent.Accounts-diagrams.svg)

![Registering: the address names the product, then Identity's route creates the person, who joins the product's open tenant in the same save, and sends the confirmation](diagrams/LouisAgent.Accounts-diagrams-2.svg)

These are the types involved:

![The types: the address names the product, the user store puts a new account in its open tenant by a membership, and each outside sign-in is a provider](diagrams/LouisAgent.Accounts-interface.svg)

The host brings the database up to date as it starts (`Store/AccountsMigrator`), and then makes the tenants its
products name (part 4), since a membership has to point at one.

An upgrade can't always be undone, so a database that holds accounts waits for a person's word that a copy was taken.
The word is the setting `Accounts:CopyTakenBefore`, and it names one upgrade: the newest one the database waits for,
by its whole name, such as `20261227144726_OneAccountManyTenants`. With anything else there, or nothing, the host
stops before it changes anything. The error says how many accounts there are, that the way back is a copy, and the
exact name to set. The next upgrade has another name, so the word can't be set once and forgotten.

Nobody is asked when there is nothing to lose: a database with no account in it is brought up to date by itself, and
a start with no upgrade waiting doesn't look at the setting at all. The host takes the person's word for it, since it
can't see the copy.

One migration moves people, so it is worth telling. `OneAccountManyTenants` takes a database where every account had
one tenant written on it, and gives each of them a membership of that tenant instead. Ids, passwords, passkeys, linked
logins and second steps stay just as they are.

It starts by counting. An email may stand once from here on, and before, two tenants could each have one. If two
accounts share an email or a user name, it stops there, before it changes anything. The host doesn't start, and it says
how many there are and which, by their ids and never by an email. The earlier version still runs on that database, so a
person can settle it there and start again.

The count, the move and the new rules are in one migration on purpose, because EF Core gives each migration one
transaction: a host that is stopped halfway leaves the old database whole, and the next start does it again from the
beginning. EF Core also takes a lock on the whole database first, so of two copies that start together one does the
work and the other finds it done. And the count holds both tables until the end, so somebody who registers with the
earlier version at that very moment waits, and isn't missed. There is no migration back: the way back is a copy of the
database taken before the upgrade.

The same count asks for the person's word once more. Think of an empty database, which needs no word, while a copy of
the earlier version still runs on it. Somebody may register there just after the host looked. So the host leaves the
word as a value on its connection to the database, and the migration looks for it once it holds the tables. When there
are accounts and no such value, nothing is changed, and the host stops with the same error as before. A connection that
lost its value is refused too, never let through. So is somebody who runs the migration by hand on a database with
accounts in it, since only the host gives the word.

*Read on:* [how EF Core applies migrations, its lock and its transactions](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying).

### 12. The operator

The operator is whoever runs the host: they read every product's talks and set its budgets, so they work at an address
of their own. On a host with accounts, the API's admin routes under `/v1/admin` open for a signed-in operator and for
nobody else. No key opens them there, neither the API's nor the admin's, and a key sent beside a sign-in changes
nothing. A host without accounts keeps the admin key
([how the API asks](LouisAgent.Api.md#the-admin-routes)). The shared folder, its git and the models' profiles are the
operator's too, and so is every route that doesn't say who may call it
([the whole table](LouisAgent.Api.md#on-a-host-with-accounts-a-route-says-who-may-call-it)).

Three things have to hold, and `Operators/OperatorAccess` asks for all of them anew on every request.

1. **The address is an operator's.** The product it names has `Audience` `operator`. At a customers' address the operator
   uses the product as any other person does, though how they sign in and change their second step stays the stricter
   way everywhere.
2. **The settings name the person.** `Accounts:Operators` lists the ids of their accounts. Nothing in the database makes
   an operator: a membership of the operator's tenant doesn't, and neither does being its owner.
3. **They did a second step, not too long ago.** That is the code from their app after a password or a provider, or a
   passkey, which checks the person as well as the device. A provider's sign-in alone isn't one, whatever the provider
   asked for, and neither is a recovery code.

Somebody who isn't signed in gets a 401. Somebody who is, and isn't let in, gets the 404 of a route that isn't there.

**The second step is written in the sign-in's notes**, sealed in the cookie beside the product: when it was done, and
with which passkey if it was one (`Operators/SecondStepMark`). `Users/AccountSignInManager` writes it as the step
succeeds. A renewal of the cookie keeps the time it had, so staying signed in never makes an old step new.
`Accounts:SecondStepMaxAge` says how long it counts: twelve hours, and anything from five minutes to a day. NIST's
guidance has the same two numbers, a day at most where two steps are asked for and twelve hours at its highest level.
After that the person signs in again.

The step is also held against the account as it is now. Once the code is turned off, the password is changed, or that
very passkey is taken off the account, the doors are closed at the next request.

**No browser is remembered for an operator**, whatever the address, so each of their sign-ins with a password or a
provider asks for the code, where the account has one. That holds from the start on that names them, also in a browser
that was remembered before. At an operator's product it holds for everybody. Anybody else is still remembered at a
customers' product.

A passkey counts because Identity asks each one to have checked the person, by a finger, a face or a PIN, and refuses
one that didn't. That is its own default (`IdentityPasskeyOptions.UserVerificationRequirement`). A host that changes it
can still let people sign in with a passkey, but there no passkey counts as a second step.

#### Who may change an operator's second step

The second step is what the admin routes rest on, so changing it asks for as much as using it. On the account of
somebody `Accounts:Operators` names, only a sign-in that did a second step may change one: with the app's code, or with
a passkey, not longer ago than `Accounts:SecondStepMaxAge`. It is the same at every address. That covers the code
(reading its key, turning it on or off, a new app, new recovery codes) and the passkeys (adding one, removing one). The
list of passkeys can still be read, and everybody else changes their own second step as ever.

`Endpoints/SecondStepGuard` holds this. It is a filter on the whole `/account` group, and acts on the routes that carry
the mark `SecondStepChange`, Identity's `manage/2fa` among them. This is step-up authentication: a sign-in is enough
for most things, and one thing asks for a stronger, recent one. NIST asks the same of adding a way to sign in, that the
person first signs in as strongly as the account can. The refusal is a 400 whose words say what to do, and the profile
page shows them as they are. It carries the name `SecondStepNeeded` too (`AccountRefusal`, in the contracts), so a page
can tell it from a wrong code and from a failure of the host's own.

When a change succeeds, the sign-in that made it goes on, also where the change ends the account's others, as turning
the code on or off and confirming a new app do.

**The first second step comes before the settings.** Somebody the settings name can't set up their first one, since no
sign-in of theirs could have done it. So a new operator sets it up while their account is still like any other:

1. Register at the host, confirm the email, and set up the app's code or a passkey on the profile.
2. Put the account's id in `Accounts:Operators`, and start again.
3. Sign in at the operator's address with that second step.

Named too early, the way out is the same path. Take the id out, start, set up the second step, put the id back, and
start once more. It always takes somebody who can change the host's settings. The start helps: one warning says how many
of the people the settings name have no second step, and what to do. It gives no name and no id, and stops nothing. A
passkey counts there only on a host where it counts as a second step.

**An operator who lost their second step** signs in with another passkey, which is a second step like any, or with a
recovery code. A recovery code opens no admin route. What it does give is time to set up a new second step: put a new
app in the old one's place, as part 9 tells, or add a passkey. `Accounts:RecoveryMaxAge` says how long: an hour, and
anything from five minutes to a day. It works in that same browser with no other sign-in between, and once the new step
is there it is over. Then sign out and sign in with the new code. When the recovery code was used is a note of its own
in the sealed cookie (`SignInNotes.Recovery`), beside the one of the second step and never read as one.

If the way back stops halfway, nothing has changed but the one recovery code, which is used. The old app and the codes
that are left still work, so the operator starts again with the next one. Somebody who turned the code off themselves
and stopped there takes the path through the settings above. It is also the one for somebody who only had a passkey and
lost it: they have no recovery codes, since those come with the app's code. Where the code is still on, and neither the
app nor a recovery code is left, nobody can sign in to that account with its password. Then they register another
account, set up its second step, put its id in the old one's place, and start again.

**The log tells of it.** Each of these leaves a warning with the account's id and what was done: a recovery code used,
the code turned on or off, new recovery codes, a passkey added or removed (`Operators/SecondStepNotice`). No code, no key
and no address is in it. It is written only for an account the settings name.

#### Becoming the operator

**It takes two starts on a new database.** The account and its second step come first, as above, and then the start that
finds its id in `Accounts:Operators`. That start makes the person an owner in the tenant of every
operator's product (`Operators/OperatorMemberships`), if they aren't in it yet, and changes no row that is there. Two
hosts that start together make each row once, in the way the products' tenants are made (part 4). An entry no account
has makes nothing and stops nothing: the log warns, and names the entry by its place, such as `Accounts:Operators:2`,
since somebody may have typed an email there. When no product is an operator's, or the settings name nobody, one
warning at the start says that nobody can use the admin routes.

Taking somebody off the list closes the doors at the next start, though their membership stays. The other way round, a
database that fails while somebody asks fails that request alone, lets nobody in, and leaves the host running.

**What the browser is told.** `GET /account/me` has one more field for an operator at an operator's address, `operator`:
`ready`, or `second-step-needed` when the step is missing or too old. `PUT /account/profile` answers with it too, since
`Endpoints/AccountInfoReader` makes both answers. For everybody else, and for the operator at a customers' address, the
field isn't there at all.

*Decided in:* [ADR 0147](../adr/0147-one-account-many-tenants-the-host-names-the-product.md).
*Read on:* [NIST on when to sign in again, and on adding a way to sign in](https://pages.nist.gov/800-63-4/sp800-63b.html),
and
[what a passkey says about the person](https://www.w3.org/TR/webauthn-3/#user-verification).

## Structure

```
src/hosts/LouisAgent.Accounts/
├── AccountsStartup.cs   # AddAccounts (and AddLouisAgentAccounts by hand), UseLouisAgentAccounts, MapLouisAgentAccounts
├── Config/              # AccountsOptions (the settings), AccountCookies (the cookie's rules, and that it works at one product),
│                        # SignInKeys (the folder the keys behind the cookie are kept in), SignInKeysGuard (that it is the app's alone),
│                        # SignInKeysCheckTime (how long each of its checks may take, and the range);
│                        # Folders/ (FolderOnTheWay: each folder a path is looked up in, through every link)
├── Endpoints/           # AccountHandlers (named static methods), AccountInfoReader (who is signed in, as the browser is told), AccountRoutes (the map), AccountProblems (a refusal in Identity's shape),
│                        # AccountRequestGuard (what a request must carry, asked before its route), SecondStepGuard (who may change an operator's second step); Addresses/ (AddressLimit: what an email address can be),
│                        # Confirmation/ (the link's landing), External/ (ExternalLoginHandlers: the challenge, the callback, the second step's code, unlink, a first password; SignInPage; LocalPath),
│                        # Passkeys/ (the options, add, list, remove, sign in), Tenants/ (TenantHandlers: a person's own tenants, and the choice),
│                        # TwoFactor/ (AuthenticatorHandlers: a new app proposed, then confirmed; ProposedAuthenticator: what the browser keeps of it, sealed)
├── External/            # IExternalProvider, ExternalProvider (the wire names), ProviderKeys, ExternalProviders, ProviderFailure (back without a sign-in), SaidEmail (the email a provider named, and its mark); Providers/ (Google, Microsoft, LinkedIn)
├── Mail/                # LogEmailSender behind Identity's IEmailSender
├── Messages/            # AccountErrorMessage, AccountLogMessage, AccountUserText (ADR 0009)
├── Migrations/          # what `dotnet ef migrations add` wrote, not sized by the file rule; OneAccountManyTenants also counts and moves people, by hand
├── Operators/           # OperatorAccess (whether a person runs this host now, and may change their second step), OperatorMemberships (their rows, made as the host starts, and its warnings), SecondStepMark (the step, in the sign-in's notes), SecondStepAge (how long it counts, how long a recovery code's way back stays open, and the two settings' range), SecondStepChange (what was done to one, and a route's mark), SecondStepNotice (its line in the log)
├── Passkeys/            # PasskeyLimit (the most an account may have, and the setting's range)
├── Products/            # CurrentProduct (the product this request reached), CurrentProductMiddleware
├── Store/               # AccountsDbContext, AccountUserStore, AccountQueue (one request at a time for an account), AccountsMigrator, WireNameConverter, the design-time factory (names Identity's schema version 3); Faults/ (DatabaseFault: which errors are the database's), Locks/ (FirstKeyLock: one copy at a time makes the first sign-in key)
├── Tenants/             # Membership, MembershipRole, TenantProduct, ProductTenants (the tenants the products name, made as the host starts), TenantAccess (which are a person's own now), ChosenTenant (the choice, in the sign-in's notes)
└── Users/               # AccountUser, AccountSignInManager (Identity's sign-in, with a passkey's failures told apart and a second step noted), Tenant, TenantState
src/hosts/LouisAgent.Accounts.Contracts/   # AccountInfo, ProfileBody, ProviderInfo, ExternalCodeBody, the Identity bodies (two-factor's too), the passkey bodies, AccountNames (AccountClaims, SignInNotes, AccountPages, LoginQuery), AccountJson; Operators/ (OperatorState: how far an operator's sign-in is); Refusals/ (AccountRefusal: the refusals a page tells by name); Tenants/ (TenantChoice, its reply and the body that chooses); TwoFactor/ (a new app's proposal, and the body that confirms it)
src/tests/hosts/LouisAgent.Accounts.Tests/             # pure: the options, the model, the cookie, the JSON pins
src/tests/hosts/LouisAgent.Accounts.IntegrationTests/ # against the Docker SQL Server (ACCOUNTS_SQL_TEST_URL)
```

**Migrations.** The schema is EF Core migrations, in `Migrations/`. The host applies them at start-up, once a
database that holds accounts has the word for the newest one (part 11). A schema change is made with:

`dotnet ef migrations add {Name} --project src/hosts/LouisAgent.Accounts --startup-project src/hosts/LouisAgent.Accounts --output-dir Migrations --namespace LouisAgent.Accounts.Migrations`

Run `dotnet tool restore` first, since `dotnet-ef` is in `.config/dotnet-tools.json`. The tool never connects to a
database; it reads the model from the code. If it writes the model snapshot under `LouisAgent/Accounts/Migrations/`,
move it to `Migrations/`. Take the timestamp off the front of the class's name, in both files. And build before
`dotnet ef migrations remove`: with `--no-build` it reads the last build, and removes the migration before the one you
meant.

## Configuration

Accounts run inside a demo's API program, with its people and tenants in SQL Server and its sign-in keys in a volume of
its own.

![Where the accounts run: in the API's container, keeping people and tenants in the SQL Server container and the sign-in keys in a volume only the API mounts, and asking an outside provider when its keys are set](diagrams/LouisAgent.Accounts-deployment.svg)

| Setting | Where it's set | Means |
|---|---|---|
| `Accounts:SqlUrl` | the program's user secrets, a secret | The database; unset, no accounts |
| `Accounts:CopyTakenBefore` | where the host runs, for one upgrade; empty in the program's `appsettings.json` | The word that a copy of the database was taken: the whole name of the newest upgrade it waits for, as the error gives it. Empty, a database that holds accounts isn't upgraded and the host doesn't start |
| `Accounts:SignInKeysDirectory` | the program's `appsettings.Docker.json`, as `/sign-in-keys`; empty in its `appsettings.json` | The folder the keys behind every sign-in are kept in. Empty, only Development starts, with a warning; a folder the agent's runner can reach or put another in place of, one inside `Agent:WorkspaceRoot`, or one that can't be used, stops the start (part 3) |
| `Accounts:SignInKeysCheckTimeout` | the program's `appsettings.json`, as `00:00:10` | How long the start waits for each check that the keys' folder, and the way to it, is the app's alone, from `00:00:01` to `00:01:00`. A later answer stops the start, as does a value outside the range; empty is ten seconds |
| `Accounts:MaxPasskeys` | the program's `appsettings.json`, as `10` | The most passkeys an account may have, from 1 to 50. A value outside the range, or one that is no whole number, stops the start; empty is ten. Who has more already keeps them (part 8) |
| `Accounts:Operators` | where the host runs, or the program's `appsettings.json`, which has `[]` | The ids of the accounts whose people run this host. Empty, nobody does, and the start says so. An id no account has makes nothing, with a warning. Put an id here once its account has a second step (part 12) |
| `Accounts:SecondStepMaxAge` | the program's `appsettings.json`, as `12:00:00` | How long a second step opens the operator's doors, from `00:05:00` to `1.00:00:00`, a day. A value outside the range, or one that is no time, stops the start; empty is twelve hours (part 12) |
| `Accounts:RecoveryMaxAge` | the program's `appsettings.json`, as `01:00:00` | How long after signing in with a recovery code an operator may set up a new second step, and how long anybody's proposal of a new app lasts, from `00:05:00` to `1.00:00:00`, a day. A value outside the range, or one that is no time, stops the start; empty is an hour (part 12) |
| `Products` | the program's `appsettings.json` | The products and their addresses; at least one when accounts are on |
| `Products:{product}:OpenTenant` | the program's `appsettings.json` | The tenant whoever registers there joins, as a member; unset, they join none (the starter's is `site`). Never an operator's product's tenant |
| `Products:{product}:Tenant` | the program's `appsettings.json` | The tenant an operator's product has of its own (the coding demo's is `operator`, and so is the starter's) |
| `Stack:SqlPassword` | the starter's user secrets, a secret | The password of the starter's SQL Server; its `settings.ps1` hands it to that server alone, and writes `Accounts:SqlUrl` for the API with it |
| `ACCOUNTS_SQL_TEST_URL` | shell, CI | The integration tests' server |
| `Accounts:{Google,Microsoft,LinkedIn}:ClientId` and `:ClientSecret` | the program's user secrets; in Azure, the vault | A provider's keys; on only with both ([the guide](../guides/register-a-sign-in-provider.md)) |

**On the PC**, the starter's stack runs the accounts with all they need: its API, SQL Server Developer edition for the
people, and MongoDB for their chats. It is in `demos/starter/docker/` and starts through its `up.ps1`. The people are on
a Docker volume, because a Windows bind mount makes the non-root server crash at start-up. Only the API has a port, on
`127.0.0.1`; the two databases are reached on the stack's own network. The coding demo's compose file has the keys'
volume too, ready for when its accounts are turned on.

The integration tests need a server they can reach, which `ACCOUNTS_SQL_TEST_URL` names, and each fixture makes and
drops its own database there.

## Tests

There are two test projects. `src/tests/hosts/LouisAgent.Accounts.Tests` needs no server. It covers the options, the
model and that the migrations make it, the cookie's rules, the store's refusal, the mail sender, the 404 at an address
no product lists, and the JSON pinned to Identity's request types. It also covers which email a sign-in proves:
`ProviderRoundTrip` takes a browser through each provider's real handler, there and back, with the provider's answers
played by the test in the shape the provider documents. `ProviderFailureTests` brings the browser back without a
sign-in in every way that can happen, and it lands on the sign-in page.

`LouisAgent.Accounts.IntegrationTests` runs against a real server. It covers the migrations, one email across
the table, the memberships, and the store. It has a test host that does what a program does: register, confirm from the
mail, sign in with the cookie, read `/account/me`, change the name, sign out and delete. The route table is pinned
there too. `AddressLimitTests` sends every route that takes an email address one at the limit and one over it, in plain
letters and in accented ones. `MissingFieldTests` sends them none, and leaves out the other fields a route needs, for an
address with an account and for one without. `CookieOnlyTests` signs in with and without asking for a cookie, with a
second step and with none, and asks for the route that isn't offered. `OddRequestTests` sends every route that reads a
body or an address odd texts and odd shapes, and each gets an answer. `SameMomentTests` lets two people take one address
at once. `LinkedKeyTests` links a provider whose id just fits its column, and longer ones. `ProviderFaultTests` starts a
sign-in while LinkedIn can't be read, says no while linking, and lets the database fail as a login is saved. CI runs it
all against a SQL Server service container.

The move to memberships is proved there on databases the earlier version made and used. `Store/Upgrade/Earlier` keeps
that version's table as it was, with Identity's own routes on it, so a test can add people the old way, start the new
host, and compare every row. `MembershipMigrationTests` signs those people in again by each way in, cuts the upgrade
off after every one of its commands in turn, and starts two hosts at once. It also starts a host with no word, or with
another upgrade's name, or lets the first person register while the host waits its turn, and compares the whole
database before and after. For the tenants the start makes, it holds a table so that two hosts both stand at the missing
row, and then lets them go together. `ProductTenantsDatabaseTests` has the rest of what the start does with tenants.

What a sign-in may reach is proved through the API as well, in `LouisAgent.Api.IntegrationTests`, folder `Tenancy/`.
One host there has the accounts, the key gate and two products, and a test browser signs in at one address or the
other. `NamingATenantTests` names a tenant every way a call can, in a body, a header, the address, an old cookie and a
changed one, and only a person's own ever answers. `SignInPerProductTests` holds that a sign-in works at its own
product and no other, and that the choice stays when the cookie is renewed. `ByInvitationTests` starts a site by
invitation a second time without its open tenant: the old member still gets in, and an account made afterwards is in
no tenant. `SignInKeysTests` starts the host again, and starts two at once, on one folder of keys, and the same browser
stays signed in. On Linux it also asks, as the runner, whether the folder can be read, written in or gone into. That the
start refuses a folder the runner reaches is held by `SignInKeysRunnerTests`, in the accounts' own integration tests:
it asks a real folder as a real other user, through `sudo` where the tests aren't root, as on CI's machines.
`SignInKeysWorkspaceLinkTests`, beside it, leads the keys and the workspace to each other through links. That the
volume is mounted in the API and nowhere else is held for both compose files, by `StackChildrenTests` for the coding
demo and `StarterStackTests` for the starter.

The operator is proved there too, in `Tenancy/Operators/`, on a third product that is theirs. `OperatorTests` asks an
admin route as everybody who might: the operator at each address, a member who isn't named, nobody, and each key alone or
beside a sign-in. `SecondStepTests` moves the clock and the account: a step that got old, one done in another browser, a
recovery code, the code turned off and set up anew, a new password, a passkey taken away. `ChangingTheSecondStepTests`
asks for every change after every kind of sign-in: the password alone, a password just reset, a provider, the code, a
passkey, a recovery code, and a step that got old. It walks the way back to its end, and reads what the log said.
`NewAppTests`, in `WayBack/`, does the same with a new app, and holds that an operator who walks away in the middle
keeps the old one.
`OperatorStartTests` starts hosts on one database with odd ids, with somebody taken off the list, and three at once, and
follows a first operator from registering to the admin routes, named in time and named too early.

`Tenancy/Routes/RunningRoutesTests` walks every route of that host, these accounts' among them: each has its mark, nobody
is told to sign in, and a customer, the operator at the customers' address and somebody else in the operator's tenant
find only what is theirs. It also holds that a token Identity itself would seal signs nobody in.

The callback and the second step's code run on `ScriptedProvider`, which writes the external cookie as a provider's
handler would.

Passkeys and two-factor need no device. The passkey routes are proved with a software authenticator the tests write
themselves (`SoftwareAuthenticator`: an ES256 key, a "none" attestation, and the CBOR by hand on
`System.Formats.Cbor`). `PasskeyLimitTests` fills an account to the limit, and sends two passkeys for the last place at
once, to one copy of the host and to two: the first save is held until SQL Server says the other request waits behind
it, so the two always overlap. `PasskeyRefusalTests` sends both routes every credential that can't be taken, takes the
passkey or the account away before each question a sign-in asks the database, and lets the database fail. Two-factor is
proved with a TOTP of the tests' own (`Endpoints/TwoFactor/Totp`, RFC 6238). `AuthenticatorTests`, beside it, hold what
a proposal is good for: it changes nothing until the first code, two confirmations at once leave one app, a save that
fails leaves the old one, wrong codes lock the account, and the log holds no key and no code.

## Limits and plans

Several things come later: a real mail sender, Facebook and X, a QR code for the authenticator key (today it's the
key as text and an `otpauth://` link; a QR encoder of our own would be a step of its own), editing a passkey's name
after it's made, and the business site.

The three providers are built, and tested with their answers played by the tests. Google sign-in works for real (FX68
made the return address match behind Azure's proxy). Whether Microsoft's and LinkedIn's apps are registered isn't
recorded in the repo.

Someone who only uses Microsoft registers with their email first, since a sign-in through Microsoft makes no account.
An account made through LinkedIn starts without a name, since the callback doesn't read the name LinkedIn's handler
gives.

Tenants are not used in full yet. Nothing makes a membership but registering at a product with an open tenant, and the
start for an operator, so nobody can invite a person. The two routes to choose a tenant are there and so are the web
client's calls to them, but no page asks a person which one yet.

The sign-in keys aren't encrypted where they lie, so what protects them is who may reach their folder. The start asks
about that folder and about each one on the way to it, but only then: a change made while the host runs is seen at the
next start. It mends nothing either. A folder that is already there keeps the owner and the mode it has, and when they
are wrong the error names the folder to change.

A few smaller limits: one Google account links to one account only. Identity's own validation messages, like a
password that's too short, come in English whatever the site's language. And an app that can't keep a cookie can't sign
in, since there are no bearer tokens.

## Related docs

[LouisAgent.Api](LouisAgent.Api.md) · [LouisAgent.Web](LouisAgent.Web.md) · [ADR 0045](../adr/0045-typed-answers-and-a-shared-contract.md) ·
[ADR 0087](../adr/0087-identity-is-the-identity-server.md) · [ADR 0147](../adr/0147-one-account-many-tenants-the-host-names-the-product.md)

---
[Docs index](../README.md) · Related: [Projects](README.md) · [Plans](../plans/README.md)
