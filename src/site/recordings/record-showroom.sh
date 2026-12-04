#!/usr/bin/env bash
# Records the showroom's three conversations for the site's demo pages: a restaurant, a law practice and a
# guesthouse, each a few turns with its made-up business's agent. A few cents a business on the site's model. Run from
# the repo root, with the site's image built and its secrets file written:
#   pwsh src/site/docker/up.ps1 build
#   pwsh src/site/docker/settings.ps1
#   bash src/site/recordings/record-showroom.sh            # a dry run: no mail goes out, nothing is saved
#   SEND_MAIL=1 bash src/site/recordings/record-showroom.sh  # the recording: each booking mails Packs:Leads:To, once
#   ONLY=seemeeu-guesthouse SEND_MAIL=1 bash src/site/recordings/record-showroom.sh  # one business alone
# The site's own image runs on a spare port as Docker, so it reads its appsettings.Docker.json (the time zone, the
# lead's addresses, the peer), open on localhost only, its secrets file handed to Docker as it is, so no key is read
# here. Each page's questions are word for word the ones below (ShowroomPagesTests).
set -euo pipefail

port="${RECORD_PORT:-5079}"
out="src/site/LouisAgent.Site/wwwroot/recordings/showroom"
# The site's secrets file, in the folder the sites' config/.env names, outside every repository.
folder=$(sed -n 's/^SITE_SECRETS_FOLDER=//p' src/site/config/.env 2>/dev/null | tr -d '\r"')
[ -n "$folder" ] || {
  echo "Set SITE_SECRETS_FOLDER in src/site/config/.env, then run pwsh src/site/docker/settings.ps1." >&2
  exit 1
}
secrets="$folder/secrets.site.env"

# A dry run sends no mail (the lead goes to the log) and keeps what it heard in a scratch folder.
mail=(-e Packs__Leads__ApiKey=)
if [ "${SEND_MAIL:-}" = "1" ]; then mail=(); else out="$(mktemp -d)"; fi
mkdir -p "$out"

[ -f "$secrets" ] || { echo "No $secrets: run pwsh src/site/docker/settings.ps1 first." >&2; exit 1; }

# Open without a key on localhost: Api:Auth off lets the host start keyless, and the key the secrets carry is blanked,
# since a key that is set is always asked for. The chats stay in memory: no MongoDB runs beside it here.
MSYS_NO_PATHCONV=1 docker run -d --rm --name louis_agent_showroom -p "127.0.0.1:$port:8080" --env-file "$secrets" \
  -e ASPNETCORE_ENVIRONMENT=Docker -e DOTNET_ENVIRONMENT=Docker -e Api__Auth=off -e Api__ApiKey= \
  -e Api__Sessions__Store=memory "${mail[@]}" louis-agent-site:latest >/dev/null
trap 'docker stop louis_agent_showroom >/dev/null 2>&1 || true' EXIT
# Ready within two minutes, or say so: a host that stops at start-up is gone, and would be waited on for ever.
for _ in $(seq 60); do
  if curl -fs "http://127.0.0.1:$port/health" >/dev/null; then break; fi
  sleep 2
done
curl -fs "http://127.0.0.1:$port/health" >/dev/null || { echo "The site's host did not start." >&2; exit 1; }

# One session as the business, each turn's stream saved as it came, as {business}-{n}.sse. The agent can pass a
# booking on (leads) and show a place on its website (site, F127.1); the first question carries the website's page,
# its words and its places, as the guide's widget sends the page in view (pages/{business}.json, held to the mock's
# places by ShowroomPagesTests).
record() {
  local business="$1"
  shift
  # With ONLY set, only that business is recorded; the others keep their recordings.
  if [ -n "${ONLY:-}" ] && [ "$business" != "$ONLY" ]; then return; fi
  local session page
  session=$(curl -s -X POST "http://127.0.0.1:$port/v1/sessions" -H "content-type: application/json" \
    -d "{\"identity\":\"$business\",\"toolsets\":[\"leads\",\"site\"],\"time_zone\":\"Africa/Johannesburg\"}" |
    sed -n 's/.*"session_id":"\([^"]*\)".*/\1/p')
  page=$(cat "src/site/recordings/pages/$business.json")
  local turn=0 body status shown
  body="$(mktemp)"
  for question in "$@"; do
    turn=$((turn + 1))
    # The body goes through a file, as bytes, so no shell on any system changes a character of the page's words.
    if [ "$turn" = "1" ]; then
      printf '{"message":"%s","page":%s}' "$question" "$page" > "$body"
    else
      printf '{"message":"%s"}' "$question" > "$body"
    fi
    status=$(curl -s -N -o "$out/$business-$turn.sse" -w "%{http_code}" -X POST \
      "http://127.0.0.1:$port/v1/sessions/$session/messages" -H "content-type: application/json" \
      --data-binary "@$body")
    # A turn the host refused is said, with what it answered, and the business stops there.
    if [ "$status" != "200" ]; then
      echo "$business $turn: the host answered $status: $(head -c 300 "$out/$business-$turn.sse")" >&2
      return
    fi
    echo "$business $turn: $(grep -o '"text_delta","text":"[^"]*"' "$out/$business-$turn.sse" |
      sed 's/.*"text":"//; s/"$//' | tr -d '\n')"
    # Where the agent took the visitor on its website, if it did.
    shown=$(grep -o '"name":"ShowPage","input":{"path":"[^"]*"' "$out/$business-$turn.sse" |
      sed 's/.*"path":"//; s/"$//' | tr '\n' ' ' || true)
    if [ -n "$shown" ]; then echo "  shown: $shown"; fi
  done
  rm -f "$body"
}

record wheatfield-kitchen \
  'Hi, are you open for lunch on Sunday? We are a family of five, with two small kids.' \
  'Lovely. Could we book a table for Sunday at half past twelve?' \
  'Sam Botha, and my email is sam@example.com' \
  'Yes please, send it.'

record koringland-attorneys \
  'Good morning. I need to change my will after my divorce. What should I put in it?' \
  'Okay, I would like a consultation then, on a Thursday morning if possible.' \
  'Anna de Villiers, anna@example.com' \
  'Yes, please send it.'

record seemeeu-guesthouse \
  'Hi, do you have a sea-view room for this Friday and Saturday night? We are two, and we would like to bring our dog.' \
  'Then the garden room, please. Is the beach far, and what time is breakfast?' \
  'Marike Botha, marike@example.com' \
  'Yes please, send it.'

echo "Saved to $out. Read each for anything private before committing."
