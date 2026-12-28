# Configuration: how a host reads its settings

> **Reference.** Where a host's settings come from, and every setting the framework's code reads. **Elsewhere:** a
> demo's own programs and commands in [the coding agent's Setup](../../demos/louis-agent/docs/SETUP.md); choosing a
> model in [Models](MODELS.md).

Every program that runs a host has an `appsettings.json` beside it, and that file is the list of what can be set. It
names every setting the program's composition reads, each at its default, the secrets too with their values left
empty, so you can open one file and see everything there is. Nothing else decides a setting's name: the other places
below only change a value.

## Where a setting comes from

.NET reads a host's configuration from five places, and a later one wins over an earlier one for the same key. So
the order is the order of precedence, lowest first:

1. **`appsettings.json`**, beside the program, every setting at its default. It is in git and holds no secret.
2. **`appsettings.{Environment}.json`**, beside it, only what that environment changes. A local run is `Development`,
   which its launch profile sets, a container on your PC is `Docker`, which compose sets, and Azure runs
   `Production`, the default when nothing names one. These are in git too and hold no secret.
3. **Your user secrets**, read only in `Development`. They live in your user profile, outside the repository, in a
   store the program's project names with `<UserSecretsId>`.
4. **The environment**: a shell's variables, compose's lines, Azure's env. A key's colons become double underscores
   there, so `Llm:Profile` is `Llm__Profile`.
5. **The command line**, for a host that passes it on.

A setting is read once, as the host starts, into the options class of its section, and checked there. A value that
can't be right, a word a choice doesn't know, a number out of its range, an address that isn't one, stops the host
with one line that names the key. A blank value is none, as if the key weren't there, so the empty secrets in
`appsettings.json` change nothing until you give them a value.

A local run is started from its program's folder, as Rider does, so the relative paths in its development file,
`../../logs` and the like, are from there. A console program started from anywhere else finds no `appsettings.json`
and stops at once, saying so. A web program does the same when its content root has none; `dotnet run --project`
sets the content root to the project's folder, so it finds its file wherever you type it.

## Secrets

A secret is never in a file of the repository. On your machine it is in a user-secrets store: the coding programs,
the orchestrator and the usage probe share `louis-agent`, each of the two sites keeps its own, `louis-agent-site` and
`louis-agent-framework`, and the starter keeps `louis-agent-starter`, so a site copied from it reads none of the
others' keys.

```bash
dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey" "your key" --id louis-agent
dotnet user-secrets list --id louis-agent
```

A container can't see your user profile, so each stack has a `docker/settings.ps1` that writes the secrets its compose
file reads from the store: the demo's `secrets.env` into the folder its `config/.env` names as `SECRETS_FOLDER`, and
the sites' `secrets.site.env` and `secrets.framework.env` into the one theirs names as `SITE_SECRETS_FOLDER`. Each
folder is an absolute path outside every repository, since the agent's containers mount the repo and can read what
lies in it, and the script never prints a value. Each stack starts through its `docker/up.ps1`, which hands compose
that folder. Run it again after any change to the store. A value holding a `$`, a `#`, a quote or a line break stops it,
naming the key: compose would expand the `$`, cut the value at ` #` or end it at the quote, so the container would get
something other than what you set. Azure reads the sites' secrets from the vault `puls-keys` through
each app's yaml, each env line named for the setting it gives (`Llm__Profiles__anthropic__ApiKey`); `deploy.ps1 secrets`
fills the vault from each site's store ([Deploy the sites](guides/deploy-the-sites.md)).

The starter's stack is the third: its API with accounts on, SQL Server for the people and MongoDB for their chats.
Its `demos/starter/docker/settings.ps1` writes `secrets.api.env`, `secrets.sql.env` and `secrets.mongo.env`, one for
each service, into the folder `demos/starter/config/.env` names as `STARTER_SECRETS_FOLDER`. Copy `.env.example`
beside it to `.env` and name the folder there. Set four secrets in the `louis-agent-starter` store, then write the
files and start the stack:

```bash
dotnet user-secrets set "Api:ApiKey" "a key of your own" --id louis-agent-starter
dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey" "the model's key" --id louis-agent-starter
dotnet user-secrets set "Stack:SqlPassword" "a password" --id louis-agent-starter
dotnet user-secrets set "Stack:MongoPassword" "another password" --id louis-agent-starter
pwsh demos/starter/docker/settings.ps1
pwsh demos/starter/docker/up.ps1 up -d --build
```

The API then answers on `http://127.0.0.1:5102`. Each password is 12 to 128 characters of small letters, digits, and
capitals or `.`, `_`, `~` or `-`, with at least one of each of those three kinds. A database takes its password the
first time it starts on an empty volume, and keeps that one.

## Every setting

The settings are in sections, one options class each. The sections a program reads depend on what its composition
adds: an API program reads `Api`, the MCP server `Mcp`, a pack its own section under `Packs`. Its `appsettings.json`
shows exactly which.

### `Agent`: the engine's own

| Setting | Meaning |
|---|---|
| `WorkspaceRoot` | The folder the file tools work in. None given, the repository's root, else the folder the host starts in |
| `SkillsDirectory` | The skills folder the agent reads and writes, set on the one host that owns the skills, the API ([ADR 0141](adr/0141-one-process-owns-the-skills.md)). None, the working folder, then `/app` |
| `SkillsSeedDirectory` | The seed the owner plants into a skills folder not yet seeded, adding only what it lacks and writing its version last, and whose newer version only `POST /v1/skills/seed` takes in. None, no seed; a folder that isn't there stops the host |
| `SkillAuthority`, `SkillAuthorityApiKey` | On every host but the owner: the API that owns the skills, an `http` or `https` address, and its key, a secret. Set, the host opens no skills folder and asks the owner for each skill, refusing when it can't be reached; an address of another scheme stops the host |
| `LogDirectory` | Run logs, the usage ledger, `usage-YYYY-MM.jsonl`, and in its `audit/` folder the audit record of every tool call, `format-4/audit-YYYY-MM.jsonl`, unless `AuditDirectory` names another ([ADR 0144](adr/0144-auditable-tool-execution.md)). None, no run file and no ledger, with a warning; and unless `AuditDirectory` names a folder or the program gives the host an audit sink of its own, the host doesn't start, since no tool could be recorded and none would run, and its message names both settings |
| `AuditStore` | Which store keeps the audit record: `file` (the default, in the folder below) or `mongo`, a database, which the program must compose with `.MongoAudit()` and which reads the `AuditMongo` section. `mongo` with nothing composed, or beside a program's own sink, stops the host, naming the setting |
| `AuditDirectory` | Where the audit record is kept, apart from the log folder. None, the default, keeps it in `LogDirectory`'s `audit/`. Each program's `appsettings.Docker.json` names `/audit`, the volume its container mounts there on its own, beneath no folder the agent's tools can write. A folder with a link anywhere on the way to it stops the host at start |
| `AuditHashKey` | The key the audit record hashes an operator's argument values under, a secret: base64 of 32 to 64 random bytes. None, the default, makes a key for each run, never written, so a hash matches only while that run lasts. It is never used for a visitor's values, which always hash under the run's own key. Hashing pseudonymises, it doesn't anonymise: equal values under one key hash alike, so equal visitor values are linkable within one run, and across visitors and operators too when no key is set. A key set wrong stops the host |
| `LogContent` | What a log line shows of the values it was given: `hashed` (the default, a keyed hash and the length, so a log shows what ran and how it ended, never what it was given) or `full` (the values, only on your own machine) ([Debug and logs](guides/debug-and-logs.md)) |
| `ConsoleLog` | Which log lines are on the console: `all` (the default) or `warnings`, only warnings and errors, for a program whose screen is a chat. The run's log file and a collector aren't touched by it, so set `LogDirectory` with it ([Debug and logs](guides/debug-and-logs.md#logs)) |
| `UsageLedger` | `true` (the default) records every model request's tokens and cost; `false` turns it off, and with it every usage line |
| `UsageInChat` | `true` adds each turn's usage line to the chat in Rider, after the answer. The CLI and the web always show it |
| `StreamPace` | `true` paces a turn's text on its way out of the engine, in whole words at a steady pace, for every reader of that host; the API then answers `Stream-Paced: on`, and the framework's web leaves its own pacer off, so the words are paced once |
| `PricesFile`, `PricesUrl` | The price table: from the address when it answers within the host's wait (an API's `GET /v1/prices`), else from the file. Neither, and costs are recorded as unknown (`null`), with a warning; a table that isn't one stops the host |
| `RatesUrl`, `RatesFormat`, `RatesFile` | Exchange rates for showing costs in another currency: from the address (Frankfurter's, the ECB's daily rates, by default; an empty value turns it off), read by its format's mapper, `frankfurter` or `rates-json` (another louis-agent's `GET /v1/rates`), else from the file. The ledger always keeps what was charged |
| `HostCulture`, `DisplayCurrency` | The culture whose region's currency costs are shown in (`en-ZA` shows rand), or a currency named outright (`EUR`), which wins. A container can't see your PC's region, so a program's files name it; `usage-probe -- --host-culture` says the line to add |
| `HostTimeZone` | The time zone `GetToday` and the API's place line use when the user shared none, an IANA name (`Africa/Johannesburg`); one the machine doesn't know stops the host. None, the machine's own |
| `WebSearchProvider` | `tavily`, `google`, `searxng` or `duckduckgo` (`ddg` too). None picks Tavily when its key is set, else Google when its key and engine are, else SearXNG when its address is, else DuckDuckGo. SearXNG is for development and benchmarks only |
| `TavilyApiKey`, `GoogleSearchApiKey`, `GoogleSearchEngineId` | The search engines' keys, secrets. Tavily also reads a rendered page when it is the renderer |
| `SearxngUrl` | The SearXNG we run ourselves |
| `PageRenderer`, `BrowserUrl` | `chrome` or `tavily` for `ReadRenderedPage`. None picks Chrome when the headless Chrome's DevTools address is set, else Tavily |
| `BrowserUserAgent` | What that browser tells every site it reads: who reads and why, with a public page to learn more. None, Chrome's own. Never a person's name or place |
| `WebReplay`, `ReplayDirectory` | The default web of a session that sends `replay`, an eval's: `off` (the default), `record` or `replay`; and where the saved pages live, on the machine that made them. No folder keeps no recordings, and a recording or a replay is refused. A live chat is never recorded |
| `ToolSearch` | Whether a chat keeps most of its tools out of the model's sight until it searches for them, on a provider that can (Anthropic): `auto` (the default, on past ten tools that could wait), `on` or `off` |
| `AgentPeers` | Other louis-agent APIs this one may ask agents on, by name: `"Agent": { "AgentPeers": { "self": "http://localhost:8080" } }`. With more than one, this instance is `self`, and an address names another server before a colon (`partner:shop`). The agents an identity may ask are in its code |
| `PeerKeys`, `DefaultPeerApiKey` | Secrets: each peer's own key by its name, and the key sent to a peer with none of its own. Neither guards this host. A blank key counts as none. A peer in `AgentPeers` with neither stops the start, named, since every louis-agent API asks for a key |
| `RolesEnabled` | The roles this instance may use, each a subagent's address (`louis-agent/voice`, `triage.sorter`); another is refused as unknown, and `GET /v1/roles` lists only these. Empty, every built-in one |
| `LookupLlms` | The model a lookup agent runs on, by its address: a profile, `instance` for the host's own, or a cascade cheapest first, as a list. `*` names every one not named. Every profile must be listed under `Llm:Profiles`, else start-up stops; none, no `minions` toolset |
| `Scripts:RunAs` | The user every process a tool or a skill starts runs as, one that can't write the skills or read the host's secrets; on Linux the host must be root to start a process as another user. None, the host's own user, which is all Windows allows; a user the machine doesn't have stops the host |
| `Scripts:PythonPath`, `Scripts:PythonVenv`, `Scripts:PowerShellPath`, `Scripts:BashPath` | The interpreters every script runs with, a skill's or a shell tool's, so both run the same Python and install into the same virtual environment. Each is found on the machine when none is given; WSL's bash is never used |

### `Llm`: the models

| Setting | Meaning |
|---|---|
| `Profile` | The profile this host runs, one of those listed below |
| `Profiles:{name}:Provider`, `:Model`, `:Endpoint` | A model and where it runs: `anthropic`, `ollama` or `openai-compatible` ([Models](MODELS.md)). Every profile listed is loaded at start, and a session may name any of them |
| `Profiles:{name}:ApiKey`, `:WorkspaceId` | Its key, a secret, and Anthropic's workspace, only if the key isn't scoped to one |
| `Profiles:{name}:Thinking` | Visible reasoning: `off`, `low`, `medium` or `high` (`medium` for Anthropic, `off` otherwise, by default) |
| `Profiles:{name}:Cache`, `:CacheTtl` | Prompt caching on Anthropic, on by default, and the cached prefix's lifetime, `5m` or `1h`, chosen with `usage-probe -- --cache-gaps` |
| `Profiles:{name}:SupportsTools` | Forces tool calling on or off; none, it is inferred from the model |
| `Profiles:{name}:MaxRetries`, `:Timeout` | How many more times a model that was busy before it said anything is asked again (2), and how long one request may take (10 minutes, for a slow local model) |

### `Limits`: what one turn, one ask and one read may take

`Limits:Turns`, `Limits:Delegation`, `Limits:Host` and `Limits:Web` hold every limit the engine keeps: a turn's tool
rounds and output tokens, how deep an ask may go and how long a lookup agent may take, a skill script's and a fetch's
waits, a page's size, how long a tool call waits for the audit file's lock, `Limits:Host:AuditLockTimeout`, and how
many characters of a marked argument the audit record keeps readable, `Limits:Host:AuditReadableCharacters`, 256,
which a host may lower and never raise. Each
is at its default in `appsettings.json`, with the range it must fall in; a value outside it
stops the host, naming its key. `Limits:Host:AuditRetentionMonths` defaults to zero, which keeps all audit months.
Set a positive count to retire older months on startup when recovery no longer needs them. Back up the audit folder
with its retention anchor. Where a tool's description tells the model a limit, it says the host's own number.

### `Api`: the HTTP API

| Setting | Meaning |
|---|---|
| `ApiKey`, `Auth` | The API's key, a secret: every call but the open ones sends it as `x-api-key` or `Authorization: Bearer`. Without it the API refuses to start, unless `Auth` is `off`, which is for a development machine whose ports stay on `127.0.0.1`: with no key it answers only requests made to `localhost` or a loopback address, and under `/v1` none that a browser says comes from another site; a key that is set is checked either way. With accounts on, a host with no key and `Auth` `off` doesn't start |
| `Admin:Key` | The admin portal's key on a host without accounts, a secret; it falls back to `ApiKey`, and with neither the portal is closed. With accounts on it opens nothing: the portal is [the operator's](#the-operator) |
| `Door:Identities`, `Door:SessionsPerDay` | The guide's door: the identities a visitor may open a session as with no key and no sign-in, and how many such sessions one address may open a day, under one cap across them all. None, or 0, shuts the door; past it the API answers 429. Behind a proxy set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, or every visitor has the proxy's address and they share one count |
| `Door:VisitorSalt` | A secret key: with it, a visitor's requests carry a `visitor` tag on the ledger, an HMAC of their address and the UTC day, never the address. None, no visitor is tagged |
| `Door:MessagesPerChat`, `Door:MessageCharacters` | How many messages a visitor may send in one chat, 50, and how long each may be in characters, 24,000, the page it carries and what is attached counted with its words, each attachment as the prompt writes it. Past the count the API answers 429, past the length 413, both in plain words. Each is a whole number of 1 or more; anything else stops the host as it starts, naming the key. The key and a signed-in person aren't held to them |
| `Sessions:Store`, `Sessions:Url`, `Sessions:Retention` | Where the chats are kept: `memory`, the default, where a restart ends every chat, or `mongo` at the address given, where a chat is read back on its next message; and how long an idle chat is kept, 30 days by default |
| `SiteAddress:Address` | A site's one address (`https://louis-agent.dev`): every page's canonical link is on it, and a page asked for on another host answers a 301 there. None, a page answers on whatever address it was asked at |
| `Limits:…` | The API's own limits: how long an idle chat stays in memory, what a chat may send and keep, what its routes read |

### `Products`: the products a host serves

A host that serves a product names it here, one entry for each, under an id of your choosing. The address a request
came in on then says which product it asks for. A host with accounts needs at least one.

| Setting | Meaning |
|---|---|
| `{id}:Hosts` | The host names the product is reached at, such as `shop.example`, without scheme, port or path. None by default, and a named product needs one or more |
| `{id}:Audience` | `customers` (the default) or `operator`, the one who runs the host |
| `{id}:Tenant`, `:OpenTenant` | The operator's product names its `Tenant`, a customers' one may name an `OpenTenant`. Both empty by default. No `OpenTenant` may be an operator's product's `Tenant`: the start stops and names both settings |
| `{id}:Identity`, `:Toolsets` | The product's own agent and toolsets. Both empty by default |

```json
"Products": {
  "shop": {
    "Hosts": [ "shop.example", "localhost" ],
    "OpenTenant": "shop"
  }
}
```

The host acts on the addresses. With accounts on, it uses the tenants too. As it starts, it makes each tenant a
product names, as `Tenant` or `OpenTenant`, and gives that tenant the product. It does so only when the two never had
a row, so a product somebody took away stays away. A new account made at a product's address joins that product's
`OpenTenant`, as a member.

A sign-in belongs to the product it was made at, and a signed-in person chooses which of their own tenants to work in.
The host reads and checks `Identity` and `Toolsets`, and nothing uses those two yet.

The coding demo's API names a product `coding` and the starter's a product `starter`, each at `localhost` and
`127.0.0.1`. The starter's also names `starter-admin`, the operator's, at `admin.localhost`. Every other program names
none unless you add one. What is refused at an unlisted address, and what stops the start, is in
[the API's doc](projects/LouisAgent.Api.md#configuration).

### The operator

The operator is whoever runs the host: they read every product's talks and set its budgets. On a host with accounts
that is a person, not a key. The admin routes, the shared workspace and its git open for a signed-in operator at the
address of a product whose `Audience` is `operator`.

`Accounts:Operators` lists who that is, by the ids of their accounts, and is empty by default. Nothing else makes
somebody the operator. The operator also needs a second step, a code from an authenticator app or a passkey, done no
longer ago than `Accounts:SecondStepMaxAge`: `12:00:00` by default, from `00:05:00` to `1.00:00:00`. A recovery code is
no second step, and no browser is remembered for an operator.

The first operator sets up their second step while their account is still an ordinary one, and only then does their id
go into `Accounts:Operators`. An operator who lost it signs in with a recovery code, and then has
`Accounts:RecoveryMaxAge`, `01:00:00` by default, from `00:05:00` to `1.00:00:00`, to set up a new one in that browser.
Both ways, and what to do when they don't work, are in [Spawn a site](guides/spawn-a-site.md#become-the-operator).

`Accounts:RecoveryMaxAge` also sets how long a new authenticator app waits for its first code, for anybody's account.
Until that code, the old app and the recovery codes left keep working.

Reload any admin tab that was open before you turned accounts on.

A host without accounts keeps `Api:Admin:Key` and reads neither setting.

### The keys behind every sign-in

A sign-in is a cookie, and the host reads it only with the key it was made with. `Accounts:SignInKeysDirectory` names
the folder those keys are kept in, and it is empty by default. With accounts on, a program outside Development needs a
folder that only the app's own user can reach, or it doesn't start. Name one that lasts through a restart, such as a
Docker volume, since the start can't tell that for you. Development alone starts without one, and the log warns you.

Every copy of the API names the same folder, shared between them. Copies with a folder each can't read each other's
sign-ins, so people are signed out at random.

Two more things keep the folder away from the agent. When `Agent:Scripts:RunAs` names a user, the start asks that this
user doesn't own the folder and can't read it, write in it or go into it. It asks about each folder above it too: that
user must not own one, or write in one. A sticky folder such as `/tmp` passes, but not where a link on the way lies in
it. Outside Development, name a user of its own there, which works on Linux; while it is empty the log warns you. And a
program that takes the accounts with `.Accounts()` doesn't start while the folder is `Agent:WorkspaceRoot` or lies
inside it, since the agent's file tools work there. It doesn't start either when no workspace is named or a path can't
be followed.

When the start refuses, its message names the folder. If it is the keys' folder, make the app's own user its owner,
with mode 700. If it is a folder above, make that one the app's user's or root's, with nobody else writing in it. Or name
a folder somewhere else, though not in `/tmp`, which a machine empties.

`Accounts:SignInKeysCheckTimeout` is how long the start waits for each of those questions about the user: `00:00:10` by
default, from `00:00:01` to `00:01:00`. A value outside that stops the start, and the message gives the range. A later
answer stops it too, and no value switches a check off.

Where the folder holds no key to use, one copy of the program at a time makes it, under a lock in the accounts'
database. A copy waits a minute at most for its turn, then stops, and its message says what to do.

On a new server with no database yet, start one copy, wait until it is up, when its `/health` answers, and then start
the others. If two made the database at the same moment, one of them stops and has to be started again. The database may
then be left with `READ_COMMITTED_SNAPSHOT` off, the SQL Server option a new database of the accounts has on, which lets
a read go on while another write is under way. Look, with your database's name:

```sql
SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = N'LouisAgentStarter';
```

If it says 0, stop every copy of the API, and put it on from the `master` database:

```sql
ALTER DATABASE [LouisAgentStarter] SET READ_COMMITTED_SNAPSHOT ON;
```

The statement wants no other connection to that database, and waits while there is one
([ALTER DATABASE SET options](https://learn.microsoft.com/en-us/sql/t-sql/statements/alter-database-transact-sql-set-options)).

The starter's stack and the coding demo's mount a volume of the API's own at `/sign-in-keys`, and their Docker settings
name it. How the checks work is in [the accounts' doc](projects/LouisAgent.Accounts.md#3-the-cookie).

**Upgrading a product that has accounts.** Name the folder before the new version starts, or it won't. Its first start
signs everybody out, and each person signs in again, once. A link already sent to confirm an account or reset a
password stops working too, so that person asks for a new one.

**Backups.** The keys aren't encrypted where they lie, so keep a copy of the volume as you keep a password. If the keys
are lost, everybody signs in again and the links already sent stop working. Accounts, passwords and chats are in the
databases, which the keys don't touch. On the starter's stack, `down -v` deletes the people, their chats, the keys and
the audit record.

### Upgrading an accounts database

An accounts database that holds accounts isn't upgraded until you say a copy of it was taken. No older version runs
on the database afterwards, so the copy is the way back. A database with no accounts is upgraded by itself.

First, set up the host:

- Name your products in [`Products`](#products-the-products-a-host-serves).
- Name your old tenant as your product's `OpenTenant`, or as its `Tenant` when the product is for the operator, never
  both. Your old tenant is what `Accounts:DefaultTenant` said, or `site` if you never set it. That setting is gone.
- Know what `OpenTenant` opens: whoever registers at the product's address joins that tenant as a member, as every new
  account did under `Accounts:DefaultTenant`.
- Name [the folder for the sign-in keys](#the-keys-behind-every-sign-in). Outside Development the new version doesn't
  start without it.

Then upgrade:

1. Start the new version. It stops, changes nothing, and says how many accounts there are and which name to set.
2. Stop every copy of the old version.
3. Take a copy of the database.
4. Set `Accounts:CopyTakenBefore` (in the environment, `Accounts__CopyTakenBefore`) to the name the error gave.
5. Start the new version again.

The name is that of the upgrade, so the next upgrade asks for another one, and a name left set does no harm. The host
can't see whether a copy was really taken. It takes your word.

If people join your site only by invitation, name your old tenant as `OpenTenant` for step 5 only, in the environment
(`Products__{id}__OpenTenant`). If step 5 stops on shared emails or names, keep it for the start that does upgrade.
Do that start while nobody outside can reach the site, because whoever registers meanwhile joins your old members.

Close the site before step 2, while the old version still runs, for example by stopping its proxy or ingress. Then open
each of its addresses from a phone that isn't on your network. None may answer. Checked now, silence means the site is
closed, not just that nothing is running.

Then take the setting away and start again, and only after that open the site. Your old members' tenant keeps the
product, and a new account joins no tenant. Keep the product's id the same in both starts. Registering itself stays
open to anybody at `/account/register`, and such an account belongs to no tenant.

If two accounts share an email or a user name, step 5 stops too. It changes nothing and lists the accounts by their
ids. To settle it:

1. Start the old version again.
2. Give one account of each pair another email or user name, which keeps both. Deleting one loses what hangs on it,
   such as its passkeys.
3. Stop the old version and take a new copy, because the first one is now out of date.
4. Start the new version.

The upgrade makes each account a member of the tenant it had, with its id, password, passkeys and logins as they were.
[The accounts' doc](projects/LouisAgent.Accounts.md#11-storage) tells how.

After this version everybody signs in again, once. Two changes are behind it, and together it is still once: a
sign-in now belongs to a product's id, and [its keys now stand in the folder you name](#the-keys-behind-every-sign-in).
Giving a product another id later signs its people out. `Accounts:CookieDomain` is no longer a setting.

After the start, look in the log for a warning that a tenant has members and no product. It matters: those people can
sign in, but they are in no tenant until theirs gets a product. If they had a web address of their own, name a product
with that address, and name the tenant there.

### The other sections

| Section | What it holds |
|---|---|
| `Mcp` | The MCP server: `Transport`, `stdio` (the default) or `http`, and over HTTP its own `ApiKey` and `Auth`, as the API's; without its key it refuses to start, unless `Auth` is `off` |
| `McpServers` | Other MCP servers whose tools the agent uses, in a program that says `AddMcpServers()`: under `Servers`, each one's `Address`, `Tools`, `Hash`, `Trusted`, `ReadsLinks` and `Skill`; under `Limits`, how long connecting, listing and a call or a read may take, how often a server is asked, how large a reply may be, and how many of a server's links a chat keeps and for how long. A server with no `Hash` is off until a person has read its tools ([Use a server's tools](guides/use-a-servers-tools.md)) |
| `Acp` | Rider's ACP server: `MountMappings`, `host-path=container-path` pairs such as `C:\Code=/repositories`, so Rider's paths resolve in a container; `Rider:Endpoint`, `Rider:AutoDiscover` and `Rider:ProjectPath`, for Rider's MCP tools, which it lists in its log; `Limits:AttachmentCharacters` |
| `AuditMongo` | The MongoDB audit store, read when `Agent:AuditStore` is `mongo`: `Url`, its database's address signing in as the store's own user, a secret given only through the environment (`AuditMongo__Url`), missing or unreadable stopping the start; and `WriterLease`, how long a writer counts as alive after each renewal (30 seconds, from 5 seconds to 10 minutes). A nonzero `Limits:Host:AuditRetentionMonths` beside it stops the start too. The setup a person runs first is in [its doc](projects/LouisAgent.Core.Audit.Mongo.md#6-the-setup-a-person-runs) |
| `Accounts` | Signing in: `SqlUrl`, the accounts' database, a secret; `CopyTakenBefore`, empty by default, your word that a copy was taken before [an upgrade](#upgrading-an-accounts-database); `SignInKeysDirectory`, empty by default, [the folder the sign-in keys are kept in](#the-keys-behind-every-sign-in); `SignInKeysCheckTimeout`, how long each check of that folder and of those above it may take, `00:00:10` by default, from `00:00:01` to `00:01:00`, anything else stopping the start with the range in the message; `MaxPasskeys`, the most passkeys an account can have, `10` by default, from `1` to `50`, anything else stopping the start with the range in the message, where an account that has more keeps them all and signs in with each, and one more is refused until one is taken off; `Operators`, empty by default, the account ids of [the operator](#the-operator); `SecondStepMaxAge`, how long the operator's second step counts, `12:00:00` by default, from `00:05:00` to `1.00:00:00`, anything else stopping the start with the range in the message; `RecoveryMaxAge`, how long after a recovery code an operator may set up a new second step, `01:00:00` by default, from `00:05:00` to `1.00:00:00`; and each provider's `ClientId` and `ClientSecret` under `Google`, `Microsoft` and `LinkedIn`. A provider with half its keys, or an address that can't be read, stops the start ([Register a sign-in provider](guides/register-a-sign-in-provider.md)). With accounts on, the host also needs a product in [`Products`](#products-the-products-a-host-serves) |
| `Evals` | The evals: `DataFolder`, where their runs are kept, `JudgeProfile`, `JudgeModel` and `JudgeThinking`, the profile, model and effort every run is judged on (Anthropic's, Sonnet 5.5, thinking high), and `TurnTime`, how long the agent may take over one turn ([Run an eval](guides/run-an-eval.md)) |
| `Now` | The `/now` page's `GitHubToken`, optional and read-only: the calls that list the repository's commits count against its own limit rather than the 60 an hour GitHub allows an address ([its doc](projects/LouisAgent.SiteNow.md#configuration)) |
| `Site` | A site's own `DataFolder`, where its host keeps what an admin saved, such as the CV |
| `Packs:Docs` | `Root`, the folder the docs are under, which the tools never leave; none, the `docs` toolset is off ([its doc](../../packs/docs/projects/LouisAgent.Packs.Docs.md#the-setting)) |
| `Packs:Leads` | `To`, where a visitor's lead is mailed (none, the `leads` toolset is off), `From`, the verified sender, and `ApiKey`, Resend's, a secret; without it the lead goes to the log ([its doc](../../packs/docs/projects/LouisAgent.Packs.Leads.md#settings)) |
| `Packs:Triage` | `Runs`, `People` and `Departments`: where a run's steps and a case raised to a person are written, and the departments file; without all three the `triage` toolset is off ([its doc](../../packs/docs/projects/LouisAgent.Packs.Triage.md#the-settings)) |

The orchestrator's own section, `Orchestrator`, is in [the coding agent's
Setup](../../demos/louis-agent/docs/SETUP.md#the-coding-agents-own-settings). One tool reads a variable of its own:
`CHROME_PATH` names the browser the film export drives (`src/tools/LouisAgent.FilmExport`); without it, a Chrome for
Testing is downloaded once.

## Adding a setting

A setting is a property on its section's options class, with its default, and a range or a check where a value could
be wrong; a choice is an enum the binder reads by name, a text reads blank as none. Then the golden test of every
program that binds the section fails until its `appsettings.json` is written again from what the composition binds:
run the program's tests with `LOUIS_UPDATE_GOLDEN=1` and read the diff. A value a local run, a container or Azure
needs goes in that environment's file, a secret in the user secrets, never in a file of the repository.

## CI

CI sets its secrets as environment variables, which win over the files:

```yaml
env:
  Llm__Profiles__anthropic__ApiKey: ${{ secrets.ANTHROPIC_API_KEY }}
```

The unit tests need no secrets, network or Docker.

## Security

Never paste a key into a file of the repository, a commit, a pull request or a chat. Secret files are off limits to the
agent too: its file tools can't read or write `.env*` files (but a template such as `.env.example`), any file ending
in `.env`, such as `secrets.env`, a secrets file such as `secrets.json` or `secrets.yaml`, or key and credential
files. A program's `appsettings` files are
committed and hold no secret, so the agent may read and change them; a test fails if one ever holds a value under a
secret's key.

## Troubleshooting

**"The profile's ApiKey … is required for provider 'anthropic'".** The store holds no key for the profile the host
runs. `dotnet user-secrets list --id louis-agent` shows the keys it holds, never print them anywhere else; in a
container, run the stack's `docker/settings.ps1` and recreate the container with `up -d`.

**"There is no appsettings.json in …"**. A program was started where its content root holds no `appsettings.json`:
a console program outside its folder, or a published web program from another folder. Start it from the program's
own folder, as Rider does.

**A container doesn't see a new secret.** A `restart` keeps the container's old environment: run
`docker/settings.ps1`, then recreate it with the stack's `docker/up.ps1 up -d`.

**"must include the anthropic-workspace-id header"**. Set the profile's `WorkspaceId` in the user secrets.

---
[Docs index](README.md) · Next: [Models](MODELS.md)
