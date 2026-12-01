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
| `prices.json`, `rates.json` | yes | The sites' own price and rate tables for their usage ledgers; the images carry them |
| `secrets.site.env`, `secrets.framework.env` | no | What each site's compose service is given as its secrets, written by `../docker/settings.ps1` from its store |

The guide answers only with the model's key set, `Llm:Profiles:anthropic:ApiKey`, and a host starts only with
`Api:ApiKey`. `Packs:Leads:ApiKey` sends the guide's lead mail; without it the lead goes to the log, and the guide
says so.

`Now:GitHubToken` is optional. It's a read-only GitHub token that both sites' hosts send to GitHub's API when they
list the commits for the `/now` page. Without it, GitHub lets an address make only 60 such calls an hour; with it, the
calls count against the token's own, larger limit. The raw files `/now` reads never carry it. Leave it out and `/now`
still works, reading GitHub as anyone does.

---
[Docs index](../../docs/README.md) · Related: [Get started](../../docs/guides/get-started.md)
