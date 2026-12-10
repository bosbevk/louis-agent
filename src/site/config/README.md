# The framework's sites' run-time files

> **Reference.** What `src/site/config/` holds for the framework's two websites and their hosts, `LouisAgent.SiteApi`
> and `LouisAgent.SiteFrameworkApi`. **Elsewhere:** running them in [the sites' compose file](../docker/docker-compose.yml),
> the coding agent's files in [its demo's config](../../../demos/louis-agent/config/README.md).

A site's settings aren't here. Each host's `appsettings.json` names every setting it reads, at its default, and its
`appsettings.Development.json`, `appsettings.Docker.json` and `appsettings.Production.json` hold what a local run, a
container on this PC and Azure change. The secrets live in each site's own user-secrets store, outside the repository:
`louis-agent-site` for louis-agent.dev and `louis-agent-framework` for the framework's site, set with
`dotnet user-secrets set "Api:ApiKey" "…" --id louis-agent-site`. This folder holds what the hosts read as files, and
what compose reads for the secrets.

| File | In git | What it holds |
|---|---|---|
| `.env.example` → `.env` | template / yours | What compose fills into its file when it starts the sites: the secrets folder |
| `prices.json`, `rates.json` | yes | The sites' own price and rate tables for their usage ledgers; the images carry them |

The secrets each site's compose service is given are not here, and not anywhere in the repository, since the coding
agent's containers mount the whole repo and can read whatever lies in it. `../docker/settings.ps1` writes them from
each site's store into `secrets.site.env` and `secrets.framework.env`, in the folder your `.env` names as
`SITE_SECRETS_FOLDER`. Copy `.env.example` to `.env` and set it to an absolute path outside this clone and outside any
git work tree; the script refuses any other, and one a container mounts, a stopped one too, so Docker must be
running to tell it which those are. It makes the folder when it's missing (on Linux, for you alone). Start the sites with
`../docker/up.ps1`, which checks the folder the same way and hands it to compose, takes no compose file, env file or
project folder of yours, runs only the commands a stack needs with only the options that reach nothing of yours, and
refuses to start or build while a file named like a secret lies in the clone, a file git holds, a link to one or a
folder it can't read too; a template is the only one it leaves alone.

So this folder holds only what git holds, and your `.env`: the script deletes the `secrets.site.env` and
`secrets.framework.env` it wrote here before, by those names and no other, and stops, naming the file, while anything
else git doesn't hold is here, an old `.env.secrets` or `.env.secrets.framework` say. `settings.ps1 -Import` moves
those two into the sites' stores and deletes each once every value is in.

The guide answers only with the model's key set, `Llm:Profiles:anthropic:ApiKey`, and a host starts only with
`Api:ApiKey`. `Packs:Leads:ApiKey` sends the guide's lead mail; without it the lead goes to the log, and the guide
says so.

`Now:NotionApiToken` is the read-only internal integration token both sites use to read work and milestone records
from the Notion Tasks data source. Keep it in each site's user-secrets store. `Now:TasksDataSourceId` and
`Now:DocsDataSourceId` name the two Notion data sources and are public identifiers, not secrets. The local compose
and Azure app configurations set them; for a local run from Rider, set them in the site's user-secrets store too.
The token never goes to the browser, and the public `/now` response contains only the fields the page needs.

`Now:GitHubToken` is optional. It authenticates the separate request for public GitHub commit history on `/now`.
Without it, GitHub allows an address 60 such requests an hour; with it, requests count against the token's larger
limit. The token does not grant access to Notion records.

---
[Docs index](../../docs/README.md) · Related: [Get started](../../docs/guides/get-started.md)
