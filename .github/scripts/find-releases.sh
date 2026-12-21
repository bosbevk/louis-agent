#!/usr/bin/env bash
# Says what a run of Publish packages releases: one line of release tags, such as LouisAgent.Core-0.3.1, joined by
# spaces, and nothing when there is nothing to release. With no argument, as a merge runs it, the releases are the
# packages whose source changed since their last tag, each at its next version. Given --tags, they are the tags a
# person put on this commit. Whatever the mode, the commit must be one origin/main holds and every name a release
# tag's, or the script stops with nothing on its output and the reason on its error stream, so no job after it packs
# anything. The publish workflow runs it as `bash .github/scripts/find-releases.sh`; the how-to is
# src/docs/guides/publish-the-framework.md.
set -euo pipefail

# Names and their order are read by their bytes, the same on every machine.
export LC_ALL=C

# A package's name, a dash and a version x.y.z, all a merge's release may be; a tag a person puts by hand may carry a
# pre-release after it, as 0.2.0-beta.1. Nothing else reaches the jobs after this one, which pass the names on to a
# shell.
merge_release='^LouisAgent\.[A-Za-z.]+-[0-9]+\.[0-9]+\.[0-9]+$'
release_tag='^LouisAgent\.[A-Za-z.]+-[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$'

# Every package is built with these, so a change to one of them changes them all.
shared_sources=(Directory.Build.props Directory.Build.targets src/web/FrameworkSass.props)

# What a package ships from outside its own folder: its name, a space, and the path from the repository's root with
# the wildcards its project file has. PackagesTests holds the list to the project files.
outside_sources=(
  "LouisAgent.Web.Testing src/tests/engine/LouisAgent.SessionStream.Tests/Fixtures/*.sse"
  "LouisAgent.Web.Testing src/tests/engine/LouisAgent.SessionStream.Tests/Fixtures/session-stream.expected.json"
)

# The commit types that move the minor, as Conventional Commits writes them: a feature, and any type marked breaking.
feature='^feat(\([^)]*\))?!?:'
breaking='^[a-z]+(\([^)]*\))?!:'

fail() {
  echo "find-releases.sh: $1" >&2
  exit 1
}

# Says on the error stream that a package changed and why it is left alone all the same.
leave() {
  echo "find-releases.sh: $1 is not released: $2" >&2
}

mode="${1:-}"
[ "$#" -le 1 ] || fail "too many arguments; give --tags, or nothing."
case "$mode" in
  --tags | "") ;;
  *) fail "unknown argument '$mode'; give --tags, or nothing." ;;
esac

# The project files and their folders are read from the repository's root.
root=$(git rev-parse --show-toplevel)
cd "$root"

# Nothing is released from a commit main doesn't hold: a tag on a branch nobody merged would publish code nobody
# reviewed. The check fails on an error too, such as no origin/main at all.
head=$(git rev-parse HEAD)
if ! git merge-base --is-ancestor "$head" origin/main; then
  fail "origin/main does not hold $head, so nothing is released from it."
fi

# The project file of each package by the package's name, the ProjectReference elements of each project file, and each
# package's newest tag, of all there are and of those this commit's history holds.
declare -A project_of references_of newest newest_merged

# Reads every project file of the commit once.
read_projects() {
  local projects references line name
  projects=$(git grep -lF '<IsPackable>true</IsPackable>' HEAD -- '*.csproj') || fail "no project is a package."
  while IFS= read -r line; do
    name="${line##*/}"
    project_of["${name%.csproj}"]="${line#HEAD:}"
  done <<< "$projects"

  references=$(git grep -oE '<ProjectReference[^>]*' HEAD -- '*.csproj') || fail "no project references another."
  while IFS= read -r line; do
    line="${line#HEAD:}"
    references_of["${line%%:*}"]+="${line#*:}"$'\n'
  done <<< "$references"
}

# Keeps the first tag of each package in the named array, from a list with the newest first.
keep_newest() {
  local -n newest_of="$1"
  local tag name
  while IFS= read -r tag; do
    [ -n "$tag" ] || continue
    name="${tag%%-*}"
    newest_of["$name"]="${newest_of[$name]:-$tag}"
  done <<< "$2"
}

# Reads the release tags, newest first by version, where 0.10.0 is above 0.9.0 and a release above its pre-release.
read_tags() {
  local list=(git -c versionsort.suffix=- tag --list 'LouisAgent.*-*' --sort=-v:refname) tags merged
  tags=$("${list[@]}")
  [ -n "$tags" ] || fail "there is no LouisAgent.* tag here, so the last releases are unknown; fetch every tag."
  merged=$("${list[@]}" --merged HEAD)
  keep_newest newest "$tags"
  keep_newest newest_merged "$merged"
}

# Sets referenced to the project file an Include names, seen from the project that holds it. A project file writes its
# folders with backslashes and climbs with .., and git's paths have neither.
follow_reference() {
  local segments segment path=()
  IFS=/ read -ra segments <<< "${1%/*}/${2//\\//}"
  for segment in "${segments[@]}"; do
    if [ "$segment" = .. ]; then unset 'path[-1]'; else path+=("$segment"); fi
  done
  local IFS=/
  referenced="${path[*]}"
}

# Sets sources to everything a package is built from: its own folder and the folder of every project it references,
# however far down, each with what it ships from outside, and the shared build files. A reference this can't follow to
# a package stops the run, since a change behind it would go unseen.
collect_sources() {
  local built_from=("${project_of[$1]}") project reference name outside i
  sources=("${shared_sources[@]}")
  for ((i = 0; i < ${#built_from[@]}; i++)); do
    project="${built_from[i]}"
    name="${project##*/}"
    name="${name%.csproj}"
    [ "${project_of[$name]:-}" = "$project" ] || fail "$1 is built on $project, which is no package's project file."

    sources+=("${project%/*}")
    for outside in "${outside_sources[@]}"; do
      if [ "${outside%% *}" = "$name" ]; then sources+=(":(glob)${outside#* }"); fi
    done

    while IFS= read -r reference; do
      [ -n "$reference" ] || continue
      [[ "$reference" =~ Include=\"([^\"]+)\" ]] || fail "$project has a reference with no Include on its line."
      follow_reference "$project" "${BASH_REMATCH[1]}"
      if [[ " ${built_from[*]} " != *" $referenced "* ]]; then built_from+=("$referenced"); fi
    done <<< "${references_of[$project]:-}"
  done
}

# Whether the package's source differs between a tag and this commit; git's own failure stops the run.
changed_since() {
  local status=0
  git diff --quiet "refs/tags/$1" HEAD -- "${sources[@]}" || status=$?
  [ "$status" -le 1 ] || fail "git could not compare $1 with this commit."
  [ "$status" -eq 1 ]
}

# Sets version to the one after a tag, by the types of the commits since that touch the package's source: a feature
# moves the minor, and while the major is 0 a breaking change does too, so a merge never cuts 1.0; anything else moves
# the patch. Every side of a merge is walked, since a pull request's commits are on the side it brought in.
choose_version() {
  local major minor patch subjects subject raises_minor=no
  IFS=. read -r major minor patch <<< "${1##*-}"
  subjects=$(git log --no-merges --full-history --format=%s "refs/tags/$1..HEAD" -- "${sources[@]}")
  while IFS= read -r subject; do
    if [[ "${subject,,}" =~ $feature ]]; then raises_minor=yes; fi
    if [ "$major" -eq 0 ] && [[ "${subject,,}" =~ $breaking ]]; then raises_minor=yes; fi
  done <<< "$subjects"

  version="$major.$minor.$((patch + 1))"
  if [ "$raises_minor" = yes ]; then version="$major.$((minor + 1)).0"; fi
}

# Sets version to a package's next one, or to nothing when it isn't released from this commit.
find_version() {
  local name="$1" last="${newest_merged[$1]:-}" newest_tag="${newest[$1]:-}"
  version=""
  if [ -z "$newest_tag" ]; then
    version=0.1.0
    return
  fi

  collect_sources "$name"
  if [ -n "$last" ] && ! changed_since "$last"; then return; fi

  # A version only goes up, so a package released already from a later commit isn't released from this one.
  if [ "$last" != "$newest_tag" ]; then
    leave "$name" "its newest tag, $newest_tag, is not in this commit's history."
    return
  fi

  [[ "$last" =~ $release_tag ]] || fail "the tag '$last' is not a release tag: a package's name, a dash and a version."
  if ! [[ "$last" =~ $merge_release ]]; then
    leave "$name" "its newest tag, $last, is a pre-release, so its next release is a tag put by hand."
    return
  fi

  choose_version "$last"
}

# Adds the packages this commit changed to the releases, each at its next version.
add_changed_packages() {
  local names name
  read_projects
  read_tags
  names=$(printf '%s\n' "${!project_of[@]}" | sort)
  for name in $names; do
    find_version "$name"
    [ -n "$version" ] || continue
    [[ "$name-$version" =~ $merge_release ]] || fail "'$name-$version' is not a release: a package's name and x.y.z."
    releases+=("$name-$version")
  done
}

# Adds the release tags on this commit to the releases.
add_tags_on_the_commit() {
  local tags tag
  tags=$(git tag --points-at HEAD --list 'LouisAgent.*-*' --sort=refname)
  while IFS= read -r tag; do
    [ -n "$tag" ] || continue
    [[ "$tag" =~ $release_tag ]] || fail "the tag '$tag' is not a release tag: a package's name, a dash and a version."
    releases+=("$tag")
  done <<< "$tags"
}

# Every name is checked before any is written, so one that is wrong stops the whole run.
releases=()
if [ "$mode" = --tags ]; then add_tags_on_the_commit; else add_changed_packages; fi
if [ "${#releases[@]}" -gt 0 ]; then
  echo "${releases[*]}"
fi
