#!/usr/bin/env bash
# Runs before every Write and Edit and every call of Rider's four writing tools, reformat_file, rename_refactoring,
# safe_delete and move_type_to_namespace (.claude/settings.json, PreToolUse), and acts only on a call made inside an
# agent: one that carries an agent_type. The main session's calls carry none, and pass at the first check.
#
# Each craft's builder writes only its own files (ADR 0145). The table below says whose each path is, read top to
# bottom, and the last row that matches wins, as GitHub's code owners file does; a path is matched in any case, with
# a backslash read as a slash, and a path that holds a .. part is refused. Where a path lies, git says: the guard runs
# git rev-parse in the path's nearest folder that exists, and takes that checkout as louis-agent's only when its
# common git folder is the one CLAUDE_PROJECT_DIR's checkout has, so a worktree of louis-agent counts and another
# checkout doesn't. Inside louis-agent a path is read from its checkout's root against rows 1 to 8; outside, against
# rows 9 and 10 only, from the root of the checkout it is in, where a row's leading **/ stands for that root, or whole
# when it is in none. A path no row claims, .claude/settings.local.json and anything in git's own folder, louis-agent's
# or any other checkout's, where git says a folder is inside it or the path from a checkout's root starts at its .git,
# are refused for everyone, and so is every write by an agent with no row. So is a device path, \\?\ or \\.\, and a
# network path, \\host\share, as a file or as Rider's root, in backslashes or slashes, which git can't place.
#
# Rider's tools name their files from the solution's root, and their rootFolder, or projectPath, picks the solution: a
# root outside louis-agent is refused, and a file given relative with no root to place it too. Rider's rename, safe
# delete and namespace move change files besides the one they name, every file that uses the symbol, which this guard
# can't see, so they are refused for every agent but the software engineer, and judged by the one file they name.
#
# It stops an honest slip, not a write built to get past it: a builder's write through Bash or PowerShell, a golden
# file a test run rewrites, a short 8.3 name or a link to another folder all get past it. Claude Code resolves an
# agent's name without regard to case, so this does too. It blocks a call when it ends with code 2, or with any other
# failure under onFailure "block", so every path out of this script that isn't a clear pass ends with code 2. Its
# cases are in test-path-guard.sh beside it.

# A call with no agent_type, the main session's, passes here, before anything else, with bash's own built-ins alone, so
# a mistake further down never refuses the session's own writes. The key is matched as JSON writes it, so a file's own
# text, whose quotes arrive escaped, can't pose as it.
IFS= read -r -N 2147483647 raw
[[ "$raw" == *\"agent_type\"* ]] || exit 0
LC_ALL=C
agent="agent with an agent_type this check can't read"

refuse() {
    echo "Refused: the $agent writes only the files of its own craft (.claude/hooks/path-guard.sh), and $1. Hand the change back to the session that started you, which gives it to that craft's builder." >&2
    exit 2
}

unreadable() { refuse "this check can't read the call"; }

# A JSON string's contents, decoded into value: an escape this can't read, or a letter below a space, is refused.
decode() {
    local s="$1" k=0 c hex
    value=""
    while [ $k -lt ${#s} ]; do
        c="${s:k:1}"
        if [ "$c" = '\' ]; then
            k=$((k + 1))
            c="${s:k:1}"
            case "$c" in
                '"' | '\' | /) ;;
                u)
                    hex="${s:k+1:4}"
                    if ! [[ "$hex" =~ ^00[2-7][0-9a-fA-F]$ ]]; then unreadable; fi
                    printf -v c '%b' "\\x${hex:2:2}"
                    k=$((k + 4)) ;;
                *) unreadable ;;
            esac
        fi
        value+="$c"
        k=$((k + 1))
    done
}

# A key's string value, decoded into value; it answers 1 when the call has no such key. A key's quotes arrive as JSON
# writes them only where it is a key, so a file's text can't pose as one, and a key given twice is refused, so a tool's
# own input can't stand in for the call's. The count comes first, since a literal count is quick on a large Write.
field() {
    local key="$1" left at twice text
    left="${raw//\"$key\"/}"
    [ ${#left} -lt ${#raw} ] || return 1
    at="[{,][[:space:]]*\"$key\"[[:space:]]*:"
    twice="$at.*$at"
    text="$at"'[[:space:]]*"(([^"\\]|\\.)*)"'
    if [ $((${#raw} - ${#left})) -gt $((${#key} + 2)) ] && [[ "$raw" =~ $twice ]]; then unreadable; fi
    if [[ "$raw" =~ $text ]]; then decode "${BASH_REMATCH[1]}"; return 0; fi
    if [[ "$raw" =~ $at ]]; then unreadable; fi
    return 1
}

field agent_type || exit 0
agent="${value,,}"

trap 'refuse "this check failed to run"' ERR
set -o pipefail
unset GIT_DIR GIT_WORK_TREE GIT_COMMON_DIR

# The table, top to bottom: each row the agents it names, then the paths it gives them, each list on one line. A path
# is a glob from the checkout's root, where ** is any folders, * any name and {a,b} either; one that starts with ! takes
# its match out of the row. Rows 1 to 8 hold inside louis-agent.
agents=()
paths=()
row() { agents+=("$1"); paths+=("$2"); }
# 1. The software engineer's: the code and its tests, the guards, settings.json, CI and the build's own files.
row "software-engineer" "src/** packs/** demos/** .claude/hooks/** .claude/settings.json .github/** Directory.Build.* .editorconfig .gitattributes .gitignore .config/** .dockerignore .gitmessage THIRD-PARTY-NOTICES.md"
# 2. The technical writer's: the docs and their diagrams, the agents, skills and rules, and the guides at the root.
row "technical-writer" "src/docs/** packs/docs/** demos/*/docs/** .claude/{agents,skills,rules}/** .claude/README.md .codex/** .agents/** CLAUDE.md AGENTS.md README.md ROADMAP.md LICENSE src/engine/LouisAgent.Core/CLAUDE.md src/engine/LouisAgent.Core/AGENTS.md"
# 3. A project's design doc and its diagrams, its code's builder's.
row "software-engineer" "**/docs/projects/**"
# 4. The frontend engineer's: Razor, its code-behind, styles, scripts and wwwroot, and a page's words and content in the
# web and site projects.
row "frontend-engineer" "**/*.razor **/*.razor.cs **/*.css **/*.scss **/*.razor.js **/wwwroot/** src/web/LouisAgent.Web*/**/*Words.cs src/web/LouisAgent.Web*/**/Content/** src/site/LouisAgent.Site*/**/*Words.cs src/site/LouisAgent.Site*/**/Content/** packs/web/**/*Words.cs packs/web/**/Content/** demos/*/web/**/*Words.cs demos/*/web/**/Content/**"
# 4a. The thirteen bUnit test projects, the frontend and software engineers' both.
row "frontend-engineer software-engineer" "src/tests/web/LouisAgent.Web.Tests/** src/tests/web/LouisAgent.Web.Framework.Tests/** src/tests/web/LouisAgent.Web.Evals.Tests/** src/tests/web/LouisAgent.Web.Evals.Public.Tests/** src/tests/web/LouisAgent.Web.Docs.Tests/** src/tests/web/LouisAgent.Web.Budgets.Tests/** src/tests/web/LouisAgent.Web.Accounts.Tests/** src/tests/site/LouisAgent.SiteFramework.Tests/** src/tests/site/LouisAgent.Site.Tests/** packs/tests/LouisAgent.Packs.Git.Web.Tests/** packs/tests/LouisAgent.Packs.Files.Web.Tests/** demos/starter/tests/LouisAgent.Starter.Tests/** demos/louis-agent/tests/LouisAgent.CodeReview.Tests/**"
# 5. The AI engineer's: the prompts our agents read, outside .claude, .codex and the tests; then core's shared prompts and
# skills, the packs' skills, the five evals, the recordings and the published eval files.
row "ai-engineer" "**/agents/**/*.md !.claude/** !.codex/** !src/tests/**"
row "ai-engineer" "src/engine/LouisAgent.Core/shared/** src/engine/LouisAgent.Core/skills/** packs/tools/*/skills/** **/agents/**/*.eval.json **/recordings/** **/wwwroot/evals/**"
# 6. The framework's word machinery, the software engineer's.
row "software-engineer" "src/web/LouisAgent.Web/Words/PartWords.cs src/web/LouisAgent.Web/Chats/Calls/CallWords.cs src/web/LouisAgent.Web/Content/Source.cs src/web/LouisAgent.Web/Content/Sources.cs"
# 7. The solution, the software engineer's and the technical writer's.
row "software-engineer technical-writer" "louis-agent-solution.sln"
# 8. The six prompt goldens, the software engineer's and the AI engineer's.
row "software-engineer ai-engineer" "demos/louis-agent/tests/LouisAgent.Coding.Catalog.Tests/Golden/ModelRequestSnapshot.json demos/louis-agent/tests/LouisAgent.Coding.Catalog.Tests/Golden/ToolMessageSnapshot.json packs/tests/LouisAgent.Packs.Calculator.Tests/Messages/CalculatorToolMessageSnapshot.json packs/tests/LouisAgent.Packs.Docs.Tests/Messages/DocsToolMessageSnapshot.json packs/tests/LouisAgent.Packs.Triage.Tests/Messages/TriageToolMessageSnapshot.json src/tests/engine/LouisAgent.Core.Mcp.Tests/Messages/McpServersToolMessageSnapshot.json"
inside=${#agents[@]}
# 9. Outside louis-agent only: the planning clone's plans, the product manager's, wherever it is cloned; in a checkout,
# only its root's louis-agent/docs, so another louis-agent clone's demos/louis-agent/docs isn't one.
row "product-manager" "**/louis-agent/docs/**"
# 10. Outside louis-agent only: the session's scratchpad, every builder's, but not a checkout inside it, such as a
# planning clone, whose plans stay row 9's.
row "software-engineer technical-writer frontend-engineer ai-engineer product-manager" "<scratchpad>/**"

[[ " ${agents[*]} " == *" $agent "* ]] || refuse "it has no row in the guard's table"

# The tool, then the files it writes and the root Rider places them from.
field tool_name || unreadable
tool="$value"
targets=()
roots=()
rider=false
case "$tool" in
    Write | Edit)
        if field file_path; then targets+=("$value"); fi ;;
    mcp__rider__reformat_file)
        rider=true
        at='[{,][[:space:]]*"files"[[:space:]]*:[[:space:]]*\[(([[:space:]]*"([^"\\]|\\.)*"[[:space:]]*,?)*)[[:space:]]*\]'
        left="${raw//\"files\"/}"
        if [ $((${#raw} - ${#left})) -gt 7 ]; then unreadable; fi
        if [[ "$raw" =~ $at ]]; then
            list="${BASH_REMATCH[1]}"
            item='^[[:space:]]*,?[[:space:]]*"(([^"\\]|\\.)*)"'
            while [[ "$list" =~ $item ]]; do
                list="${list:${#BASH_REMATCH[0]}}"
                decode "${BASH_REMATCH[1]}"
                targets+=("$value")
            done
        fi ;;
    mcp__rider__rename_refactoring | mcp__rider__safe_delete | mcp__rider__move_type_to_namespace)
        rider=true
        if [ "$agent" != software-engineer ]; then
            refuse "Rider's ${tool#mcp__rider__} changes files besides the one it names, which this check can't see, so only the software-engineer runs it"
        fi
        if field filePath; then targets+=("$value"); fi ;;
    *) refuse "the tool $tool is one this check doesn't read" ;;
esac
[ ${#targets[@]} -gt 0 ] || refuse "the call names no file"
scratch=""
if field scratchpad_dir; then scratch="${value//\\//}"; scratch="${scratch%/}"; fi

# A path written the way the guard compares it: slashes for backslashes, in small letters.
plain() { compared="${1//\\//}"; compared="${compared,,}"; }

# Where git says a folder lies: its common git folder, whether it is inside git's own folder, and its path from its
# checkout's root, or nothing when it is in no checkout.
ask_git() {
    local out
    found=()
    out=$(git -C "$1" rev-parse --path-format=absolute --git-common-dir --is-inside-git-dir --show-prefix 2>/dev/null) || return 1
    mapfile -t found <<<"$out"
}

# louis-agent's common git folder, from CLAUDE_PROJECT_DIR's checkout.
home=""
if [ -n "${CLAUDE_PROJECT_DIR:-}" ] && ask_git "${CLAUDE_PROJECT_DIR//\\//}"; then plain "${found[0]}"; home="${compared%/}"; fi
[ -n "$home" ] || refuse "this check can't find louis-agent's checkout from CLAUDE_PROJECT_DIR"

# Says whether git's common folder is louis-agent's.
ours() { plain "$1"; [ "${compared%/}" = "$home" ]; }

# A glob as a regular expression of the whole path, in re; read from another checkout's root, a leading **/ is that
# root.
glob_re() {
    local g="${1,,}" any=$'\x01' folders=$'\x02'
    if $rooted; then g="${g#\*\*/}"; fi
    g="${g//./\\.}"; g="${g//+/\\+}"; g="${g//(/\\(}"; g="${g//)/\\)}"; g="${g//^/\\^}"; g="${g//\$/\\\$}"; g="${g//|/\\|}"
    g="${g//\*\*\//$folders}"; g="${g//\*\*/$any}"; g="${g//\*/[^/]*}"; g="${g//\?/[^/]}"
    g="${g//$folders/(.*/)?}"; g="${g//$any/.*}"
    g="${g//\{/(}"; g="${g//\}/)}"; g="${g//,/|}"
    re="^$g\$"
}

# Says whether a row's paths take a path: one of them matches and none of its ! paths does. The scratchpad's row takes
# a path under the session's scratchpad that is in no checkout.
takes() {
    local path="$1" pattern
    local -a patterns
    read -r -a patterns <<<"$2"
    for pattern in "${patterns[@]}"; do
        [ "${pattern:0:1}" = '!' ] || continue
        glob_re "${pattern:1}"
        if [[ "$path" =~ $re ]]; then return 1; fi
    done
    for pattern in "${patterns[@]}"; do
        if [ "$pattern" = '<scratchpad>/**' ]; then
            plain "$scratch"
            if [ -n "$scratch" ] && ! $checkout && [[ "$path" == "$compared/"* ]]; then return 0; fi
            continue
        fi
        [ "${pattern:0:1}" != '!' ] || continue
        glob_re "$pattern"
        if [[ "$path" =~ $re ]]; then return 0; fi
    done
    return 1
}

# The agents of the last row from first to last that takes a path, as owners, or nothing.
owner_of() {
    local i
    owners=""
    for ((i = $2 - 1; i >= $1; i--)); do
        if takes "$3" "${paths[i]}"; then owners="${agents[i]}"; return 0; fi
    done
    return 0
}

# Names a row's agents the way a refusal says whose a path is.
whose() {
    local -a names
    read -r -a names <<<"$1"
    printf -v named "%s's" "${names[0]}"
    local name
    for name in "${names[@]:1}"; do named+=" or the $name's"; done
}

# Refuses a path, its backslashes read as slashes, that starts with two: a device path, \\?\ or \\.\, or a network
# path, \\host\share, which git and the table can't place.
device_or_network() {
    if [[ "$2" == //* ]]; then refuse "$1 is a device or a network path, which this check can't place"; fi
}

# A path made whole and plain: a relative one placed from the solution's root, or refused; .. refused, . and doubled
# slashes dropped.
whole() {
    local path="${1//\\//}" part lead="" built=""
    local -a parts
    device_or_network "the path $path" "$path"
    if ! [[ "$path" =~ ^([A-Za-z]:)?/ ]]; then
        if ! $rider; then refuse "the path $path isn't a whole path"; fi
        if [ -z "$solution" ]; then refuse "the path $path isn't a whole path, and the call gives no rootFolder to place it"; fi
        path="$solution/$path"
    fi
    if [ "${path:0:1}" = / ]; then lead=/; fi
    IFS=/ read -r -a parts <<<"$path"
    for part in "${parts[@]}"; do
        case "$part" in
            '' | .) ;;
            ..) refuse "the path ${1//\\//} holds a .. part" ;;
            *) built+="${built:+/}$part" ;;
        esac
    done
    target="$lead$built"
}

# The nearest folder of a path that exists, or nothing.
nearest() {
    folder="${1%/*}"
    while :; do
        if [[ "$folder" =~ ^[A-Za-z]:$ ]]; then folder+=/; fi
        if [ -z "$folder" ]; then folder=/; fi
        if [ -d "$folder" ]; then return 0; fi
        case "$folder" in / | [A-Za-z]:/) folder=""; return 0 ;; esac
        folder="${folder%/*}"
    done
}

# Rider's roots: each one louis-agent's checkout or a worktree of it, and the first one's checkout the solution's root.
solution=""
for key in rootFolder projectPath; do
    field "$key" || continue
    given="${value//\\//}"
    device_or_network "Rider's $key $given" "$given"
    if ! [ -d "$given" ] || ! ask_git "$given" || ! ours "${found[0]}" ||
        ! top=$(git -C "$given" rev-parse --show-toplevel 2>/dev/null); then
        refuse "Rider's $key $given isn't louis-agent's checkout or one of its worktrees"
    fi
    if [ -z "$solution" ]; then solution="$top"; fi
done

# Each file is judged on its own: where git places it, then the table.
for given in "${targets[@]}"; do
    whole "$given"
    nearest "$target"
    checkout=false
    rooted=false
    if [ -n "$folder" ] && ask_git "$folder"; then
        checkout=true
        if [ "${found[1]}" = true ]; then refuse "$target is inside git's own folder, which no agent writes"; fi
        rest="${target:${#folder}}"
        rel="${found[2]:-}${rest#/}"
        if ours "${found[0]}"; then
            plain "$rel"
            # A refusal names the path as it was given: as many of its last parts as the path from the root has, since
            # git on Windows gives that path in the case on disk.
            IFS=/ read -r -a parts <<<"$rel"
            IFS=/ read -r -a given_parts <<<"$target"
            printf -v rel '%s/' "${given_parts[@]: -${#parts[@]}}"
            rel="${rel%/}"
            case "$compared" in
                .git | .git/* | .claude/settings.local.json) refuse "$rel in louis-agent is no agent's to write" ;;
            esac
            owner_of 0 "$inside" "$compared"
            if [ -z "$owners" ]; then refuse "no row claims $rel in louis-agent"; fi
            if [[ " $owners " != *" $agent "* ]]; then whose "$owners"; refuse "$rel in louis-agent is the $named"; fi
            continue
        fi
    fi
    # Outside louis-agent: a path in another checkout read from that checkout's root, where its .git, a folder or the
    # file of a worktree or of a git folder kept apart, is git's own, and one in none read whole.
    if $checkout; then
        rooted=true
        plain "$rel"
        case "$compared" in
            .git | .git/*) refuse "$target is inside git's own folder, which no agent writes" ;;
        esac
    else
        plain "$target"
    fi
    owner_of "$inside" ${#agents[@]} "$compared"
    if [ -z "$owners" ]; then refuse "no row claims $target outside louis-agent's checkout"; fi
    if [[ " $owners " != *" $agent "* ]]; then whose "$owners"; refuse "$target is the $named"; fi
done
exit 0
