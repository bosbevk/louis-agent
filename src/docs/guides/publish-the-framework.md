# Publish the framework

> **How-to.** How a change to one of the framework's packages reaches GitHub Packages, what stops a release, how to
> put a red run right, and how to check a release from outside the repository. **Elsewhere:** which projects are
> packages and their shared settings in `Directory.Build.props` and `Directory.Build.targets`, held by
> `PackagesTests`; why one name for a project, its DLL and its package in
> [ADR 0129](../adr/0129-a-project-is-named-for-its-namespace.md); why a merge releases and a tag records in
> [ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md); the licence the packages carry in
> [ADR 0135](../adr/0135-licence-mit.md).

![Publish the framework: a merge releases what it changed, a hand tag still can, the guard, the recovery and checking a release from outside](diagrams/publish-the-framework.svg)

The framework ships as 36 NuGet packages on GitHub Packages, at `https://nuget.pkg.github.com/bosbevk/index.json`.
They are the projects a product built on the framework needs: the engine, the terminal chat, the API and accounts, the
web and its themes, the diagrams, the evals, the general packs, the four test helpers, and a sample agent that proves
an agent installs from the others with one line. Each package has a version of its own, so releasing
`LouisAgent.Core` doesn't move `LouisAgent.Web`. A product such as Puls takes them like any other NuGet package.

Of the four test helpers, `LouisAgent.Abstractions.Testing` is the one a product outside takes without core: it holds
the checks on message enums and references only `LouisAgent.Abstractions`, so a product with no engine of ours can run
them on its own enums. `LouisAgent.Testing` and `LouisAgent.Web.Testing` hold the fakes. `LouisAgent.Web.Testing`'s
`SiteProject` calls `LouisAgent.Testing`'s `RepositoryWalk`, so a release of `LouisAgent.Testing` brings
`LouisAgent.Web.Testing` with it. The fourth,
`LouisAgent.Api.Evals.Testing`, holds `EvalReplay`, which replays a product's eval from its recordings in the
product's own tests ([Run an eval](run-an-eval.md#in-a-product-outside-this-repository)).

The four eval packages are `LouisAgent.Evals`, `LouisAgent.Api.Evals`, `LouisAgent.Evals.Contracts` and
`LouisAgent.Api.Evals.Testing`. The feed holds their versions, including older ones of `LouisAgent.Evals` and
`LouisAgent.Api.Evals` from the design before ADR 0134, so read a current version from the feed or the newest tag, not
from a doc.

## A merge is the release

You don't release a package, a merge does. When a pull request is merged into `main`, the *Publish packages* workflow
starts on the merge commit and works out which packages the merge changed. It releases each of them, and every package
built on one, at its next version. Then it checks the release from outside, the way a product would use it. No secret
is stored anywhere: the run's own token is the key.

A run is a chain of jobs, each handing on what it found.

![A merge to main starts one run: find, audit coverage, publish, tag, consume; a hand tag starts the same run](diagrams/publish-the-framework-flow.svg)

The first job, `find`, may only read. It runs `.github/scripts/find-releases.sh`, which answers with one line of
release names such as `LouisAgent.Core-0.3.1`, or with nothing. A merge that changes no package ends the run there,
and every job after `find` is skipped. Otherwise the hosts' audit coverage runs next, in a job of its own, and fails
if no such test ran. Then the `publish` job tags its own checkout with the names, so that the build reads them as it
reads a person's tag, and packs each package. A tag on the checkout that `find` didn't list is deleted there first, so
the run publishes exactly `find`'s list. It checks the packages they depend on, and pushes them to the feed. Only
that job may write packages. Once the push has passed, the `tag` job puts each release's tag on the merge commit, and
it alone may write the repository. Last, `consume` checks the release from outside ([Check a release from
outside](#check-a-release-from-outside)).

The tag is a record, made after the packages are on the feed and never before. If a push fails, no tag claims a
version nobody can restore. MinVer reads a package's version from a tag, so nothing in a project file names one. A tag
made with the run's own token starts no run of its own: GitHub's docs say "events triggered by the `GITHUB_TOKEN` will
not create a new workflow run" ([the token](https://docs.github.com/en/actions/concepts/security/github_token)).

Runs wait their turn. The workflow keeps one publish at a time with `queue: max`, so two merges close together are
released one after the other, and the second counts its versions from the first one's tags.

### What a merge releases

A package's source is more than its own folder. The finder takes the folder of the package, the folder of every
project it references (and theirs, however far down), the shared build files (`Directory.Build.props`,
`Directory.Build.targets` and `src/web/FrameworkSass.props`), and the few files a package packs from outside its
folder. `LouisAgent.Web.Testing`'s recorded turns are the only ones today, and `PackagesTests` holds the list to the
project files. A package is changed when any of those differs between its last tag and the merge commit. A document
outside those folders, or a project no package is built on, changes no package.

So a change deep in the engine releases the packages built on it, since each one's package points at the engine's new
version. The eval routes and the replay helper release together for the same reason: `LouisAgent.Api.Evals.Testing`
references `LouisAgent.Api.Evals`.

A package is due in two cases. One is when anything in its closure, itself included, has no tag that holds its source:
it has no tag at all, or it differs from its own newest tag. The other is when anything in the closure changed since the
package's own newest tag, although the dependency has been released since, by hand or by an earlier merge. So a package
with no commit of its own is still released when something it is built on is, at the next patch. Its package points at
the new version below it, and one left behind would ask the feed for a dependency version that lacks what its code uses.

A package with no tag at all is released at 0.1.0 on the next merge. One case is left alone, and the finder says why in
the `find` job's log. A package is held when its newest tag that `main` holds is a pre-release such as `0.2.0-beta.1`,
or is not in the merge's history, since a version only goes up. A due package is left alone when it or anything it is
built on is held, because a stable release should not depend on a pre-release (NuGet's warning NU5104, which
`dotnet pack` gives). The held one and what is built on it wait for a tag put by hand on the held package. That has a cost: while `LouisAgent.Core`'s
newest tag is a beta, no merge releases anything built on Core, which is most of the packages, until you tag Core's
stable release by hand. A tag that `main` doesn't hold, such as one
refused earlier, counts for nothing: the next version is counted from the newest tag `main` does hold, and if that name
is already taken by such a tag, the patch goes up until it is free.

### How the next version is chosen

The next version comes from the commits since the package's last tag that touch its source. The finder reads their
subject lines as Conventional Commits and walks every side of a merge, so a pull request's own commits count.

- A `feat` commit raises the minor: `0.3.1` becomes `0.4.0`.
- While the major is 0, a breaking commit (a type followed by `!`, as `fix!:`) raises the minor too. A merge never cuts
  `1.0`.
- Anything else raises the patch: `0.3.1` becomes `0.3.2`.

Versions compare as versions, so `0.10.0` is above `0.9.0` and a release is above its pre-release.

### The hand tag still works

A tag you put on a commit releases that one package, as before, and is the way to release a pre-release or the first
`1.0`. It starts the same run, and `find` lists the release tags on that commit instead of working them out. The
tag may carry a pre-release after its version, as `0.2.0-beta.1`.

A tag counts only on a commit `main` holds. `find` stops the run when `origin/main` doesn't contain the commit, in both
modes, so a tag on a branch nobody merged publishes nothing. It also stops on a name that isn't a release's (a
package's name, a dash and a version), and on a tag that names no package.

One more check closes a hand tag. When a package you tagged is built on another that changed and has no tag since,
the run stops, naming that package, because releasing the first alone would point it at a version that lacks the
change. Tag the changed one on the same commit, and the run goes on. Release tags already on the commit are listed in
both modes, so a package a merge also tagged on that commit is not made twice.

GitHub runs the workflow file the tagged commit carries. A commit from before this check has none, so a tag on an
unmerged one still publishes. Tag only commits `main` holds.

## Release by hand

Use it for a pre-release, a `1.0`, or a package a merge holds. If a refused tag is already on the remote, delete it
first with `git push origin :refs/tags/<the tag>`, since a tag that `main` doesn't hold stays on the remote until
someone removes it.

1. Make sure the change is merged to `main` and CI passed on it.
2. Tag the commit by its hash, and push the tag:

   ```bash
   git fetch origin
   git tag LouisAgent.Core-0.4.0-beta.1 <the commit's hash>
   git push origin LouisAgent.Core-0.4.0-beta.1
   ```

3. Watch *Publish packages* in the repository's Actions tab. The `tag` job finds the tag there already and leaves it.

Each package logs "Your package was pushed." The push skips a version the feed already holds (`--skip-duplicate`) and
never replaces it. So a broken release is followed by the next version, `0.2.1`, never by `0.2.0` again.

When a change reaches across packages, tag every package that needs a new version on the same commit and push the
tags together. GitHub starts a run per tag, in no set order, so every run publishes **all** the packages tagged on its
commit as one batch, and the runs after the first find nothing left to push.

**GitHub makes no event at all when more than three tags are pushed at once** (its docs: "Events will not be created
for tags when more than three tags are pushed at once"). The tags arrive and no workflow runs. This holds for a hand
release only, since the tags a merge's run makes start no run. The cure is to make one event: delete one of the tags on
GitHub and push it again.

```bash
git push origin LouisAgent.Core-0.4.0 LouisAgent.Web-0.5.0 LouisAgent.Diagrams-0.4.0 LouisAgent.Api-0.4.0
git push origin :refs/tags/LouisAgent.Core-0.4.0 && git push origin LouisAgent.Core-0.4.0
```

## What stops a release

**A commit `main` doesn't hold.** `find` stops, naming the commit, and no job after it runs.

**A tag that names no package.** The name before the first dash must be one of the 36 packable projects. A tag such
as `LouisAgent.Site-1.0.0` names a project that isn't a package, and the run stops, naming it.

**A dependency that isn't published.** A project reference becomes a package dependency on "this version or higher"
of the project it references, at the version that project has on the tagged commit. Before anything is pushed, the
guard reads each packed package's framework dependencies and looks for each one in the run's own batch, then on the
feed. One that is in neither stops the run with every missing one named, and nothing is pushed. A merge's run counts
every package built on a change, so the batch is whole; for a hand release, tag the missing ones too, on the same
commit, and push again.

**A version on the feed built from another commit.** On every attempt, in both modes, before the push, the run asks
the feed for each version it is about to push. For one that is already there, it downloads the package and reads the
commit written in its nuspec's `<repository>`. The same commit as this run's means an earlier attempt of this run
pushed it, and the run goes on. Another commit, no commit at all, or a download that fails stops the run, naming the
release and its commit, since going on would tag this commit for a package built from another
([Put a red run right](#put-a-red-run-right)). Only a 404 from the feed says a package has no versions yet. Any other
answer stops the run too, since nothing is pushed on a guess.

**An eval pair that is half there.** The eval routes and the replay helper go together. Their versions are handed to
the check below, and while the newest `LouisAgent.Api.Evals` tag is the old 0.1.0 and no
`LouisAgent.Api.Evals.Testing` tag exists, the run passes neither. Once either of the two is tagged, a release without
the other stops before anything is pushed, naming both.

**Why an untagged neighbour is fine.** MinVer runs with `MinVerIgnoreHeight`, so a package with no tag on the release
commit keeps the version of its last tag. Releasing `LouisAgent.Web-0.3.0` on a later commit makes it depend on
`LouisAgent.Abstractions` at its last tag, which is published, and not on a pre-release nobody can restore.

## Put a red run right

A run can fail after some of its work is done, so every job can be run again with the same result. The push skips what
is on the feed, and the `tag` job skips a tag already on its commit. That makes re-running the whole recovery, and the
order matters.

**A run that failed.** Open it in the Actions tab and choose *Re-run failed jobs*. GitHub runs the same commit again,
keeps the outputs of the jobs that passed, and runs the failed ones and those that depend on them. You can do this up
to 30 days after the run ([GitHub's docs](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/re-run-workflows-and-jobs)).
A red `consume` job is the exception: the packages are on the feed already, and the workflow doesn't take them back.
Read its log first, since what to do depends on what failed. If the feed or the runner failed, choose *Re-run failed
jobs*. If the check itself is wrong, fix the workflow in a pull request and prove the fix with a hand run of *Consume
packages* from the Actions tab ([Check a release from outside](#check-a-release-from-outside)). If the package is
broken, change it in a pull request: its merge releases the next version. A merge that changes only documents
releases nothing.

**A later run that stops on a version built from another commit.** An earlier run pushed its packages and then failed
before its `tag` job tagged its commit. This run counted the same versions again, since no tag moved them on, found
them on the feed built from the earlier commit, and stopped, naming the release and that commit. Put it right in this
order.

1. Go to that commit's run and choose *Re-run failed jobs*. Its `tag` job tags its own commit, and now each of those
   versions has its tag.
2. Open the run that stopped and choose *Re-run all jobs*. The `find` job runs again and counts from the new tags, so
   this commit gets the versions that come next.

The order matters because *Re-run all jobs* here before the tags exist only counts the same versions again, and the
feed check stops it again. *Re-run failed jobs* on the later run is no better, since it keeps `find`'s old answer.

When that commit's run is more than 30 days old, it can't be re-run. Tag its commit by hand for each release that
run's `find` job lists under "Releases:", as in [Release by hand](#release-by-hand): the push finds each version on the feed already and
skips it, and the tags are made. Then re-run all jobs on the stopped run.

**A tag that is on another commit.** The `tag` job never moves a tag. It stops at the first release whose tag is on a
commit other than the merge's, and names it. The releases after it in the line were not reached, so they have no tag.
Tag each of them by hand on the merge commit: the line is in the `find` job's log under "Releases:", and the `tag`
job's log says which was reached. Push them as in [Release by hand](#release-by-hand). The push finds each version on
the feed already and skips it.

## Check a release from outside

*Consume packages* is the check a product would make. It writes a project in a folder outside any checkout that knows
only GitHub Packages and nuget.org, restores `LouisAgent.Core` and `LouisAgent.Testing` with nothing but the run's own
token, and runs an agent on the fake chat client. The run passes when the agent's answer comes back.

It runs by itself, as the last job of every release, once the publish has passed and the commit is tagged. It takes
two versions, because the test helpers are tagged apart from the engine and their numbers differ: `version` is
`LouisAgent.Core`'s and `testing-version` is `LouisAgent.Testing`'s. The release hands it the ones that stand after it,
read from the checkout's own git history. Each is that package's tag on the release commit, or else its newest tag
before that commit.

You can also run it by hand from the Actions tab. There the two default to 0.3.0
and 0.4.0. Each must look like a version, `1.2.3` or `1.2.3-label`, or the run stops with an error that names the
input. No pull request starts it any more.

It takes two more inputs, `evals-version` (`LouisAgent.Api.Evals`'s) and `evals-testing-version`
(`LouisAgent.Api.Evals.Testing`'s), and they are a pair: both, or neither. Both empty is the default, and then a
second job of its own, `evals`, shows as skipped and never as a quiet pass. Given both, that job writes the same kind
of product as the pull request's test does, with the engine and the test helpers at the versions the first two inputs
name, restores it from the feed, and checks in `project.assets.json` that all four eval packages came as packages. The
two versions it was given are checked as asked, and the other two are checked at the versions those two declare.
Then it records an eval and replays it in two processes, and fails if either run passed no test, so a run that skipped
its tests can't look green. A half pair fails the run, in the job's first step.

That's because a pull request that changes the engine has no release yet: the feed holds only what was released
before it. So the pull request is proved against its own code instead. `ConsumerBuildsAnAgentTests` reads the
`Program.cs` the workflow writes out of the workflow's own file, and builds and runs it on every pull request. When
the engine changes in a way the program no longer builds against, that pull request fails, and the program is fixed
in the same pull request. The check against the feed waits for the release that carries the change.

GitHub Packages asks for a token even for a public package. In a workflow, the run's `GITHUB_TOKEN` with
`packages: read` is enough. On a PC, a personal access token with `read:packages` goes in the project's `nuget.config`.

The repository's own tests make the same check without the feed: `LouisAgent.Packages.IntegrationTests` packs the 36
into a folder at a version of its own and runs an agent from them, on every pull request. It builds a program that
answers a question with the terminal chat, on the one toolset it names. It also builds a product in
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
[Docs index](../README.md) · Related: [ADR 0129](../adr/0129-a-project-is-named-for-its-namespace.md) · [ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md) · [ADR 0135](../adr/0135-licence-mit.md) · [Write and run tests](write-tests.md)
