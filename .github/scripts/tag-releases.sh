#!/usr/bin/env bash
# Tags a commit with what a run of Publish packages put on the feed: RELEASES is the finder's line of names, such as
# LouisAgent.Core-0.3.1, and SHA the commit. A missing tag is made, and one that is on the commit already is left as
# it is, so the run can be run again; one on another commit is never moved, and anything GitHub answers that isn't
# expected stops the script with the reason on its error stream. The publish workflow's tag job runs it as
# `bash .github/scripts/tag-releases.sh`, with the gh command line's token in GH_TOKEN; the how-to is
# src/docs/guides/publish-the-framework.md.
set -euo pipefail

: "${RELEASES:?names no release to tag}" "${SHA:?is not the commit to tag}" "${GITHUB_REPOSITORY:?is not set}"

# What a tag, and an annotated tag's own object, point at: the kind of object and its name.
points_at='"\(.object.type) \(.object.sha)"'

fail() {
  echo "tag-releases.sh: $1" >&2
  exit 1
}

# Asks GitHub's API, and sets status to the answer's HTTP status and answer to its last line, which is what a --jq
# filter made of it. gh fails on a refusal and on a network error alike, so only the status line tells a 404 from
# GitHub from no answer at all, whose status is that.
ask() {
  local response protocol
  response=$(gh api --include "$@") || true
  answer="${response##*$'\n'}"
  read -r protocol status _ <<< "$response"
  if [[ "$protocol" = HTTP/* ]]; then status="HTTP $status"; else status="no answer"; fi
}

# Makes a tag on the commit. A lightweight one, as a tag put by hand is, so it needs no name and date of its own.
make_tag() {
  ask --method POST "repos/$GITHUB_REPOSITORY/git/refs" -f "ref=refs/tags/$1" -f "sha=$SHA"
  [ "$status" = "HTTP 201" ] || fail "the tag $1 was not made; GitHub gave $status."
  echo "Tagged $SHA with $1."
}

# Sees that a release's tag is on the commit, and makes it when there is none. A tag a person made with a message is
# an object of its own, which says in turn what it points at.
tag_release() {
  ask "repos/$GITHUB_REPOSITORY/git/ref/tags/$1" --jq "$points_at"
  if [ "$status" = "HTTP 404" ]; then
    make_tag "$1"
    return
  fi

  if [ "$status" = "HTTP 200" ] && [ "${answer%% *}" = tag ]; then
    ask "repos/$GITHUB_REPOSITORY/git/tags/${answer#* }" --jq "$points_at"
  fi
  [ "$status" = "HTTP 200" ] || fail "where the tag $1 is could not be read; GitHub gave $status."
  [ "$answer" = "commit $SHA" ] || fail "the tag $1 is on ${answer#* }, not on $SHA, and a tag is never moved."
  echo "$1 is on $SHA already."
}

for release in $RELEASES; do
  tag_release "$release"
done
