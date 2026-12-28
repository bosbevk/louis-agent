# Spawn a site

> **How-to.** Make a new site on the framework's web, with a chat and an admin, from the starter. **Elsewhere:** why
> a site is this small in [ADR 0084](../adr/0084-every-site-is-built-on-the-frameworks-web.md); what the framework
> holds in [LouisAgent.Web](../projects/LouisAgent.Web.md); changing the framework itself in
> [Change the framework's web](change-the-web.md).

![A new site: made from the starter template, it holds only its name and the areas it names, and the framework holds everything else](diagrams/spawn-a-site.svg)

A new site starts with a chat, an admin and a plain landing page, in the framework's black and white. The landing
page has the guide in a place of its own, always open there. It names no identity, since the starter has none, so
the host's own agent answers; name yours when your site has one. Of its own it holds only its name. Everything
else is the framework's, so a fix there reaches it.

## Make one

![Making a site: install the template, make the site, build it, add it to the solution, then serve it from a program](diagrams/spawn-a-site-flow.svg)

For now it works only inside this repository. The template's project points at the framework's projects by a relative
path, not at its packages, so the site has to sit at `demos/{site}/web/{site}/`, at that depth.

1. **Install the template, make the site and build it:**

   ```bash
   dotnet new install demos/starter/web/LouisAgent.Starter
   dotnet new louis-site -n Acme -o demos/acme/web/acme
   dotnet build demos/acme/web/acme/acme.csproj
   ```

   `-n` is the site's name. It becomes the project's namespace and the words on the page, and, in lowercase, the
   project's file name.

2. **Add the project to `louis-agent-solution.sln`** under `demos/acme/web`, and to the list in `SolutionLayoutTests`,
   which holds that the solution's tree is the disk.
3. **Serve it from a program.** The API serves a site from its own address, so a site needs no settings of its own. A
   site is served by the program that references it. Copy the starter's, `demos/starter/hosts/LouisAgent.Starter.Api`,
   into `demos/acme/hosts/`, and add the copy to the solution and to `SolutionLayoutTests` too. Give the copy its own
   project name, namespace and `UserSecretsId`, so it reads none of the starter's secrets. Point its project reference
   and `.Site<…>` at your site, and name your identities and packs in it. Its `appsettings.Development.json` keeps
   `Agent:AuditDirectory` outside the repository, so change only the last part, to
   `../../../../../louis-agent-audit/acme`. A host won't start with its audit record inside `Agent:WorkspaceRoot`,
   where the agent's file tools could change it.

The site it makes offers two themes, glass and flat, and opens in glass, light. A visitor picks another with the
switch in the chat's settings or at the foot of the admin's sidebar. The browser remembers it, so the next page and the
next visit open the same way before the page is first drawn.

Its fonts come from your own address too. The line `@forward "web/settings/fonts";` in `Styles/app.scss` declares
Geist, Geist Mono and Google Sans, which `LouisAgent.Web` carries. Bootstrap and the code colouring come from there as
well.

## Make it yours

The chat page it makes is the framework's chat shell, with your site's name in its logo slot. The other slots are
yours to fill:

![A new site's chat page holds the framework's chat shell with the site's name in its logo slot](diagrams/spawn-a-site-components-chat.svg)

| You want | Do this |
|---|---|
| Your own colours | Add a partial that sets Bootstrap's colour names, after `web/settings/colours`, `web/settings/surfaces` and the themes' sheets in `Styles/app.scss`. `web/settings/_colours.scss` lists them. A name you leave out keeps the framework's |
| Your themes | The site offers glass, then flat, each light and dark: `.Glass().Flat()` in your `WebsiteAreas.Name`, the `LouisAgent.Web.Themes` reference, its `Styles` in `sasscompiler.json`, and the four `theme-…` lines in `Styles/app.scss`. A site that takes a theme also forwards `web/settings/fonts` there, since every theme names Geist and Geist Mono; the sheet expects the CSS at `wwwroot/css/app.css`. The first theme named is the default, and `wwwroot/index.html` writes it as `data-theme` (`IndexLookTests` holds it for louis-agent.dev). To offer one, drop the other's call and its two lines. To offer none, drop all of it and the `data-theme` |
| Your own rules | For one of your components, an `X.razor.scss` beside its `X.razor`: the build scopes and bundles it. For a rule every page shares, a partial listed after the framework's in `Styles/app.scss`. Look for a variable or a partial to reuse first |
| Your own landing page | Replace `Pages/LandingPage.razor` |
| A part of the chat turned on or off | Change `Features` in `Pages/ChatPage.razor.cs`. Language needs your identity's voices, and credits and the place need a site that uses them |
| Your own links, settings or empty chat | Fill the slots on `ChatShell` in `Pages/ChatPage.razor`, as the code-review app does with its theme picker |
| The words in your language | Register your own `ChatText`, and your own `AccountText`, in `Program.cs` before `AddSiteAreas`. The builder only adds its English where nothing is set |
| No accounts | Drop `.Accounts(…)` from your `WebsiteAreas.Name`, the `LouisAgent.Web.Accounts` reference, `AccountLayout` and the two `@using LouisAgent.Web.Accounts…` lines in `_Imports.razor`. The chat's menu then draws the guest's ([Change the web](change-the-web.md#change-the-account-pages)) |
| Your admin | `.Admin(typeof(AdminLayout))` is the frame and its home at `/admin`. Each part inside is an area you name after it, which brings its pages, its sidebar links and its card on the home: `.Overview(count => count.Tool("SendLead", "leads"))` and `.Packs()`. Drop one and its card and links go with it. An admin area without `.Admin(…)` stops the site at start-up, and says so |
| A pack's screens | Nothing, for a described screen: the packs' menu and page list it. For a pack's own view, reference its project under `packs/web/`, add `XWebViews.AddTo(views)` in the packs' lambda, `.Packs(views => XWebViews.AddTo(views))`, and list its Sass |

## Name your product when accounts are on

Accounts are on once the site's program has `Accounts:SqlUrl`. The program then needs your product in its `Products`
section, or it doesn't start. The program you copied has two entries in `appsettings.json`, the starter's, so make them
yours. `starter` is the product your customers use, and `starter-admin`, at `admin.localhost`, is the operator's: the
one for whoever runs the site. Give each your own id and list every address it is reached at. At an address no entry
lists, the pages still load, but the chat and the sign-in get a 404.
[Setup](../SETUP.md#products-the-products-a-host-serves) has each setting and an example.

A proxy in front of the program has to pass the visitor's `Host` header through, since that is the address the
product is found by. And a site has accounts or the open door for visitors (`Api:Door:Identities`), not both.

Outside Development the program also needs `Accounts:SignInKeysDirectory`, a folder for the keys behind every
sign-in, or it doesn't start. [Setup](../SETUP.md#the-keys-behind-every-sign-in) says what that folder has to be.

With accounts off and no product named, there is nothing to set. Remove the copied entries then, because a named
product limits the addresses even without accounts.

Reload any admin tab that was open before you turned accounts on.

## When somebody belongs to more than one

One account can belong to several homes or companies, and the person uses one at a time. A new account joins your
product's open tenant and no other, and no page adds it to another yet, so a second membership is a row in the accounts
database.

Somebody with one goes straight in. With several they see *Which home or company?* at `/choose` when they sign in, and
pick one. Somebody with none reads that they don't have access yet, and whom to ask. To switch later, they press *Switch
home or company* at the foot of the chat's sidebar or in its profile menu, or *Switch* on their profile page. The choice
is kept in the sign-in, which every tab in that browser shares, so a switch changes their other open tabs too. The next
page says *You're now using* the one they picked.

If the one they are using is taken away, the next call that would use it is refused and nothing is done. What they had
typed isn't sent on. With one left, it is chosen for them and the page says so. With several left, the page says *You
can't use that one any more.* and they pick. With none left, they get the no-access page and can sign out.

Chats aren't kept apart by home or company yet. After a switch, a person's own earlier chats still show in that browser.

The chat says it by itself. Any other page somebody can land on after a change, such as the starter's landing page, puts
the framework's `ArrivalNotice` at its top.

## Become the operator

With accounts on, the site's admin doesn't open with a key. It opens for the operator: a person your settings name,
signed in at the operator's address with a second step. A second step is the code from an authenticator app, or a
passkey. A recovery code isn't one.

![Becoming the operator: start the program, register at the operator's address, set up the second step, sign in with it, read your account's id, name it in the settings and start again](diagrams/spawn-a-site-operator.svg)

The very first operator always goes this way: the second step is set up while the account is still an ordinary one, and
only then does its id go into the settings. Once the settings name an account, only a sign-in that did a second step may
change its second step, so it can't set up a first one.

First give the program an accounts database, a SQL Server you can reach, and a key of its own. A host with accounts
doesn't start with the key check off, and no key, as the copied Development settings would leave it. Both are secrets,
so they go in your program's user secrets:

```bash
dotnet user-secrets set "Accounts:SqlUrl" "your connection string" --project demos/acme/hosts/Acme.Api
dotnet user-secrets set "Api:ApiKey" "a key of your own" --project demos/acme/hosts/Acme.Api
```

1. **Start the program, the first time.** No mail is sent yet, so the confirmation link goes to the log, and the log
   shows it only in full when `Agent:LogContent` is `full`. That setting writes what people type into the log too, so
   use it on your own machine alone:

   ```bash
   Agent__LogContent=full dotnet run --project demos/acme/hosts/Acme.Api
   ```

2. **Register at the operator's address**, `http://admin.localhost:5101/register` with the starter's port. Open the
   confirmation link from the log, then sign in.
3. **Set up the second step** on `/profile`. Turn two-factor on: add the key to your authenticator app and type its
   code. Keep the recovery codes it shows, apart from your password. A passkey does the job too.
4. **Sign out, then sign in again** with your password and the code, or with the passkey. The second step counts for
   the sign-in it was done in.
5. **Find your account's id.** Open `http://admin.localhost:5101/account/me` and copy `userId`.
6. **Name yourself.** Only now, with the second step set up, put the id in `Accounts:Operators`. First look through the
   passkeys on `/profile`, and remove any you don't know. If in doubt about the code, turn it off and set it up again,
   which gives a new key and new recovery codes.

   ```json
   "Accounts": {
     "Operators": [ "the userId you copied" ]
   }
   ```

7. **Start the program again.** `/account/me` now says `"operator": "ready"`, and `/admin` opens.

Sign in at `/login` before you open `/admin`. To anybody signed out an admin page reads as not found, at the operator's
address too.

From then on you find the admin at the foot of the chat's sidebar. When it needs your second step, the admin page asks
for it where you are: a passkey, or your password and a code. With accounts on it asks for no key.

A second step counts for twelve hours, which `Accounts:SecondStepMaxAge` changes. After that the admin asks for it
again. No browser is remembered for an
operator, at any address, so each sign-in with the password asks for the code.

**If an account was named too early**, without a second step, or you broke off the way back below after your last
recovery code, finish it through the settings. Take the id out of `Accounts:Operators`, start the program, set the
second step up on `/profile`, put the id back, and start again. The start's warning and the refusal on the profile both
say this.

### If you lose your second step

With a second passkey, sign in with it, and the admin opens at once. Otherwise a recovery code signs you in, keeps the
admin closed, and gives you a limited time to set up a new second step:

1. Sign in at `/login` with your password, and type a recovery code where the code is asked for.
2. In that same browser, open `/admin`. The page offers a new second step: set up an authenticator app, adding the key
   it shows to your new phone, or add a passkey. Don't sign in with your password again in between.
3. With an app, type its first code. That ends the old app, the old recovery codes and your other sign-ins, and gives you
   ten new codes, so keep them. With a passkey, the old app stays until you turn it off on `/profile`.
4. Press **Sign in with it**, and sign in with the new code or the new passkey.

Stopping before that first code leaves you what you had: the old app and the recovery codes you haven't used keep
working. The code you signed in with stays used.

`Accounts:RecoveryMaxAge` sets how long you have: `01:00:00`, an hour, by default, from `00:05:00` to `1.00:00:00`. If it
takes longer, sign in with another recovery code. With none left, go through the settings as above.

Somebody with only a passkey has no recovery codes, since those come with the app's code. So add a second passkey or
the code beside it, and when you replace one, add the new one before you remove the old.

With no app, no passkey and no recovery code left, make a new account. Set up its second step first, then put its id in
`Accounts:Operators` in the old one's place, and start the program again.

### What the log tells you

Each change to an operator's second step is a warning in the log, with the account's id and what was done: a recovery
code used, the code turned on or off, new recovery codes, a passkey added or removed. It holds no code, key or address.
It reads `On the operator's account <id>: <change>.` If that wasn't you, take the id out of `Accounts:Operators` and
start the program again. A start also warns how many of the named operators have no second step, and what to do.

## Name your areas in one place

Your site names its areas in one place, `WebsiteAreas.Name`. `Program.cs` hands it to `AddSiteAreas`, and your tests
hand it over too. Never build or register a framework part yourself
([ADR 0120](../adr/0120-nothing-is-hand-wired-from-the-framework.md)). Keep whatever would be the same on every site
out of your site, and put it in the framework instead. `FrameworkNamesNoSiteTests`, `SiteLayoutsStaySmallTests` and
`SitesNameTheirAreasTests` hold that.

## Check it

`demos/starter/tests/LouisAgent.Starter.IntegrationTests` makes a site from the template and builds it, so a change
that breaks the template fails there. Run it after you change the starter:

```bash
dotnet test demos/starter/tests/LouisAgent.Starter.IntegrationTests
```

---
[Docs index](../README.md) · Related: [Change the framework's web](change-the-web.md) · [Build a pack](build-a-pack.md)
