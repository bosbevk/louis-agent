#!/usr/bin/env bash
# Runs before every start of an agent through Claude Code's Agent tool (.claude/settings.json, PreToolUse), and acts
# only on a start of an agent it lists. The Agent tool's input names the agent in subagent_type, and every other start
# passes at its first check, untouched. The session's own starts carry no agent_type, so the list decides, not that.
# Claude Code resolves the agent's name without regard to case, so the guard does too.
# Copied from Nagwag's .claude/hooks/investigator-model-by-difficulty.sh at commit caadab6, with louis-agent's lists.
#
# The session picks a listed agent's model and effort, or passes neither, and this guard doesn't judge the pick. It
# holds two things:
#
# 1. A listed agent starts with no isolation or in a worktree, never elsewhere, such as remote: a cloud session runs
#    none of settings.json's hooks. Any other isolation is refused.
# 2. A start on Fable asks Louis, naming the agent, the model and the effort, and in auto mode that ask goes to his
#    prompt, not the classifier. A model that holds "fable" in any case is Fable, so the alias, a full name and a
#    provider's own name all ask. A start that passes no model runs on its agent's own file's: a pinned agent's names
#    Opus, and a judged one's names none, so it runs on the session's model, and asks when that is Fable. A model given
#    twice, as anything but a string, or in an escape could hide Fable, so it is refused as unreadable.
#
# Left alone: a session's input that names no model, which Claude Code before 2.1.345 hands over, and what a person
# sets the CLAUDE_CODE_SUBAGENT_MODEL settings to. The guard only refuses or asks; it never rewrites the start.
#
# Only the Agent tool's own fields count, and the session's model at the top of the input. A prompt can quote any
# field, so the input is walked as JSON and a start's field is read only one level inside tool_input. A listed agent's
# name is first matched as JSON writes it, so a prompt's own text, whose quotes arrive escaped, can't pose as it. A
# name spelt in an escape this doesn't read passes as another agent's, since Claude Code doesn't write one.
#
# Claude Code hands the call over as JSON on standard input, and blocks it only when the guard ends with code 2, or
# with any other failure under onFailure "block". So every path out of this script that isn't a clear pass or the ask
# ends with code 2. Its cases are in test-model-guard.sh beside it.

trap 'refuse "this check failed to run"' ERR
set -o pipefail
LC_ALL=C

# The agents this guard judges, in small letters: the ones whose own file names no model, and the reviewers, whose own
# file pins Opus.
judged_agents="investigator software-engineer technical-writer frontend-engineer ai-engineer product-manager systems-architect software-architect test-engineer web-designer"
pinned_agents="code-reviewer boundary-reviewer plan-reviewer"

# The agent being judged, in small letters, once its name is found.
agent=""

# Says whether the agent being judged is a pinned one.
pinned() { [[ " $pinned_agents " == *" $agent "* ]]; }

# Refuses the start, naming the agent, the guard's file and the reason.
refuse() {
    echo "Refused: the ${agent:-agent} starts only as this guard allows (.claude/hooks/model-guard.sh), and $1." >&2
    exit 2
}

unreadable() { refuse "this check can't read the start"; }

raw="$(cat)"

# The listed agents' names, each in any case of its letters, for one regular expression.
listed=""
for name in $judged_agents $pinned_agents; do
    pattern=""
    for ((i = 0; i < ${#name}; i++)); do
        c="${name:i:1}"
        if [[ "$c" == [a-z] ]]; then pattern+="[${c^^}$c]"; else pattern+="$c"; fi
    done
    listed+="${listed:+|}$pattern"
done

# Only a start of a listed agent is judged.
[[ "$raw" =~ \"subagent_type\"[[:space:]]*:[[:space:]]*\"($listed)\" ]] || exit 0
agent="${BASH_REMATCH[1],,}"

# What the walk finds: how many times the Agent tool's input gives each field, and the top of the input the session's
# model, each with the last value it gave, as JSON writes it. A value that isn't a string is of kind other.
stack=""
expect=value
key=""
top_key=""
inputs=0
sub_count=0 sub_kind="" sub=""
model_count=0 model_kind="" model=""
effort_count=0 effort_kind="" effort=""
isolation_count=0 isolation_kind="" isolation=""
session_count=0 session_kind="" session_model=""

# Records a value where the walk stands: the session's model at the top, and a field one level inside tool_input, which
# must be an object.
take() {
    local kind="$1" value="$2"
    if [ "$stack" = '{' ]; then
        case "$key" in
            tool_input) unreadable ;;
            model) session_count=$((session_count + 1)); session_kind="$kind"; session_model="$value" ;;
        esac
        return 0
    fi
    [ "$stack" = '{{' ] && [ "$top_key" = tool_input ] || return 0
    case "$key" in
        subagent_type) sub_count=$((sub_count + 1)); sub_kind="$kind"; sub="$value" ;;
        model) model_count=$((model_count + 1)); model_kind="$kind"; model="$value" ;;
        effort) effort_count=$((effort_count + 1)); effort_kind="$kind"; effort="$value" ;;
        isolation) isolation_count=$((isolation_count + 1)); isolation_kind="$kind"; isolation="$value" ;;
    esac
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
            if [ "$stack" = '{' ] && [ "$key" = tool_input ] && [ "$c" = '{' ]; then inputs=$((inputs + 1)); fi
            if [ "$stack" != '{' ] || [ "$key" != tool_input ]; then take other "$c"; fi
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
                    # A field of the Agent tool's spelt in an escape could hide a model, so it is refused.
                    if [ "$stack" = '{{' ] && [ "$top_key" = tool_input ] &&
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
[ -z "$stack" ] && [ "$expect" = comma_or_end ] && [ "$inputs" -eq 1 ] || unreadable
[ "$sub_count" -eq 1 ] && [ "$sub_kind" = name ] && [[ "$sub" =~ ^($listed)$ ]] || unreadable
agent="${sub,,}"

# Says what the start gave for its isolation: twice, something that isn't a name, or the name.
given_isolation() {
    if [ "$isolation_count" -gt 1 ]; then echo "the isolation twice"; return 0; fi
    if [ "$isolation_kind" != name ]; then echo "an isolation that isn't a name"; return 0; fi
    local value="${isolation//$bs/\\\\}"
    echo "isolation \"${value//$q/\\\"}\""
}

# Every listed agent starts only where the guards run, with no isolation or in a worktree, since a cloud session runs
# no hook; that comes before any pass or ask.
if [ "$isolation_count" -gt 0 ] &&
    ! { [ "$isolation_count" -eq 1 ] && [ "$isolation_kind" = name ] && [ "$isolation" = worktree ]; }; then
    refuse "this start gives $(given_isolation), and a start runs only where the guards run, with no isolation or in a worktree"
fi

# Says whether a field came once, as a string with no escape in it, so its text is what Claude Code reads.
plain() {
    [ "$1" -eq 1 ] && [ "$2" = name ] && [[ "$3" != *'\'* && "$3" != *"$bs"* && "$3" != *"$q"* ]]
}

# The model the start runs on: the one it passes, or the session's when it passes none and the agent's file names none.
[ "$model_count" -eq 0 ] || plain "$model_count" "$model_kind" "$model" || unreadable
if pinned && [ "$model_count" -eq 0 ]; then exit 0; fi
case "${model,,}" in
    '' | inherit)
        [ "$session_count" -eq 0 ] || plain "$session_count" "$session_kind" "$session_model" || unreadable
        runs_on="$session_model"
        on="this session's model, \\\"$runs_on\\\"," ;;
    *)
        runs_on="$model"
        on="model \\\"$runs_on\\\"" ;;
esac
[[ "${runs_on,,}" == *fable* ]] || exit 0

# A start on Fable asks Louis. The ask is JSON, so it shows only a name of plain characters, and says so of any other.
model_name='^[][A-Za-z0-9._:/@-]+$'
[[ "$runs_on" =~ $model_name ]] || on="a Fable model"
with="an effort this check can't show"
if [ "$effort_count" -eq 0 ]; then
    with="no effort"
elif plain "$effort_count" "$effort_kind" "$effort" && [[ "$effort" =~ ^[A-Za-z0-9_-]+$ ]]; then
    with="effort \\\"$effort\\\""
fi
printf '{"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"ask","permissionDecisionReason":"Start the %s on %s with %s? Fable runs only on Louis'"'"'s word (.claude/hooks/model-guard.sh)."}}' "$agent" "$on" "$with"
