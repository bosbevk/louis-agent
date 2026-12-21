# Publish the framework

> **How-to.** How a new version of one of the framework's packages reaches GitHub Packages, how several are released
> together, what stops a release, and how to check a release from outside the repository. **Elsewhere:** which
> projects are packages and their shared settings in `Directory.Build.props` and `Directory.Build.targets`, held by
> `PackagesTests`; why one name for a project, its DLL and its package in
> [ADR 0129](../adr/0129-a-project-is-named-for-its-namespace.md); the licence the packages carry in
> [ADR 0135](../adr/0135-licence-mit.md).

![Publish the framework: tag a release, push more than three tags, the guard, and checking a release from outside](diagrams/publish-the-framework.svg)

The framework ships as 34 NuGet packages on GitHub Packages, at `https://nuget.pkg.github.com/bosbevk/index.json`.
They are the projects a product built on the framework needs: the engine, the API and accounts, the web,
the diagrams, the evals, the general packs, the four test helpers, and a sample agent that proves an agent installs
from the others with one line. Each package has a version of its own, so releasing
`LouisAgent.Core` doesn't move `LouisAgent.Web`. A product such as Puls takes them like any other NuGet package.

One of them has no release yet: `LouisAgent.Core.Mcp`, which gives an agent another server's tools. It uses parts of
`LouisAgent.Core` and `LouisAgent.Abstractions` that are newer than their last release, so its first tag goes on the
same commit as a new tag of each.

Of the four test helpers, `LouisAgent.Abstractions.Testing` is the one a product outside takes without core: it holds
the checks on message enums and references only `LouisAgent.Abstractions`, so a product with no engine of ours can run
them on its own enums. `LouisAgent.Testing` and `LouisAgent.Web.Testing` hold the fakes. `LouisAgent.Web.Testing`'s
`SiteProject` calls `LouisAgent.Testing`'s `RepositoryWalk`, so the next tag of `LouisAgent.Web.Testing` goes with a
tag of `LouisAgent.Testing` on the same commit. The fourth, `LouisAgent.Api.Evals.Testing`, holds `EvalReplay`, which
replays a product's eval from its recordings in the product's own tests
([Run an eval](run-an-eval.md#in-a-product-outside-this-repository)).

The four eval packages are released together, as four tags on one commit: `LouisAgent.Evals` and
`LouisAgent.Api.Evals` at 0.2.0, `LouisAgent.Evals.Contracts` and `LouisAgent.Api.Evals.Testing` at 0.1.0. A 0.1.0 of
`LouisAgent.Evals` and `LouisAgent.Api.Evals` is also on the feed, from the design before ADR 0134, and the 0.2.0 tags
put the current one above it. Four tags are more than GitHub starts a run for, so the release is followed by the
re-push below.

A release follows the merge of any change to a package's source, or to what it ships. Right after the merge, work out
the next version of each changed package, as the diff below shows, and ask Louis for his word to release them. Pushing
a tag needs his word each time. On his yes, tag the merge commit by its hash, not `origin/main`, which may have moved.

A release is a git tag. The tag is the package's name, a dash and the version, `LouisAgent.Core-0.2.0`, and it sits on
a commit of `main`. Pushing it starts the *Publish packages* workflow, which packs that project, checks the packages
it depends on, and pushes it to the feed with the run's own token. Then it checks the release from outside, the way a
product would use it. No secret is stored anywhere. MinVer reads the
version from the tag, so nothing in a project file names a version. This guide walks through one release, then
several at once, then what can stop one, and how to check a release the way a product would use it.

## Release one package

1. Make sure the change is merged to `main` and CI passed on it. A tag runs the workflow its commit holds, so a tag on
   an unmerged branch would publish code nobody reviewed. Then tag at once: to find which packages changed, diff each
   package's project and the projects it depends on since its last tag.
2. Tag `main` and push the tag:

   ```bash
   git fetch origin
   git tag LouisAgent.Core-0.2.0 origin/main
   git push origin LouisAgent.Core-0.2.0
   ```

3. Watch *Publish packages* in the repository's Actions tab. It first runs the hosts' audit coverage in a job of its own, which
   fails if no such test ran. Then the publish job's four steps pack the package, check what it depends on, push
   it, and name the versions of `LouisAgent.Core` and `LouisAgent.Testing` that stand after it; only that job may
   write packages. Each pushed package logs "Your package was pushed." Last, a third job, `consume`, checks the
   release from outside with those two versions, and it may only read ([Check a release from
   outside](#check-a-release-from-outside)).

A red `consume` job means the packages just pushed don't work from outside, even though they're already on the feed:
the check runs after the push, and the workflow doesn't take them back.

The push skips a version the feed already holds (`--skip-duplicate`) and never replaces it. So a broken release is
followed by the next version, `0.2.1`, never by `0.2.0` again.

## Release several together

When a change reaches across packages, say a new contract in `LouisAgent.Abstractions` that `LouisAgent.Web` uses, both
need a new version, and the one that depends on the other must find it published. Tag both on the same commit and push
the tags together. GitHub starts a run per tag, in no set order, so every run publishes **all** the packages tagged on
its commit as one batch, and the runs after the first find nothing left to push.

**GitHub makes no event at all when more than three tags are pushed at once** (its docs: "Events will not be created
for tags when more than three tags are pushed at once"). The tags arrive and no workflow runs. Because one run
publishes the whole commit's batch, the cure is to make one event: delete one of the tags on GitHub and push it again.

```bash
git push origin LouisAgent.Core-0.2.0 LouisAgent.Web-0.2.0 LouisAgent.Diagrams-0.2.0 LouisAgent.Api-0.2.0
git push origin :refs/tags/LouisAgent.Core-0.2.0 && git push origin LouisAgent.Core-0.2.0
```

The first release of all 31 at `0.1.0` went out exactly this way.

## What stops a release

**A tag that names no package.** The name before the first dash must be one of the 34 packable projects. A tag such
as `LouisAgent.Site-1.0.0` names a project that isn't a package, and the run stops, naming it.

**A dependency that isn't published.** A project reference becomes a package dependency on "this version or higher"
of the project it references, at the version that project has on the tagged commit. Before anything is pushed, the
guard reads each packed package's framework dependencies and looks for each one in the run's own batch, then on the
feed. One that is in neither stops the run with every missing one named, and nothing is pushed. Tag the missing ones
too, on the same commit, and push again.

**Why an untagged neighbour is fine.** MinVer runs with `MinVerIgnoreHeight`, so a package with no tag on the release
commit keeps the version of its last tag. Releasing `LouisAgent.Web-0.3.0` on a later commit makes it depend on
`LouisAgent.Abstractions` at its last tag, which is published, and not on a pre-release nobody can restore.

## Check a release from outside

*Consume packages* is the check a product would make. It writes a project in a folder outside any checkout that knows
only GitHub Packages and nuget.org, restores `LouisAgent.Core` and `LouisAgent.Testing` with nothing but the run's own
token, and runs an agent on the fake chat client. The run passes when the agent's answer comes back.

It runs by itself, as the last job of every release. It takes two versions, because the test helpers are tagged apart
from the engine and their numbers differ: `version` is `LouisAgent.Core`'s and `testing-version` is
`LouisAgent.Testing`'s. The release hands it the ones that stand after it, read from the checkout's own git history.
Each is that package's tag on the release commit, or else its newest tag before that commit.

You can also run it by hand from the Actions tab. There the two default to 0.3.0
and 0.4.0. Each must look like a version, `1.2.3` or `1.2.3-label`, or the run stops with an error that names the
input. No pull request starts it any more.

It takes two more inputs, `evals-version` (`LouisAgent.Api.Evals`'s) and `evals-testing-version`
(`LouisAgent.Api.Evals.Testing`'s), and they are a pair: both, or neither. Both empty is the default, and then a
second job of its own, `evals`, shows as skipped and never as a quiet pass. Given both, that job writes the same kind
of product as the pull request's test does, with the engine and the test helpers at the versions the first two inputs
name, restores it from the feed, and checks in `project.assets.json` that all four eval packages came as packages at
their own versions. Those are 0.2.0 for `LouisAgent.Evals` and `LouisAgent.Api.Evals`, and 0.1.0 for the other two.
Then it records an eval and replays it in two processes, and fails if either run passed no test, so a run that skipped
its tests can't look green. A half pair fails the run, in the job's first step.

The publish run hands the pair over, and checks it first. While the newest `LouisAgent.Api.Evals` tag is the old
0.1.0 and no `LouisAgent.Api.Evals.Testing` tag exists, it passes neither. Once either of the two is tagged, a release
without the other stops before anything is pushed, naming both.

That's because a pull request that changes the engine has no release yet: the feed holds only what was tagged
before it. So the pull request is proved against its own code instead. `ConsumerBuildsAnAgentTests` reads the
`Program.cs` the workflow writes out of the workflow's own file, and builds and runs it on every pull request. When
the engine changes in a way the program no longer builds against, that pull request fails, and the program is fixed
in the same pull request. The check against the feed waits for the release that carries the change.

GitHub Packages asks for a token even for a public package. In a workflow, the run's `GITHUB_TOKEN` with
`packages: read` is enough. On a PC, a personal access token with `read:packages` goes in the project's `nuget.config`.

The repository's own tests make the same check without the feed: `LouisAgent.Packages.IntegrationTests` packs the 34
into a folder at a version of its own and runs an agent from them, on every pull request. It also builds a product in
a temporary folder from those packages alone, records an eval of that product's agent, and replays it in a process of
its own with no model. The same tests check that
the packages carry what a product needs besides their code, which the next part is about.

## What a package carries besides its code

A product outside this repository has only the packages, so whatever a project's code reads from beside it, or a
site's build reads from the framework, has to travel in the package. Puls, the first product on its own, found four
such things when it moved out, and each is now packed the same way wherever it applies.

A web package with Sass carries it. A packable project with a `Styles/` folder packs its `.scss` files under `sass/`,
and with them `src/web/FrameworkSass.props`, packed as the package's `buildTransitive` `.props`, which NuGet runs in
any project that takes the package. It is the `.props` and not the `.targets` because the static web assets SDK writes
the package's `buildTransitive` `.targets` itself. The file copies the framework's Sass into the site's
`obj/framework-sass/` before the Sass compiler runs, so a site names that one folder in its `sasscompiler.json`
`IncludePaths` and forwards the framework's
partials as a site in this repository does. `Directory.Build.targets` holds the packing rule, so a new web package with
Sass gets it by having the folder.

Files a project's code reads at run time travel as content that NuGet copies into the consumer's output, at the path
the code already reads: an item with `Pack="true"`, a `PackagePath` under `contentFiles/any/any/` that ends at the
folder (NuGet adds the item's own folders itself, so naming `%(RecursiveDir)` there doubles them) and
`PackageCopyToOutput="true"`. The web test helpers carry the recorded turns they replay this way.

The test helpers ask what is there instead of knowing louis-agent's folders. A site's project is found anywhere in its
repository, leaving out build output, and a site's styles are read from what its own build made: the partials its
packages unpacked, and each library's bundle where the build's `staticwebassets.build.json` says it is, in NuGet's
folder or a referenced project's `obj`.

And what a pack calls has to be public. A pack reads a page's words with `HtmlText.ToText` and its photo with
`LeadImage.Of`, both public for that alone, so a pack in another repository needs no copy of them.

## Later: nuget.org at 1.0

The packages stay on GitHub Packages while the framework is at `0.x`, where a version can be withdrawn. At the first
stable `1.0` they move to nuget.org, where nothing is ever deleted. nuget.org accepts a licence as an SPDX expression
only when the Open Source Initiative or the Free Software Foundation approves it. MIT is one of those, so the packages
can carry it there the same way they do now.

---
[Docs index](../README.md) · Related: [ADR 0129](../adr/0129-a-project-is-named-for-its-namespace.md) · [ADR 0135](../adr/0135-licence-mit.md) · [Write and run tests](write-tests.md)
