#!/usr/bin/env bash
# Runs before every tool call in every session (.claude/settings.json, PreToolUse, matcher *), and acts only on a call
# made inside the code, boundary or plan reviewer. Such a call names its agent in agent_type at the top of its input;
# the main session's calls carry no agent_type, and every other agent's names another, so they pass at the first check.
#
# A reviewer's own file pins Opus 5.5 at effort high, and the model guard refuses a start that passes another pair,
# but the CLAUDE_CODE_EFFORT_LEVEL setting outranks both and is seen only inside the run. On a model with effort,
# Claude Code hands each call the level it runs at, as an object at the top of the input, effort.level. So a reviewer's
# call is refused unless that level is "high", and a call that gives no level, or one this guard can't read, is refused.
#
# Its matcher reaches every call the session makes, and bash stops on a line it can't parse only when it gets there,
# with code 2, which blocks the call. So the first check comes before anything else, with bash's own built-ins alone,
# and a mistake further down can't block anyone this guard doesn't judge.
#
# Only the top level counts: a tool's own input can hold an effort or an agent_type, and a string's quotes arrive
# escaped, so the input is walked as JSON. The walk slows down as the square of the call's size, so a reviewer's call
# over about 750 KB runs past the 10-second timeout and is refused with Claude Code's timeout rather than this guard's
# words; a reviewer holds no Write or Edit, so nothing it sends comes near that. Claude Code resolves an agent's name
# without regard to case, so this does too. It blocks a call when it ends with code 2, or with any other failure under
# onFailure "block", so every path out of this script that isn't a clear pass ends with code 2. Its cases are in
# test-reviewer-effort-guard.sh beside it.

# The reviewers this guard judges.
reviewers="code-reviewer|boundary-reviewer|plan-reviewer"

# The first check: every call but a reviewer's passes here, untouched. The input can be a Write of megabytes, and read
# takes a pipe in chunks only when told how much to read, so it reads up to bash's largest count; the session's calls,
# which carry no agent_type, stop at the glob, and only an agent's reach the regex, which costs more.
IFS= read -r -N 2147483647 raw
[[ "$raw" == *\"agent_type\"* ]] || exit 0
shopt -s nocasematch
[[ "$raw" =~ \"agent_type\"[[:space:]]*:[[:space:]]*\"($reviewers)\" ]] || exit 0
shopt -u nocasematch

# The reviewer being judged, in small letters.
agent="${BASH_REMATCH[1],,}"

# Refuses the call, naming the reviewer, the guard's file and the reason.
refuse() {
    echo "Refused: the $agent runs only at effort \"high\" (.claude/hooks/reviewer-effort-guard.sh), and $1. Its own file pins Opus 5.5 at high, so start it with no model or effort passed and without CLAUDE_CODE_EFFORT_LEVEL set." >&2
    exit 2
}

unreadable() { refuse "this check can't read the call"; }

trap 'refuse "this check failed to run"' ERR
set -o pipefail
LC_ALL=C

# What the walk finds at the top of the call: how many times it gives agent_type and effort, and the level inside
# effort, each with the last value it gave as JSON writes it. A value that isn't a string is of kind other, or object.
stack=""
expect=value
key=""
top_key=""
type_count=0 type_kind="" type=""
effort_count=0 effort_kind=""
level_count=0 level_kind="" level=""

# Records a value where the walk stands: agent_type and effort at the top, and level one level inside effort.
take() {
    local kind="$1" value="$2"
    if [ "$stack" = '{' ]; then
        case "$key" in
            agent_type) type_count=$((type_count + 1)); type_kind="$kind"; type="$value" ;;
            effort) effort_count=$((effort_count + 1)); effort_kind="$kind" ;;
        esac
        return 0
    fi
    [ "$stack" = '{{' ] && [ "$top_key" = effort ] && [ "$key" = level ] || return 0
    level_count=$((level_count + 1)); level_kind="$kind"; level="$value"
}

# Inside a JSON string a quote or a backslash is always escaped, \" or \\, read in pairs from the left. Each pair is
# set aside as a byte JSON never carries raw, so every quote left in the input opens or closes a string. An input that
# already holds such a byte isn't JSON, and is refused.
bs=$'\x01'
q=$'\x02'
[[ "$raw" != *"$bs"* && "$raw" != *"$q"* ]] || unreadable
rest="${raw//\\\\/$bs}"
rest="${rest//\\\"/$q}"

# Walks the JSON a token at a time. A string is read whole, to its closing quote, so nothing inside it is read as a
# key; anything that isn't JSON's own shape is refused.
while [ -n "$rest" ]; do
    c="${rest:0:1}"
    case "$c" in
        ' ' | $'\t' | $'\n' | $'\r') rest="${rest:1}" ;;
        '{' | '[')
            case "$expect" in value | value_or_end) ;; *) unreadable ;; esac
            [ -n "$stack" ] || [ "$c" = '{' ] || unreadable
            if [ "$stack" = '{' ]; then top_key="$key"; fi
            if [ "$c" = '{' ]; then take object "$c"; else take other "$c"; fi
            stack+="$c"
            if [ "$c" = '{' ]; then expect=key_or_end; else expect=value_or_end; fi
            rest="${rest:1}" ;;
        '}' | ']')
            case "$c${stack: -1}$expect" in
                '}{key_or_end' | '}{comma_or_end' | '][value_or_end' | '][comma_or_end') ;;
                *) unreadable ;;
            esac
            stack="${stack%?}"
            expect=comma_or_end
            rest="${rest:1}" ;;
        ',')
            [ "$expect" = comma_or_end ] && [ -n "$stack" ] || unreadable
            if [ "${stack: -1}" = '{' ]; then expect=key; else expect=value; fi
            rest="${rest:1}" ;;
        ':')
            [ "$expect" = colon ] || unreadable
            expect=value
            rest="${rest:1}" ;;
        '"')
            s="${rest:1}"
            [[ "$s" == *'"'* ]] || unreadable
            body="${s%%\"*}"
            rest="${s:${#body}+1}"
            case "$expect" in
                key | key_or_end)
                    # A key at the top or inside effort spelt in an escape could hide the level, so it is refused.
                    if { [ "$stack" = '{' ] || { [ "$stack" = '{{' ] && [ "$top_key" = effort ]; }; } &&
                        [[ "$body" == *'\'* || "$body" == *"$bs"* || "$body" == *"$q"* ]]; then
                        unreadable
                    fi
                    key="$body"
                    expect=colon ;;
                value | value_or_end)
                    take name "$body"
                    expect=comma_or_end ;;
                *) unreadable ;;
            esac ;;
        *)
            # true, false, null or a number.
            lit="${rest%%[!A-Za-z0-9.+-]*}"
            [[ "$lit" =~ ^(true|false|null|-?[0-9]+(\.[0-9]+)?([eE][+-]?[0-9]+)?)$ ]] || unreadable
            case "$expect" in value | value_or_end) ;; *) unreadable ;; esac
            take other "$lit"
            expect=comma_or_end
            rest="${rest:${#lit}}" ;;
    esac
done
[ -z "$stack" ] && [ "$expect" = comma_or_end ] || unreadable

# A reviewer's name found only inside the tool's input isn't the call's agent, so the call passes.
[ "$type_count" -le 1 ] || unreadable
[ "$type_count" -eq 1 ] || exit 0
[ "$type_kind" = name ] || unreadable
[[ "${type,,}" =~ ^($reviewers)$ ]] || exit 0
agent="${type,,}"

# The reviewer's call runs only at effort high, given once as a name inside one effort.
[ "$effort_count" -gt 0 ] || refuse "this call gives no effort"
[ "$effort_count" -eq 1 ] && [ "$effort_kind" = object ] && [ "$level_count" -eq 1 ] && [ "$level_kind" = name ] ||
    refuse "this call's effort isn't one level"
[ "$level" != high ] || exit 0
level="${level//$bs/\\\\}"
refuse "this call runs at effort \"${level//$q/\\\"}\""
