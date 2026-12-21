#!/usr/bin/env bash
# Says what a run of Publish packages releases: one line of release tags, such as LouisAgent.Core-0.3.1, joined by
# spaces, and nothing when there is nothing to release. Given --tags, the releases are the tags a person put on this
# commit. Whatever the mode, the commit must be one origin/main holds and every name a release tag's, or the script
# stops with nothing on its output and the reason on its error stream, so no job after it packs anything. The
# publish workflow runs it as `bash .github/scripts/find-releases.sh`; the how-to is
# src/docs/guides/publish-the-framework.md.
set -euo pipefail

# A package's name, a dash and a version x.y.z; a tag a person puts by hand may carry a pre-release after it, as
# 0.2.0-beta.1. Nothing else reaches the jobs after this one, which pass the names on to a shell.
release_tag='^LouisAgent\.[A-Za-z.]+-[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$'

fail() {
  echo "find-releases.sh: $1" >&2
  exit 1
}

mode="${1:-}"
[ "$#" -le 1 ] || fail "too many arguments; give --tags, or nothing."
case "$mode" in
  --tags | "") ;;
  *) fail "unknown argument '$mode'; give --tags, or nothing." ;;
esac

# Nothing is released from a commit main doesn't hold: a tag on a branch nobody merged would publish code nobody
# reviewed. The check fails on an error too, such as no origin/main at all.
head=$(git rev-parse HEAD)
if ! git merge-base --is-ancestor "$head" origin/main; then
  fail "origin/main does not hold $head, so nothing is released from it."
fi

if [ "$mode" != "--tags" ]; then
  fail "give --tags: only the tags on this commit can be listed yet."
fi

# Every name is checked before any is written, so one bad tag stops the whole run.
tags=$(git tag --points-at HEAD --list 'LouisAgent.*-*' --sort=refname)
releases=()
while IFS= read -r tag; do
  [ -n "$tag" ] || continue
  [[ "$tag" =~ $release_tag ]] || fail "the tag '$tag' is not a release tag: a package's name, a dash and a version."
  releases+=("$tag")
done <<< "$tags"

if [ "${#releases[@]}" -gt 0 ]; then
  echo "${releases[*]}"
fi
