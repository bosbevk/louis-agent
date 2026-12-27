# LouisAgent.Accounts — design

> **Explanation.** How the framework's accounts work: who a person is to a site, which tenant they belong to, how they
> sign in and what the browser app reads. **Elsewhere:** why in [ADR 0087](../adr/0087-identity-is-the-identity-server.md)
> and [ADR 0088](../adr/0088-a-tenant-on-every-account.md); how to change the web in [Change the web](../guides/change-the-web.md).
> **Kind:** host (a library, ASP.NET Core Identity) · **Path:** `src/hosts/LouisAgent.Accounts/`
> **Also shows:** `component`

![Accounts, and their parts: ASP.NET Core Identity, our routes beside it, and the tenant](diagrams/LouisAgent.Accounts.svg)

## Purpose

Puls's chat spends the API key, so a public site needs to know who's asking. `LouisAgent.Accounts` is the
framework's answer: sign-in, registration and a profile, on ASP.NET Core Identity.

Every account has a **tenant** from day one. A tenant is whose site the account belongs to. So the public site is one
tenant, and a company on a business site is just another row, not another deployment.

A demo's program calls three methods beside the API's, and the framework's web draws the pages.
`LouisAgent.Accounts.Contracts` holds the records the browser reads and sends, just as `LouisAgent.Api.Contracts`
does for the API. Three programs turn accounts on today: Puls's API, the coding agent's API and the starter's API.

The rest of this doc starts with the three calls a program makes, then follows a person through Identity's routes and
ours, the cookie, the tenant, the agent's key gate, confirming an email, the three ways to sign in that aren't a
password, mail and storage. It ends with the files, the settings and the tests, to look things up.

*Decided in:* F61.2, [ADR 0045](../adr/0045-typed-answers-and-a-shared-contract.md).

## How it works

A program names the accounts as one part of its web host, `.Accounts(AccountsOptions.From(builder.Configuration))`, which reads the host's `Accounts` section, among the
others in `AddLouisAgent`. The part lives in `LouisAgent.Accounts.Hosting`, a small bridge between this library,
which references no engine, and the API, whose stages it runs in. It does what three calls did by hand, each in its
place:

```csharp
services.AddAccounts(options);   // while AddLouisAgent runs: Identity, the tenant, the cookie, the database
app.UseLouisAgentAccounts();     // the who-you-are stage: migrate, then the tenant, who the cookie says, what they may do
app.MapLouisAgentAccounts();     // the routes stage: /account/*, Identity's routes and ours
```

The who-you-are stage runs before the API's key stage, whatever order the program names the parts in, so the key
check reads the person the cookie names. Without `Accounts:SqlUrl`, each quietly does nothing: one warning, no
accounts, no `/account` route. With it, here's what you get.

Accounts belong to products, so a host that turns them on has to name at least one in its `Products` section
([what a product holds](LouisAgent.Api.md#configuration)), or it stops before it touches the database. Under
`/account`, an address no product lists gets a bare 404, whoever calls, and that is asked first, so such a request
reaches no database either. The same part refuses a start with accounts on and the API's door for visitors open
(`Api:Door:Identities`): a host has one or the other. That check lives in `LouisAgent.Accounts.Hosting`, the one
place that knows both, so a program that wires the accounts and the API by hand doesn't get it.

### 1. Identity is the identity server

Identity's routes under `/account` are Microsoft's own: `register`, `login?useCookies=true`, `confirmEmail`,
`resendConfirmationEmail`, `forgotPassword`, `resetPassword`, `manage/info` and `manage/2fa`. A person can't sign in
until they've clicked the link in the confirmation mail.

*Decided in:* [ADR 0087](../adr/0087-identity-is-the-identity-server.md).

### 2. Our routes beside them

A few routes are ours, in `Endpoints/AccountHandlers`, as named static methods. `GET /account/me` gives the
`AccountInfo` the profile shows. `PUT /account/profile` changes the display name. `POST /account/logout` signs out.
`DELETE /account` lets a person delete their own account, as POPIA asks. And `GET /account/providers` lists the
sign-in providers this instance has keys for. The whole table is pinned in `AccountsRoutesSnapshot.json`.

*Decided in:* [ADR 0051](../adr/0051-flat-conditionals-and-named-endpoints.md).

### 3. The cookie

The cookie (`Config/AccountCookies`) is HttpOnly, SameSite Lax, secure wherever the request is, and lasts 14 days,
sliding. A call without it gets a 401, never a redirect.

### 4. The tenant

The tenant comes from the site's address. `Tenants/TenantHost` tidies the host, as a product's address is tidied:
lower case, no port, no `www.`.
`HostTenantResolver` finds the row that owns that host, or falls back to `Accounts:DefaultTenant`. `UseTenant` fills the
request's `CurrentTenant`. Then `Store/AccountUserStore` looks a person up within that tenant, and stamps it on any new
account. The store refuses to work without a tenant.

The cookie carries the tenant too (`Users/AccountClaimsFactory`; the claim's name is in the contracts'
`AccountClaims`). So when the API opens a session, it reads who opened it, and where, from the cookie alone
(`SessionOpener`), never from the request's body.

*Decided in:* [ADR 0088](../adr/0088-a-tenant-on-every-account.md).

### 5. A signed-in person gets past the agent's key gate

A `/v1` call gets through with the API's key, `Api:ApiKey`, or with the cookie *and* the header
`X-Requested-With: LouisAgent.Web`. The framework's web sends that header on every call, and a form on another site
can't. The accounts' middleware runs before the gate, so the gate already knows who the person is.

*Decided in:* F61.2.

### 6. Confirming an email

When a browser follows the confirmation link, it lands on the web's own page: `/confirm-email?done=true`, or
`?failed=true`. That's `Endpoints/Confirmation/ConfirmationRedirect`, a filter on Identity's routes. A client that
asks for JSON gets Identity's own text instead.

### 7. Signing in through a provider

`External/IExternalProvider` is one way to sign in through someone else; that's the Strategy pattern. Each provider
is only on when both its keys are set. `External/Providers/` holds Google and Microsoft, on Microsoft's own handlers,
and LinkedIn, on the generic OpenID Connect handler against LinkedIn's discovery document.

`GET /account/external/{provider}` sends the browser off to the provider. `GET /account/external/callback` reads
what it said, from Identity's external cookie, and clears that cookie: what a provider said is good for one answer.

A login we know signs its person in, and asks for the second step first when their account has one (*Two-factor*,
below). If that account can't sign in now, because it's locked for example, it ends there.

A login we don't know is a first time, and then the email decides. We ask the provider which email it proves, and each
one answers by its own rule, `FindProvedEmail`. Google speaks for a Gmail address, and for an address of a company on
Google Workspace that it marks as verified. LinkedIn proves an email only when it says it verified it, and it may
leave that out. Microsoft says the email it gives isn't guaranteed, so a sign-in through it proves none.

With a proved email that has no account yet, the person gets one in the current tenant, confirmed, with the name the
provider gives them. The account and its login are written in one save, so there's never one without the other. When the
database refuses that save, nothing is kept and the person goes back to the sign-in page. That happens when the same new
person's sign-in arrives twice at once: the first makes the account, and the next try finds it.

With a proved email that has an account, nothing is joined: they sign in the way they did before, and then add the
provider on their profile. With an email the provider doesn't prove, the person signs in or registers with their email
first, and then adds the provider.

Adding `?link=true` attaches the provider to the account that's already signed in, whatever email it carries.

The sign-in page learns which of these it was from its own address. It names the provider at most, never the email or
the account. The words are `LoginQuery` in the contracts, and `SignInPage` writes the address:

| The page's address | It means |
|---|---|
| `/login?failed=external` | The provider's answer named no person or no email, the account can't sign in now, or a new one couldn't be kept |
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
credential the browser made, and keep it under the name the person gave it. There's also the list, a delete, and
`POST /account/passkeys/login` to sign in with one.

Identity checks the browser's `Origin` against the request, so a credential made for another site is refused. An
attestation sent when no options are under way is a 400, with Identity's reason.

*Decided in:* F61.5.

### 9. Two-factor

Two-factor is Identity's own `POST /account/manage/2fa`. An empty body reads the state: the shared key, whether it's
on, and how many recovery codes are left. `enable` with the app's first code turns it on, and answers with the ten
recovery codes, once. `enable: false` turns it off, and `resetRecoveryCodes` makes a new set.

After that, the password alone answers 401 `RequiresTwoFactor`, and `login` takes `twoFactorCode` or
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
password nor a provider is asked for a code in that browser again. Our code route doesn't remember the browser.

*Decided in:* F61.5.

### 10. Mail

Mail goes through Identity's `IEmailSender<AccountUser>`. `Mail/LogEmailSender` writes the link to the log, decoded
from Identity's HTML, and hashed unless `Agent:LogContent` is `full`. A real sender would be one class behind that seam.

### 11. Storage

It's EF Core on SQL Server. `Store/AccountsDbContext` is Identity's context plus `Tenants`. Identity's unique indexes
on the email and the user name are made again as (tenant, email) and (tenant, user name), so the same email can
exist once per tenant.

![Accounts: the browser's calls through Identity's routes and ours to the store](diagrams/LouisAgent.Accounts-diagrams.svg)

![Registering: the host picks the tenant, then Identity's route finds and creates the person within it and sends the confirmation](diagrams/LouisAgent.Accounts-diagrams-2.svg)

These are the types involved:

![The types: the host's address names the tenant, the user store works within it, and each outside sign-in is a provider](diagrams/LouisAgent.Accounts-interface.svg)

## Structure

```
src/hosts/LouisAgent.Accounts/
├── AccountsStartup.cs   # AddAccounts (and AddLouisAgentAccounts by hand), UseLouisAgentAccounts, MapLouisAgentAccounts
├── Config/              # AccountsOptions (the settings), AccountCookies (the cookie's rules)
├── Endpoints/           # AccountHandlers (named static methods), AccountRoutes (the map), AccountProblems (a refusal in Identity's shape);
│                        # Confirmation/ (the link's landing), External/ (ExternalLoginHandlers: the challenge, the callback, the second step's code, unlink, a first password; SignInPage; LocalPath),
│                        # Passkeys/ (the options, add, list, remove, sign in)
├── External/            # IExternalProvider, ExternalProvider (the wire names), ProviderKeys, ExternalProviders, SaidEmail (the email a provider named, and its mark); Providers/ (Google, Microsoft, LinkedIn)
├── Mail/                # LogEmailSender behind Identity's IEmailSender
├── Messages/            # AccountErrorMessage, AccountLogMessage, AccountUserText (ADR 0009)
├── Migrations/          # what `dotnet ef migrations add` wrote; a tool's record, not sized by the file rule
├── Store/               # AccountsDbContext, AccountUserStore, AccountQueue (one request at a time for an account), AccountsMigrator, the design-time factory (names Identity's schema version 3)
├── Tenants/             # TenantHost, ITenantResolver, HostTenantResolver, CurrentTenant, TenantMiddleware
└── Users/               # AccountUser, Tenant, AccountClaimsFactory (the tenant on the cookie)
src/hosts/LouisAgent.Accounts.Contracts/   # AccountInfo, ProfileBody, ProviderInfo, ExternalCodeBody, the Identity bodies (two-factor's too), the passkey bodies, AccountNames (AccountClaims, AccountPages, LoginQuery), AccountJson
src/tests/hosts/LouisAgent.Accounts.Tests/             # pure: the host rule, the options, the cookie, the JSON pins
src/tests/hosts/LouisAgent.Accounts.IntegrationTests/ # against the Docker SQL Server (ACCOUNTS_SQL_TEST_URL)
```

**Migrations.** The schema is EF Core migrations, in `Migrations/`. The host applies them at start-up, along with the
default tenant's row. A schema change is made with:

`dotnet ef migrations add {Name} --project src/hosts/LouisAgent.Accounts --startup-project src/hosts/LouisAgent.Accounts --output-dir Migrations --namespace LouisAgent.Accounts.Migrations`

Run `dotnet tool restore` first, since `dotnet-ef` is in `.config/dotnet-tools.json`. The tool never connects to a
database; it reads the model from the code. If it writes the model snapshot under `LouisAgent/Accounts/Migrations/`,
move it to `Migrations/`.

## Configuration

Accounts run inside a demo's API program, with its people and tenants in SQL Server.

![Where the accounts run: in the API's container, keeping people and tenants in the SQL Server container, and asking an outside provider when its keys are set](diagrams/LouisAgent.Accounts-deployment.svg)

| Setting | Where it's set | Means |
|---|---|---|
| `Accounts:SqlUrl` | the program's user secrets, a secret | The database; unset, no accounts |
| `Accounts:DefaultTenant` | the program's `appsettings.json` | The tenant for a host no row names (default `site`; Puls sets `puls`) |
| `Accounts:CookieDomain` | the program's `appsettings.json` | The cookie's domain; unset, the request's host |
| `Products` | the program's `appsettings.json` | The products and their addresses; at least one when accounts are on |
| `MSSQL_SA_PASSWORD` | Puls's `.env.sql` | The PC's SQL Server, read only by `puls-sql` |
| `ACCOUNTS_SQL_TEST_URL` | shell, CI | The integration tests' server |
| `Accounts:{Google,Microsoft,LinkedIn}:ClientId` and `:ClientSecret` | the program's user secrets; in Azure, the vault | A provider's keys; on only with both ([the guide](../guides/register-a-sign-in-provider.md)) |

**On the PC**, the server is `puls-sql`, in the Puls compose: SQL Server Developer edition, on a Docker volume. It's a
volume because a Windows bind mount makes the non-root server crash at start-up. Its sa password is in
`config/.env.sql`. The integration tests reach it at `ACCOUNTS_SQL_TEST_URL`, and each fixture makes and drops its own
database.

## Tests

There are two test projects. `src/tests/hosts/LouisAgent.Accounts.Tests` needs no server. It covers the host rule,
the options, the cookie's rules, the store's refusal, the mail sender, the 404 at an address no product lists, and
the JSON pinned to Identity's request types. It also covers which email a sign-in proves: `ProviderRoundTrip` takes a browser through each provider's real
handler, there and back, with the provider's answers played by the test in the shape the provider documents.

`LouisAgent.Accounts.IntegrationTests` runs against a real server. It covers the migrations and the per-tenant
rule, the resolver, and the store. It has a test host that does what a program does: register, confirm from the
mail, sign in with the cookie, read `/account/me`, change the name, sign out and delete. The route table is pinned
there too. CI runs it against a SQL Server service container.

The callback and the second step's code run there on `ScriptedProvider`, which writes the external cookie as a
provider's handler would.

Passkeys and two-factor need no device. The passkey routes are proved with a software authenticator the tests write
themselves (`SoftwareAuthenticator`: an ES256 key, a "none" attestation, and the CBOR by hand on
`System.Formats.Cbor`). Two-factor is proved with a TOTP of the tests' own (`Endpoints/TwoFactor/Totp`, RFC 6238).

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

A few smaller limits: one Google account links in one tenant only, and a tenant has at most one host. Identity's own
validation messages, like a password that's too short, come in English whatever the site's language. And the
cookie's `/account/refresh` route (for bearer tokens) is mapped but unused.

## Related docs

[LouisAgent.Api](LouisAgent.Api.md) · [LouisAgent.Web](LouisAgent.Web.md) · [ADR 0045](../adr/0045-typed-answers-and-a-shared-contract.md) ·
[ADR 0087](../adr/0087-identity-is-the-identity-server.md) · [ADR 0088](../adr/0088-a-tenant-on-every-account.md)

---
[Docs index](../README.md) · Related: [Projects](README.md) · [Plans](../plans/README.md)
