# Deploying the framework's two sites to Azure Container Apps

> **How-to.** How louis-agent.dev and framework.louis-agent.dev get to Azure, what runs there, where their secrets
> come from, and what to do the first time an app goes live. **Elsewhere:** the pictures in
> [the sites in Azure](../architecture/deployment-in-azure.md), the local stacks in
> [the site's docker/](../../site/docker/docker-compose.yml), every setting in [Setup](../SETUP.md), the two sites
> in [LouisAgent.Site](../projects/LouisAgent.Site.md) and
> [LouisAgent.SiteFramework](../projects/LouisAgent.SiteFramework.md).

![Deploy the sites: a merge releases both unless it changed only .claude, the same verbs from the PC, an app's secrets, clearing old images away, its first release, its domain, rolling back](diagrams/deploy-the-sites.svg)

Two websites run in Azure, and both are built on the framework. louis-agent.dev sells websites with agents, and its
agent is the public Orbi. framework.louis-agent.dev teaches the framework, and its agent is the framework Orbi. Each
is one Azure Container App that sleeps when nobody visits, so the first visitor after a quiet spell waits a few
seconds for it to wake.

One script, `src/site/deploy/azure/deploy.ps1`, beside the two apps' yaml, does every job, and one GitHub
workflow runs it on a merge. So in practice you merge a pull request and both sites go out, unless it changed only
files under `.claude`. Beside the script, one Bicep file, `main.bicep`, describes everything the two apps stand on in
Azure, so that can be made again from code too. This guide first says what is in Azure, then how a release works and
how old images are cleared away after it, then the jobs you do by hand: the first time an app goes live, its domain,
its secrets, rebuilding everything from nothing, and rolling back.

## What is in Azure

Everything is in South Africa North, in two resource groups. The two apps and their environment have
`rg-louis-agent-za` to themselves, on no network of ours, since an environment on a network of its own is billed a
load balancer and a public IP. What the apps share, the registry, the vault, the storage, the identity and the logs,
is in `rg-puls-za`. Those names start with *puls* because Puls was deployed here first. Since FX122 Puls isn't deployed: `mypuls.co.za` is a "coming soon" page on a free Static
Web App, published by a workflow of Puls's own repository, [`puls`](https://github.com/bosbevk/puls), which holds the
page. The VM, the Azure SQL server and Puls's app went
then, and their story is in git, FX122 and ADRs 0095 and 0098.

| Resource | Name | What it does today |
|---|---|---|
| Environment | `louis-agent-env`, in `rg-louis-agent-za` | The Container Apps environment both apps run in, on the Consumption profile and no network of ours, with its static IP and its OpenTelemetry agent |
| louis-agent.dev | `louis-agent-app` | The site's host on the image `louis-agent-site`, from `src/site/deploy/azure/louis-agent-app.yaml` |
| framework.louis-agent.dev | `louis-agent-framework-app` | The framework site's host on the image `louis-agent-site-framework`, from `src/site/deploy/azure/louis-agent-framework-app.yaml` |
| Identity | `louis-agent-app-identity` | What both apps read the vault with: Key Vault Secrets User on `puls-keys` |
| Vault | `puls-keys` | Every secret value; the apps hold only references to them |
| Registry | `acrpulsza` | The images; the environment pulls them as itself |
| Storage | `pulsstorage`, the share `louis-agent-workspace` | Mounted on the environment as `louis-agent-vol`; each app's logs and louis-agent.dev's saved CV |
| Logs and traces | `puls-logs`, `puls-insights` | Each app's logs, and its traces through the environment's agent (F52) |
| Chats' database | `louis-agent-chats` | Both sites' chats, in one database (F43.1): DocumentDB on its free tier, one node and 32 GB, with no backup; it pauses after 60 days with no use |

Everything in the table but the two apps is described in `main.bicep`. It takes every name as a parameter, and our
own names, the ones above, are in `main.bicepparam` beside it, so another business deploys the same file with a
parameters file of its own. Most parts come from Microsoft's Azure Verified Modules, each pinned to a version. The
environment is plain Bicep, in `apps-environment.bicep`, which `main.bicep` deploys into the apps' group, since the
environment's module has no setting for the telemetry agent. Each part is told what stands wherever a module's default
differs, so a deploy over the running sites changes nothing. The file also gives the rights a release needs: the
apps' identity reads the vault, the environment pulls from the registry, the release identity makes and updates the
apps in their group and lists the vault, and the person who fills the vault manages its secrets. CI builds and lints the file on every pull
request, and deploys nothing.

The two apps share one identity and one share on purpose. Microsoft lets one user-assigned
identity serve several resources, and lets several apps mount one share, each in a folder of its own, so a second
site needed nothing new in Azure but the app.

## How a release works

`deploy.ps1 release -App <app>` does three things, in this order. It makes the folders the app's entry names on the
share, so a first release finds them. It builds the image with Docker where it runs, tagged with the date and time,
and pushes it to the registry: on the release's runner that build costs nothing, where a build in the registry is
paid by the minute. So a release from your PC needs Docker running. While an image builds it installs one package,
curl, for its own health check, and it takes that from Azure's mirror of Ubuntu's packages,
`azure.archive.ubuntu.com`, so a release builds while Ubuntu's own servers are down. And it fills in the app's yaml and creates or updates the app as the next
revision, `vNNN`, one more than the highest it has ever had (FX123).

![A release: the folders its entry names, the image built with Docker and pushed to the registry, then the yaml filled in and the app updated as its next revision, until /health answers](diagrams/deploy-the-sites-flow.svg)

What makes an app an app is its entry in the script's table, `$Apps`: its image and Dockerfile, its yaml, its config
folder and its secrets file, the identity it reads the vault with, its share and the folders on it, its hostname, and
the suffix on the vault secrets that are its own. A second site was one more entry, not new code.

Filling in the yaml is where the secrets come in. `update` lists the names the vault holds, writes a `secrets:` block
of references to them, and adds an environment line for a key the app can run without only once the vault has it, so
a missing key never stops a revision (FX86, FX87). It also passes this checkout's commit to the build, so commit
before you build. An app is up when `/health` answers 200.

## A merge releases both sites

A merge to `main` runs `.github/workflows/deploy-sites.yml`, unless it changed only files under `.claude`, Claude Code's
skills and rules. *Actions → Deploy the apps → Run workflow* runs it any time from `main`. The workflow releases
louis-agent.dev first, then framework.louis-agent.dev, one job on one queue, so two merges never release at once and
one never stops another half-way. If louis-agent.dev's release fails, the job stops there and the framework's isn't
tried. If the framework's fails, louis-agent.dev is already out. The run's summary lists each app's running revisions.

Nothing under `.claude` reaches an image, since `.dockerignore` keeps it out, so a merge of only those files has nothing
new to release. A merge that changes docs still releases, since the guide on both sites answers from the image's copy of
them. After a failed release, a merge of only skills doesn't try it again, so use the button.

The workflow signs in to Azure by OpenID Connect. GitHub signs a short-lived token for the run, and Azure trusts it
only for this repo's `main` branch, so GitHub stores no password. The identity it signs in as, `github-puls-deploy`,
is Contributor on `rg-puls-za`, which lets it push to the registry, read the storage key to make a folder, and
create or update an app. It is also Key Vault Reader on `puls-keys`, so it can read the secrets' *names*, never a
value. The verbs that read files kept off git, `secrets` and `domain`, stay on the PC. The why is
[ADR 0097](../adr/0097-puls-deploys-from-github-without-a-password.md).

That identity was made once, from the PC, signed in with `az login` as the subscription's owner, in PowerShell:

```powershell
$sub = az account show --query id -o tsv
$tenant = az account show --query tenantId -o tsv
$appId = az ad app create --display-name github-puls-deploy --query appId -o tsv
az ad sp create --id $appId -o none
# The trust: tokens GitHub signs for bosbevk/louis-agent's main branch, and nothing else. A file, since az is a
# batch file on Windows and cmd mangles quotes in JSON on a command line.
$fic = Join-Path $env:TEMP 'github-puls-deploy.json'
'{"name":"louis-agent-main","issuer":"https://token.actions.githubusercontent.com","subject":"repo:bosbevk/louis-agent:ref:refs/heads/main","audiences":["api://AzureADTokenExchange"]}' |
    Set-Content $fic -Encoding ascii
az ad app federated-credential create --id $appId --parameters "@$fic" -o none
Remove-Item $fic
az role assignment create --assignee $appId --role Contributor --scope "/subscriptions/$sub/resourceGroups/rg-puls-za" -o none
az role assignment create --assignee $appId --role 'Key Vault Reader' --scope (az keyvault show -n puls-keys --query id -o tsv) -o none
"AZURE_CLIENT_ID=$appId"; "AZURE_TENANT_ID=$tenant"; "AZURE_SUBSCRIPTION_ID=$sub"
```

The three printed values are repository **variables** in GitHub, under *Settings → Secrets and variables → Actions →
Variables*, since they are ids, not secrets. Until they are set, a run stops at its first step and says which are
missing.

## Clearing old images away

Every release leaves two new images in the registry, one for each site, and a release takes none away. A second
workflow, *Clean up the images* (`.github/workflows/clean-up-images.yml`), does that. It starts by itself once a
merge's release has succeeded, and from *Run workflow* on `main`. What a release from the button or from your PC
leaves, the next merge's clean-up takes.

The workflow is off until you switch it on. It is no part of the release, so whatever happens to it, the release stays
as it was. It signs in as the release does, so it needs nothing new in Azure.

![Clearing old images away: after a merge's release the workflow reads IMAGES_CLEAN_UP, lists what stays and what would go, and on delete looks again and deletes exactly that list](diagrams/deploy-the-sites-clean-up.svg)

It works on the two sites' repositories, `louis-agent-site` and `louis-agent-site-framework`, and touches nothing
else in the registry. In each one, this is what stays:

| Stays | What counts |
|---|---|
| The version online | What Azure says the app runs now, two versions while a release goes out |
| The ten newest besides it | Newest by the registry's own time, never by the tag's name, so normally eleven stay |
| Anything under an hour old | Made or last changed in the past hour, such as a version still being pushed |
| Anything locked | Deleting or writing is switched off, on its tag or on its manifest |
| Every part of those | A version is an index, a manifest that points at parts of its own |

Every other version goes. A part without a tag goes only when it is older than the oldest of the ten newest versions,
as the parts of a leaving version are. Otherwise it stays, since it may belong to a version the lists left out. **A deleted image can't be brought back.** You can build that version again from its
commit, as *Rolling back* says.

So the script is careful. An unclear answer deletes nothing: Azure fails, answers nothing or half a list, or the lists
it gives don't agree with each other. Just before deleting, it works the list out once more, and stops if anything on
it should stay by now. Then it deletes exactly what it listed, the versions first and their parts after. If Azure
refuses one, it stops there, and the next run takes the rest.

### By hand

The same list comes from your PC, after `az login`, from `src\site`:

```powershell
deploy\azure\deploy.ps1 images                                  # louis-agent.dev: what stays and what would go
deploy\azure\deploy.ps1 images -App louis-agent-framework-app   # framework.louis-agent.dev
deploy\azure\deploy.ps1 images -Delete -WhatIf                  # deletes nothing
deploy\azure\deploy.ps1 images -Delete                          # deletes, and asks you nothing first
```

Plain `images` only asks Azure. It prints each version that stays with why, then what would go, each with its digest,
the fingerprint the registry knows it by. Times are UTC.

### Switching it on

The workflow obeys one repository variable, `IMAGES_CLEAN_UP`, under *Settings → Secrets and variables → Actions →
Variables*. Take it in this order, and read the list before anything is deleted:

1. Leave it empty, or not there at all, and the workflow asks Azure nothing.
2. Set it to `list`, then press *Actions → Clean up the images → Run workflow*. Nothing is deleted.
3. Read the list in the run's summary. Check the version online and the ones you would go back to, and lock any you
   want to keep for good.
4. Set it to `delete`. From then on each merge's release is followed by a clean-up that deletes.

Type the value exactly, in small letters. Anything else, `Delete` or a stray space too, does nothing, and the run's
summary says so. The run's page is public, like the repository, so anyone can read the list there.

To switch it off, empty the variable.

### When a run is red

A red *Clean up the images* run means a site's images weren't listed, or weren't all deleted. Your release is already
out and isn't harmed by it. Open the run and read the log of the step that failed. If the sign-in failed, or there was
no list, or the second look found a change, nothing of that site was deleted. If Azure refused a deletion, the message
says how many went before it.

Each site has its own step, so one may be done when the other stops. The next merge's release tries again, and so does
*Run workflow*. If it stays red, run `images` by hand and fix what the message names.

## Releasing from the PC

The same verbs run from the PC, after `az login`, from `src\site`:

```powershell
deploy\azure\deploy.ps1 release                                  # louis-agent.dev, the default app
deploy\azure\deploy.ps1 release -App louis-agent-framework-app   # framework.louis-agent.dev
deploy\azure\deploy.ps1 logs -App louis-agent-framework-app      # its last lines; -Follow to tail
```

`build` and `update` run on their own too, `update` with the `-Tag` of an image already built and a `-Revision`.
`workspace` copies an app's price tables into `config/` on its share, though both images now carry their own.

`infra` deploys `main.bicep`. Azure shows its what-if first, every resource it would create, change or delete, and
deploys only when you answer yes, under the deployment name `louis-agent-infra`. Every other verb reads the
environment, the identity and the vault from the outputs Azure recorded for that deployment. A release identity can't
give rights, and the file gives them, so `infra` is run by a person, signed in as someone who can, never by the
workflow. It needs the chats' database's password, `Deploy:ChatsDatabasePassword` in louis-agent.dev's user secrets
(`louis-agent-site`), and stops and says so without it. The password reaches Azure only through the environment, which `main.bicepparam`
reads, and is cleared again however the deploy ends. Give it a value of its own, never another key's. After the
first `infra` that makes the database, run `secrets`, then a release, and the site keeps its chats there:

```powershell
deploy\azure\deploy.ps1 infra    # what-if, then a deploy on your yes
```

## An app's secrets

Every value lives in the vault, and no value is ever in a file under git or on an app. On your PC each app's values
are in its own user-secrets store: `louis-agent-site` for louis-agent.dev and `louis-agent-framework` for
framework.louis-agent.dev, set with `dotnet user-secrets set "<key>" "<value>" --id <store>`. `deploy.ps1 secrets -App
<app>` reads the app's store, puts one vault secret per value, prints only the names, and skips a name whose value is
missing. A running revision keeps the values it read, so a changed key needs `secrets`, then a
release. No value you write may hold `&` or `|`: az is a batch file on Windows, and cmd would cut it there. The one
value the script builds itself, the chats' database's address, does hold `&`, so it goes to the vault through a file
that is deleted straight after.

| Vault secret | From | Read by |
|---|---|---|
| `anthropic-api-key` | `Llm:Profiles:anthropic:ApiKey` in `louis-agent-site` | Both sites' model calls, as `Llm__Profiles__anthropic__ApiKey` and, for the `sonnet` profile, `Llm__Profiles__sonnet__ApiKey`; the framework's store leaves it out, so its `secrets` keeps this one as it is |
| `agent-api-key-louis-agent`, `admin-api-key-louis-agent` | `Api:ApiKey`, `Api:Admin:Key` in `louis-agent-site` | louis-agent.dev's key gate and admin |
| `resend-api-key` | `Packs:Leads:ApiKey` in `louis-agent-site` | louis-agent.dev's lead mail (F112); named in its yaml only once the vault holds it |
| `visitor-salt-louis-agent`, `visitor-salt-framework` | `Api:Door:VisitorSalt` in each app's store | The salt a visitor's address is hashed with; named in the yaml only once the vault holds it |
| `now-github-token` | `Now:GitHubToken` in either store | The `/now` page's read of GitHub; named in the yaml only once the vault holds it |
| `session-store-url` | Built by `secrets` from `louis-agent-chats`' own address, the name Azure holds for it and `Deploy:ChatsDatabasePassword` in `louis-agent-site`, for either app | Both sites' chats, in the one database, as `Api__Sessions__Url`; once the vault holds it a release also sets `Api__Sessions__Store` to `mongo`, and until then the chats stay in memory |
| `agent-api-key-framework`, `admin-api-key-framework` | `Api:ApiKey`, `Api:Admin:Key` in `louis-agent-framework` | framework.louis-agent.dev's key gate and admin |

The two sites run from one folder, `src/site/`, but each keeps its own keys in its own store, so neither ever reads
the other's. A release writes each secret into the yaml under its setting's key, as an environment name with `__`
for each `:`, and needs both of an app's own keys in the vault: it stops and says so when one is missing.

## The first time an app goes live

A new app comes to life on its first release, which creates it. framework.louis-agent.dev is created by the first
merge after F164.3. Before that merge:

1. Set its two keys in its store: `dotnet user-secrets set "Api:ApiKey" "<key>" --id louis-agent-framework`, and the
   same for `Api:Admin:Key`.
2. Run `deploy\azure\deploy.ps1 secrets -App louis-agent-framework-app`, so the vault holds them.

Then the merge releases it, and it answers on its own Azure address. Its domain comes next.

## A domain and its certificate

`deploy.ps1 domain -App <app>` prints the records Cloudflare needs, adds the hostname to the app, and asks Azure for a
managed certificate. The records go in Cloudflare as DNS-only, the grey cloud, since a proxied record blocks the
certificate. Run it, add the records, wait until they resolve, and run it again to bind the certificate.

What it prints depends on the name. A name of two parts, such as `louis-agent.dev`, is an apex. A longer one, such as
`framework.louis-agent.dev` or `www.louis-agent.dev`, is a subdomain, and its first label takes the records.

| For | Type | Name | Value |
|---|---|---|---|
| An apex | A | `@` | The environment's static IP, as printed |
| An apex | TXT | `asuid` | The app's domain verification id, as printed |
| An apex | TXT | `_dnsauth` | The certificate's validation token, printed once the certificate is asked for; without it the certificate stays Pending |
| A subdomain | CNAME | its first label, such as `framework` | The app's own address, `<app>.<env>.southafricanorth.azurecontainerapps.io` |
| A subdomain | TXT | `asuid.` and its first label, such as `asuid.framework` | The same verification id; a subdomain validates by its CNAME, with no token |

`-Hostname` names another one for the same app, as `-Hostname www.louis-agent.dev` did for louis-agent.dev's `www`.
When louis-agent.dev's zone was first added to Cloudflare, Cloudflare had imported the old host's records, a proxied
wildcard and apex and a mail setup, which had to go first.

## The share's layout

Each app mounts only its own logs folder from `louis-agent-workspace`, at `/logs`, and louis-agent.dev also mounts
`data/`, at `/data`. The images carry the rest: the docs each Orbi reads, at `/app/docs`, laid out as the repo with
the films left out, and the price tables, at `/app/config`. A new revision carries them as they were at its commit.

| Folder | Holds |
|---|---|
| `logs/` | louis-agent.dev's run files, its usage ledger (`usage-YYYY-MM.jsonl`) and its tool-result records |
| `data/` | What louis-agent.dev keeps of its own: the CV as the admin last saved it (F142) |
| `framework/logs/` | The same as `logs/`, for framework.louis-agent.dev; its release makes the folder |
| `framework/data/` | framework.louis-agent.dev's evals: their runs and what a live run records; its release makes the folder |
| `config/` | The price tables `deploy.ps1 workspace` copies, which neither image needs now |

## Rebuilding from nothing

If the resource group were lost, the sites come back from code in four steps, each one a command this guide already
has. First `deploy.ps1 infra`, which makes the apps' group, then the environment, the registry, the vault, the identity,
the storage and the rights. Then, for each app, `deploy.ps1 secrets -App <app>` puts its keys in the new vault from its
git-ignored file, `deploy.ps1 release -App <app>` builds its image and makes the app, and `deploy.ps1 domain -App <app>`
prints the DNS records for Cloudflare and binds the certificate once they resolve, as *A domain and its certificate*
says. The registry, the vault and the storage account have names the whole of Azure shares, and a deleted vault
keeps its name for 90 days, so a rebuild beside the old group needs a parameters file with new names.

## Rolling back

How you go back depends on how old the version is, because the clean-up may have deleted its image.

**One of the kept ten** needs no build. Run these from `src\site`, after `az login`. The first prints the versions you
still have, each by its tag. The second lists every revision the app has had, so you can take the next `vNNN`. The
third puts the old image online:

```powershell
deploy\azure\deploy.ps1 images -App louis-agent-app
az containerapp revision list -n louis-agent-app -g rg-louis-agent-za --all --query "[].name" -o tsv
deploy\azure\deploy.ps1 update -App louis-agent-app -Tag <that tag> -Revision <the next vNNN>
```

While that image is still in the registry, you can also activate the revision that ran it, by its name:

```powershell
az containerapp revision list -n louis-agent-app -g rg-louis-agent-za --all -o table
az containerapp revision activate -n louis-agent-app -g rg-louis-agent-za --revision louis-agent-app--v051
```

Azure goes on listing old revisions, and one whose image is gone can no longer start.

**An older one, up to 30 days back,** is built again on GitHub. Run that day's *Deploy the apps* run again, which
builds the commit it ran and releases both sites. GitHub lets you
[re-run a run for 30 days](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/re-run-workflows-and-jobs).

**Older than that,** check the commit out on your PC and run `deploy\azure\deploy.ps1 release -App <app>`.

A version built again has the same code, but the system packages under it may be newer. And a rollback lasts until the
next release: the next merge that releases puts the newest code online again.

**To keep a version for good, lock it.** The clean-up leaves it and its parts alone, and never takes a lock off:

```powershell
az acr repository update -n acrpulsza --image louis-agent-site:<tag> --delete-enabled false --write-enabled false
```

The same command with `true` twice
[unlocks it](https://learn.microsoft.com/en-us/azure/container-registry/container-registry-image-lock). Lock a
version with those two switches and never with `--list-enabled false`, which
[takes it out of list results](https://learn.microsoft.com/en-us/cli/azure/acr/repository#az-acr-repository-update),
so the clean-up wouldn't see it.

A rollback across a change to how a chat is stored needs the same drop as the release did, as the next section says.

## A release that changes how a chat is stored

A chat is kept as two collections, `sessions` and `turns`, in the one database both sites share. When a release changes
how a chat is stored, a chat kept the older way no longer loads, and every request that touches it answers 500: opening
it, deleting it, and the check that decides whether a chat is held. It stays that way until the chat's retention
removes it. So such a release drops the two collections, and the visitors' old conversations go with them. A rollback
across the same change needs the same drop, since then it is the newer chats the older release can't read.

Dropping a collection drops its indexes with it, and that matters here. The store makes its indexes once in each
running site, at its first write: the retention index `last_activity_ttl` on both collections, which is what removes
an idle chat after 30 days, and the index that finds a chat's turns in order. A site that has already written keeps
writing after the drop without making them again, so the collections it brings back have no retention and never
empty. So a site never runs across the drop: stop both sites first, drop, start them again, and check that the
indexes came back once each site has written.

On the PC the collections live in the `sessions-mongo` container, which is named `louis_agent_sessions_mongo` in
`src/site/docker/docker-compose.yml`, and whose database is `louis_agent`, as both sites' `appsettings.Docker.json`
say. The image is `mongo:7.0`, which ships `mongosh`. Run these from `src/site/docker`, then open a chat on each site
before the last line, so each one writes:

```powershell
docker compose stop site framework
docker exec louis_agent_sessions_mongo mongosh louis_agent --quiet --eval "db.sessions.drop(); db.turns.drop()"
docker compose start site framework
docker exec louis_agent_sessions_mongo mongosh louis_agent --quiet --eval "db.sessions.getIndexes(); db.turns.getIndexes()"
```

The last line should list `last_activity_ttl` on both collections, and the turns' index on `session_id` and
`number`.

In Azure, do it right after the new revision is live. Open `mongosh` on the address the vault holds as
`session-store-url`, the one `deploy.ps1` hands the apps as `Api__Sessions__Url`, on the database that address names,
and run the same two drops. Then restart each app's active revision, by its name from the list, so each starts afresh
and makes its indexes again at its first write; a chat written between the drop and the restart lands in a
collection the restart then indexes. Open a chat on each site, and check the indexes as on the PC:

```powershell
mongosh "<the address in session-store-url>" --quiet --eval "db.sessions.drop(); db.turns.drop()"
az containerapp revision list -n louis-agent-app -g rg-louis-agent-za -o table
az containerapp revision restart -n louis-agent-app -g rg-louis-agent-za --revision <its active revision>
az containerapp revision list -n louis-agent-framework-app -g rg-louis-agent-za -o table
az containerapp revision restart -n louis-agent-framework-app -g rg-louis-agent-za --revision <its active revision>
mongosh "<the address in session-store-url>" --quiet --eval "db.sessions.getIndexes(); db.turns.getIndexes()"
```

## Cost

The environment bills by the second while a replica runs, and each app scales to nothing when nobody is on it. The
registry's Basic tier, the share's first 5 GB a month and the logs are the rest. Two things that used to cost are
gone: the images build on the release's runner, not in the registry by the minute, and the environment sits on no
network of ours, so no load balancer or public IP is billed for it. A spend cap on the Anthropic key, in
its console, is the other half of the bill, and both sites' turns are priced in their own usage ledgers. Each
month's figure is written here after the first.

---
[Docs index](../README.md) · Related: [The sites in Azure](../architecture/deployment-in-azure.md) · [Deployment view](../architecture/07-deployment-view.md) · [Setup](../SETUP.md)
