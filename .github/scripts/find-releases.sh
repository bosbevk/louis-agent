#!/usr/bin/env bash
# Says what a run of Publish packages releases: one line of release tags, such as LouisAgent.Core-0.3.1, joined by
# spaces, and nothing when there is nothing to release. The release tags on this commit are always in it. Given --tags,
# as a hand tag's run gives it, they are all of it. With no argument, as a merge runs it, every package that changed is
# there too, and every package built on one, each at its next version. One is left alone, with the reason on the error
# stream, when it or a package it is built on is in pre-release or was released from a later commit.
#
# Whatever the mode, the script stops with nothing on its output, and the reason on its error stream, when origin/main
# doesn't hold the commit, when a name isn't a release's, or when a tag put by hand would leave behind a changed package
# it is built on; so no job after it packs anything. The publish workflow runs it as
# `bash .github/scripts/find-releases.sh`; the how-to is src/docs/guides/publish-the-framework.md.
set -euo pipefail

# Names and their order are read by their bytes, the same on every machine.
export LC_ALL=C

# Main as the remote has it, by its whole name: a tag called origin/main would come before it under the short one.
main=refs/remotes/origin/main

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

# Says on the error stream why a package that is due a release is left alone all the same.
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
if ! git merge-base --is-ancestor "$head" "$main"; then
  fail "origin/main does not hold $head, so nothing is released from it."
fi

# By each package's name: its project file, and its newest tag, of those main holds and of those this commit's history
# holds. By each project file: its ProjectReference elements.
declare -A project_of references_of newest newest_merged

# Every LouisAgent tag there is, a line each, those on a commit main doesn't hold too: each name can be used only once.
all_tags=""

# What is worked out as it is asked for: whether a package changed, and the packages this run releases.
declare -A changed released
releases=()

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

# Reads the release tags, newest first by version, where 0.10.0 is above 0.9.0 and a release above its pre-release. A
# tag on a commit main doesn't hold was refused, so it is nobody's last release.
read_tags() {
  local list=(git -c versionsort.suffix=- tag --list 'LouisAgent.*-*' --sort=-v:refname) on_main merged
  all_tags=$("${list[@]}")
  on_main=$("${list[@]}" --merged "$main")
  [ -n "$on_main" ] || fail "there is no LouisAgent.* tag here, so the last releases are unknown; fetch every tag."
  merged=$("${list[@]}" --merged HEAD)
  keep_newest newest "$on_main"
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

# Sets closure to a package and every package it is built on, however far down. A reference this can't follow to a
# package stops the run, since a change behind it would go unseen.
collect_closure() {
  closure=("$1")
  local project reference name i
  for ((i = 0; i < ${#closure[@]}; i++)); do
    project="${project_of[${closure[i]}]}"
    while IFS= read -r reference; do
      [ -n "$reference" ] || continue
      [[ "$reference" =~ Include=\"([^\"]+)\" ]] || fail "$project has a reference with no Include on its line."
      follow_reference "$project" "${BASH_REMATCH[1]}"
      name="${referenced##*/}"
      name="${name%.csproj}"
      [ "${project_of[$name]:-}" = "$referenced" ] ||
        fail "$1 is built on $referenced, which is no package's project file."
      if [[ " ${closure[*]} " != *" $name "* ]]; then closure+=("$name"); fi
    done <<< "${references_of[$project]:-}"
  done
}

# Sets sources to what these packages are made from: the folder of each, what it ships from outside, and the shared
# build files.
collect_sources() {
  local name outside
  sources=("${shared_sources[@]}")
  for name in "$@"; do
    sources+=("${project_of[$name]%/*}")
    for outside in "${outside_sources[@]}"; do
      if [ "${outside%% *}" = "$name" ]; then sources+=(":(glob)${outside#* }"); fi
    done
  done
}

# Whether the sources differ between a tag and this commit; git's own failure stops the run.
changed_since() {
  local status=0
  git diff --quiet "refs/tags/$1" HEAD -- "${sources[@]}" || status=$?
  [ "$status" -le 1 ] || fail "git could not compare $1 with this commit."
  [ "$status" -eq 1 ]
}

# Whether a package's own source is in none of its releases: it has no tag in this commit's history, or it differs from
# the newest. Each package is compared once, however many are built on it.
has_changed() {
  if [ -z "${changed[$1]:-}" ]; then
    changed["$1"]=yes
    if [ -n "${newest_merged[$1]:-}" ]; then
      collect_sources "$1"
      if ! changed_since "${newest_merged[$1]}"; then changed["$1"]=no; fi
    fi
  fi
  [ "${changed[$1]}" = yes ]
}

# Whether a package, whose closure is collected, is due a release. It is when anything it is built from has changed,
# although its own tag may have come after that change: its version on the feed points at a neighbour without it. It is
# as well when a neighbour changed since its own tag and has been released already.
is_due() {
  local member
  for member in "${closure[@]}"; do
    if has_changed "$member"; then return 0; fi
  done
  collect_sources "${closure[@]}"
  changed_since "${newest_merged[$1]}"
}

# Sets hold to the reason a merge may release neither a package nor what is built on it, or to nothing. A version only
# goes up, so a package released already from a later commit isn't released from this one, and a release should never
# depend on a pre-release (NuGet's warning NU5104).
find_hold() {
  local tag="${newest[$1]:-}"
  hold=""
  [ -n "$tag" ] || return 0
  [[ "$tag" =~ $release_tag ]] || fail "the tag '$tag' is not a release tag: a package's name, a dash and a version."
  if [ "$tag" != "${newest_merged[$1]:-}" ]; then
    hold="newest tag, $tag, is not in this commit's history."
  elif ! [[ "$tag" =~ $merge_release ]]; then
    hold="newest tag, $tag, is a pre-release, so its next release is a tag put by hand."
  fi
}

# Sets version to the one after a tag, by the types of the commits since that touch the sources: a feature moves the
# minor, and while the major is 0 a breaking change does too, so a merge never cuts 1.0; anything else, no commit at
# all too, moves the patch. Every side of a merge is walked, since a pull request's commits are on the side it brought
# in.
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
  local member
  version=""
  collect_closure "$1"
  is_due "$1" || return 0

  for member in "${closure[@]}"; do
    find_hold "$member"
    [ -n "$hold" ] || continue
    if [ "$member" = "$1" ]; then leave "$1" "its $hold"; else leave "$1" "it is built on $member, whose $hold"; fi
    return 0
  done

  version=0.1.0
  if [ -n "${newest_merged[$1]:-}" ]; then
    collect_sources "${closure[@]}"
    choose_version "${newest_merged[$1]}"
  fi

  # A refused tag has its name all the same, and a tag is never moved, so the next free version is used.
  while [[ $'\n'"$all_tags"$'\n' = *$'\n'"$1-$version"$'\n'* ]]; do
    version="${version%.*}.$((${version##*.} + 1))"
  done
}

# Adds a release to the run's.
release() {
  releases+=("$1")
  released["${1%%-*}"]=yes
}

# Adds the release tags on this commit to the releases, whoever put them there: a person, or an earlier attempt of this
# run.
add_tags_on_the_commit() {
  local tags tag
  tags=$(git tag --points-at HEAD --list 'LouisAgent.*-*' --sort=refname)
  while IFS= read -r tag; do
    [ -n "$tag" ] || continue
    [[ "$tag" =~ $release_tag ]] || fail "the tag '$tag' is not a release tag: a package's name, a dash and a version."
    [ -n "${project_of[${tag%%-*}]:-}" ] || fail "the tag $tag names no package."
    release "$tag"
  done <<< "$tags"
}

# Adds every package that is due a release to the releases, each at its next version. One tagged on this commit is
# there already.
add_due_packages() {
  local names name
  names=$(printf '%s\n' "${!project_of[@]}" | sort)
  for name in $names; do
    [ -z "${released[$name]:-}" ] || continue
    find_version "$name"
    [ -n "$version" ] || continue
    [[ "$name-$version" =~ $merge_release ]] || fail "'$name-$version' is not a release: a package's name and x.y.z."
    release "$name-$version"
  done
}

# Stops the run when a tag on this commit would leave behind a package it is built on: one that changed since its last
# release and isn't in this run's, so the version on the feed, or the lack of one, would be what the tag points at.
check_tags_leave_nothing_behind() {
  local tag member
  for tag in "$@"; do
    collect_closure "${tag%%-*}"
    for member in "${closure[@]}"; do
      [ -z "${released[$member]:-}" ] || continue
      if has_changed "$member"; then
        fail "$tag is built on $member, which changed since its last release and has no release here; tag it on this commit too."
      fi
    done
  done
}

read_projects
read_tags

# Every name is checked before any is written, so one that is wrong stops the whole run.
add_tags_on_the_commit
tagged=("${releases[@]}")
if [ "$mode" != --tags ]; then add_due_packages; fi
check_tags_leave_nothing_behind "${tagged[@]}"

if [ "${#releases[@]}" -gt 0 ]; then
  names=$(printf '%s\n' "${releases[@]}" | sort)
  echo "${names//$'\n'/ }"
fi
