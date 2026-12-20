#!/usr/bin/env bash
# Runs before every start of an agent through Claude Code's Agent tool (.claude/settings.json, PreToolUse), and acts
# only on a start of an agent it lists. The Agent tool's input names the agent in subagent_type, and every other start
# passes at its first check, untouched. The session's own starts carry no agent_type, so the list decides, not that.
# Claude Code resolves the agent's name without regard to case, so the guard does too.
# Copied from Nagwag's .claude/hooks/investigator-model-by-difficulty.sh at commit caadab6, with louis-agent's lists.
#
# A judged agent (the investigator, the builders, the read-only owners) starts on exactly one of two pairs: model
# "opus" with effort "high", or model "sonnet" with effort "medium". A start that passes neither would run on whatever
# the session runs on, so it is refused, as is every other model, alias or full name, every other effort, a model
# without its effort and an effort without a model. Haiku is refused. A start on model "fable" asks Louis, naming the
# agent and the effort, and in auto mode that ask goes to his prompt, not the classifier.
#
# A pinned agent (the code, boundary and plan reviewers) has Opus 5.5 at high in its own file, and a passed model or
# effort beats the file's. So it starts only with neither passed; any model or effort, Fable included, is refused.
# Every listed agent starts with no isolation or in a worktree, never elsewhere, such as remote: a cloud session runs
# none of settings.json's hooks. The guard only refuses or asks; it never rewrites the start.
#
# Only the Agent tool's own fields count. Claude Code also hands over the session's effort, at the top of its input as
# an object, and a prompt can quote any pair, so the input is walked as JSON and a field is read only one level inside
# tool_input. A listed agent's name is first matched as JSON writes it, so a prompt's own text, whose quotes arrive
# escaped, can't pose as it. A name spelt in an escape this doesn't read passes as another agent's, since Claude Code
# doesn't write one.
#
# Claude Code hands the call over as JSON on standard input, and blocks it only when the guard ends with code 2, or
# with any other failure under onFailure "block". So every path out of this script that isn't a clear pass or the ask
# ends with code 2. Its cases are in test-model-guard.sh beside it.

trap 'refuse "this check failed to run"' ERR
set -o pipefail
LC_ALL=C

# The agents this guard judges, one list each, in small letters.
judged_agents="investigator software-engineer technical-writer frontend-engineer ai-engineer product-manager systems-architect software-architect test-engineer web-designer"
pinned_agents="code-reviewer boundary-reviewer plan-reviewer"

# The agent being judged, in small letters, once its name is found.
agent=""

# Says whether the agent being judged is a pinned one.
pinned() { [[ " $pinned_agents " == *" $agent "* ]]; }

# Refuses the start, naming the agent, the guard's file and the rule that agent starts under.
refuse() {
    local rule advice
    if [ -z "$agent" ]; then
        rule="starts only as this guard allows (.claude/hooks/model-guard.sh)"
    elif pinned; then
        rule="starts only with no model and no effort passed (.claude/hooks/model-guard.sh)"
        advice=" Its own file pins Opus 5.5 at high, so give it neither, Fable included."
    else
        rule="starts on one of two pairs only (.claude/hooks/model-guard.sh)"
        advice=" Give it model \"opus\" with effort \"high\", or model \"sonnet\" with effort \"medium\"; model \"fable\" asks Louis first."
    fi
    echo "Refused: the ${agent:-agent} $rule, and $1.$advice" >&2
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

# What the walk finds: how many times the Agent tool's input gives each field, and the last value it gave, as JSON
# writes it. A value that isn't a string is of kind other.
stack=""
expect=value
key=""
top_key=""
inputs=0
sub_count=0 sub_kind="" sub=""
model_count=0 model_kind="" model=""
effort_count=0 effort_kind="" effort=""
isolation_count=0 isolation_kind="" isolation=""

# Records a value where the walk stands. Only a field one level inside tool_input counts, and tool_input must be an
# object.
take() {
    local kind="$1" value="$2"
    if [ "$stack" = '{' ] && [ "$key" = tool_input ]; then unreadable; fi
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

# Says whether the start gives exactly this model and this effort, each once and as a name.
gives() {
    [ "$model_count" -eq 1 ] && [ "$model_kind" = name ] && [ "$model" = "$1" ] &&
        [ "$effort_count" -eq 1 ] && [ "$effort_kind" = name ] && [ "$effort" = "$2" ]
}

# Says what the start gave for one field: none, twice, something that isn't a name, or the name.
given() {
    local field="$1" count="$2" kind="$3" value="$4" article="$5"
    if [ "$count" -eq 0 ]; then echo "no $field"; return 0; fi
    if [ "$count" -gt 1 ]; then echo "the $field twice"; return 0; fi
    if [ "$kind" != name ]; then echo "$article $field that isn't a name"; return 0; fi
    value="${value//$bs/\\\\}"
    echo "$field \"${value//$q/\\\"}\""
}

# Every listed agent starts only where the guards run, with no isolation or in a worktree, since a cloud session runs
# no hook; that comes before any pass or ask.
if [ "$isolation_count" -gt 0 ] &&
    ! { [ "$isolation_count" -eq 1 ] && [ "$isolation_kind" = name ] && [ "$isolation" = worktree ]; }; then
    refuse "this start gives $(given isolation "$isolation_count" "$isolation_kind" "$isolation" an), and a start runs only where the guards run, with no isolation or in a worktree"
fi

# A pinned agent passes with neither field; a judged one on either pair.
if pinned && [ "$model_count" -eq 0 ] && [ "$effort_count" -eq 0 ]; then exit 0; fi
if ! pinned && { gives opus high || gives sonnet medium; }; then exit 0; fi

# A judged agent on Fable asks Louis, with no effort or one in plain small letters, which the ask can show as it is.
if ! pinned && [ "$model_count" -eq 1 ] && [ "$model_kind" = name ] && [ "$model" = fable ] &&
    { [ "$effort_count" -eq 0 ] || { [ "$effort_count" -eq 1 ] && [ "$effort_kind" = name ] && [[ "$effort" =~ ^[a-z]+$ ]]; }; }; then
    if [ "$effort_count" -eq 0 ]; then shown="no effort"; else shown="effort \\\"$effort\\\""; fi
    printf '{"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"ask","permissionDecisionReason":"Start the %s on model \\"fable\\" with %s? Fable runs only on Louis'"'"'s word (.claude/hooks/model-guard.sh)."}}' "$agent" "$shown"
    exit 0
fi

refuse "this start gives $(given model "$model_count" "$model_kind" "$model" a) and $(given effort "$effort_count" "$effort_kind" "$effort" an)"
