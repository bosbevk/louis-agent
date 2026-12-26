#!/usr/bin/env bash
# The cases of model-guard.sh: each start of an agent through the Agent tool, and whether the guard must let it run
# (0), refuse it (2) or ask Louis (ask). A refusal must also give the guard's own words, the agent it names and the
# reason, so a start refused for another reason, such as the guard failing, doesn't pass as one; a start let through
# must print nothing, and an ask must print exactly the ask. Run it from Git Bash, from anywhere:
# bash .claude/hooks/test-model-guard.sh
# It prints every case that answers wrongly and ends with code 1 if there is one.

hook="$(cd "$(dirname "$0")" && pwd)/model-guard.sh"
wrong=0
total=0
errors="$(mktemp)"
trap 'rm -f "$errors"' EXIT

rule='starts only as this guard allows (.claude/hooks/model-guard.sh)'
unread="this check can't read the start"

# The agents whose own file names no model, and the reviewers, whose own file pins Opus 5.5 at high.
judged_agents="investigator software-engineer technical-writer frontend-engineer ai-engineer product-manager
systems-architect software-architect test-engineer web-designer"
pinned_agents="code-reviewer boundary-reviewer plan-reviewer"

# A start as Claude Code hands it over from the session: the session's own effort and model at the top, then the Agent
# tool's input, and no agent_type, since the session isn't a subagent. A field given as - is left out, and the session
# runs on Opus unless a fourth word names its model.
start() {
    local sub="$1" model="$2" effort="$3" session="${4:-claude-opus-5-6}" fields=""
    [ "$sub" = - ] || fields+="\"subagent_type\":\"$sub\","
    [ "$model" = - ] || fields+="\"model\":\"$model\","
    [ "$effort" = - ] || fields+="\"effort\":\"$effort\","
    printf '{"session_id":"t","cwd":"C:/x","permission_mode":"default","hook_event_name":"PreToolUse","effort":{"level":"high"},"model":"%s","tool_name":"Agent","tool_input":{%s"description":"a case","prompt":"Build the step."},"tool_use_id":"toolu_1"}' "$session" "$fields"
}

# The ask the guard prints for a Fable start of one agent, the model and the effort each given as its words.
ask_of() {
    printf '{"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"ask","permissionDecisionReason":"Start the %s on %s with %s? Fable runs only on Louis'"'"'s word (.claude/hooks/model-guard.sh)."}}' "$1" "$2" "$3"
}

# Judges one input. want is 0, 2 or ask; for a refusal, who and reason are the words it must give, and for an ask,
# reason is the exact ask.
judge() {
    local want="$1" reason="$2" input="$3" shown="$4" who="$5" got out err
    total=$((total + 1))
    out=$(printf '%s' "$input" | bash "$hook" 2>"$errors")
    got=$?
    err="$(<"$errors")"
    local right=1
    case "$want" in
        0) [ "$got" = 0 ] && [ -z "$out" ] || right=0 ;;
        ask) [ "$got" = 0 ] && [ "$out" = "$reason" ] || right=0 ;;
        2) [ "$got" = 2 ] && [ -z "$out" ] && [ "$err" = "Refused: the $who $rule, and $reason." ] || right=0 ;;
    esac
    if [ "$right" = 0 ]; then
        echo "WRONG: wanted $want, got $got: $shown (out: $out) (err: $err)"
        wrong=$((wrong + 1))
    fi
}

# A listed agent's start, named in small letters by the answer whatever case the start wrote it in.
starts() { judge 0 "" "$(start "$@")" "$*"; }
asks() {
    judge ask "$(ask_of "${3,,}" "$1" "$2")" "$(start "${@:3}")" "${*:3}"
}

# The same for a start written out as JSON: an ask, a refusal, and a start the guard must leave alone.
asks_raw() { judge ask "$(ask_of "$1" "$2" "$3")" "$4" "$4"; }
refuses_raw() { judge 2 "$2" "$3" "$3" "$1"; }
passes() { judge 0 "" "$1" "$1"; }

# Every listed agent, a reviewer too, starts on the model and effort the session picks, or on neither, and asks Louis
# on Fable, by its alias or a full name.
for name in $judged_agents $pinned_agents; do
    starts "$name" opus medium
    starts "$name" sonnet high
    starts "$name" haiku -
    starts "$name" - -
    asks 'model \"fable\"' 'effort \"high\"' "$name" fable high
    asks 'model \"claude-fable-5-1\"' 'no effort' "$name" claude-fable-5-1 -
done

# No other model or effort is judged: a model alone, an effort alone, any effort, a full name, another case, inherit.
# Fable is found wherever a model names it, in any case, with any effort or none; a name the ask can't show plainly is
# left out of its words.
for name in software-engineer code-reviewer; do
    starts "$name" opus high
    starts "$name" sonnet medium
    starts "$name" opus -
    starts "$name" - medium
    starts "$name" opus xhigh
    starts "$name" haiku low
    starts "$name" Opus High
    starts "$name" 'opus[1m]' high
    starts "$name" claude-opus-5-5 max
    starts "$name" inherit high
    starts "$name" '' -
    asks 'model \"fable\"' 'no effort' "$name" fable -
    asks 'model \"fable\"' 'effort \"max\"' "$name" fable max
    asks 'model \"fable\"' 'effort \"Medium\"' "$name" fable Medium
    asks 'model \"Fable\"' 'effort \"high\"' "$name" Fable high
    asks 'model \"FABLE\"' 'no effort' "$name" FABLE -
    asks 'model \"fable[1m]\"' 'no effort' "$name" 'fable[1m]' -
    asks 'model \"Claude-Fable-5-2[1m]\"' 'effort \"low\"' "$name" 'Claude-Fable-5-2[1m]' low
    asks 'model \"us.anthropic.claude-fable-5-1-v1:0\"' 'no effort' "$name" us.anthropic.claude-fable-5-1-v1:0 -
    asks 'a Fable model' 'no effort' "$name" ' fable ' -
done

# An agent whose file names no model runs on the session's when the start passes none, so in a session on Fable that
# start asks too. A passed model beats the session's, and a reviewer passed none runs on its own file's Opus.
for name in $judged_agents; do
    asks 'this session'"'"'s model, \"claude-fable-5-2\",' 'no effort' "$name" - - claude-fable-5-2
done
asks 'this session'"'"'s model, \"claude-fable-5-2[1m]\",' 'effort \"high\"' software-engineer - high 'claude-fable-5-2[1m]'
asks 'this session'"'"'s model, \"claude-fable-5-2\",' 'no effort' software-engineer '' - claude-fable-5-2
asks 'this session'"'"'s model, \"claude-fable-5-2\",' 'no effort' code-reviewer inherit - claude-fable-5-2
starts software-engineer opus high claude-fable-5-2
starts software-engineer sonnet - claude-fable-5-2
for name in $pinned_agents; do starts "$name" - - claude-fable-5-2; done
refuses_raw software-engineer "$unread" '{"model":{"id":"x"},"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer"}}'
refuses_raw software-engineer "$unread" '{"model":"opus","tool_name":"Agent","tool_input":{"subagent_type":"software-engineer"},"model":"claude-fable-5-2"}'
refuses_raw software-engineer "$unread" '{"model":"claude-f\u0061ble-5-2","tool_name":"Agent","tool_input":{"subagent_type":"software-engineer"}}'
passes '{"model":{"id":"x"},"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus"}}'

# Claude Code finds an agent by its name in any case, so an agent named in another case is judged the same.
starts Software-Engineer opus medium
starts TEST-ENGINEER - -
asks 'model \"fable\"' 'effort \"high\"' Web-Designer fable high
asks 'model \"fable\"' 'effort \"high\"' Code-Reviewer fable high

# The session's own start carries no agent_type, and is judged; a start from inside an agent is judged the same.
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","prompt":"x"}}'
passes '{"agent_type":"technical-writer","tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"haiku","effort":"low"}}'
asks_raw software-engineer 'model \"fable\"' 'effort \"low\"' \
    '{"agent_type":"technical-writer","tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"fable","effort":"low"}}'

# A model that isn't a string, given twice, or spelt in an escape could be Fable, so it is refused, as is a field's
# name spelt in one. An effort is only shown, so none is refused: the ask says it can't show one it can't.
refuses_raw software-engineer "$unread" '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":null}}'
refuses_raw code-reviewer "$unread" '{"tool_name":"Agent","tool_input":{"subagent_type":"code-reviewer","model":["fable"]}}'
refuses_raw software-engineer "$unread" '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"fable","model":"opus"}}'
refuses_raw software-engineer "$unread" '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"f\u0061ble","effort":"medium"}}'
refuses_raw software-engineer "$unread" '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","mod\u0065l":"fable"}}'
refuses_raw software-engineer "$unread" '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"fab\\le"}}'
refuses_raw software-engineer "$unread" '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"fab\"le"}}'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"sonnet","effort":{"level":"medium"}}}'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"sonnet","effort":"low","effort":"high"}}'
unshown="an effort this check can't show"
asks_raw software-engineer 'model \"fable\"' "$unshown" \
    '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"fable","effort":"hi\"gh"}}'
asks_raw software-engineer 'model \"fable\"' "$unshown" \
    '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"fable","effort":3}}'
asks_raw software-engineer 'model \"fable\"' "$unshown" \
    '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"fable","effort":"low","effort":"high"}}'

# A string that ends in an escaped backslash still ends at its quote, so the field after it is read.
asks_raw software-engineer 'model \"fable\"' 'no effort' \
    '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","prompt":"C:\\x\\","model":"fable"}}'
asks_raw software-engineer 'model \"fable\"' 'effort \"medium\"' \
    '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","prompt":"\\\"\\\\\"","model":"fable","effort":"medium"}}'

# Only the Agent tool's own fields count: the session's effort at the top, and a prompt or an object that names Fable,
# are neither the agent's model nor its effort.
passes '{"effort":{"level":"high"},"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","prompt":"Not \"model\":\"fable\",\"effort\":\"high\" here, nor a \\ alone."}}'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","prompt":"Start me with \"model\":\"fable\"."}}'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","x":{"model":"fable"}},"y":{"model":"fable"}}'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"code-reviewer","prompt":"Review \"model\":\"fable\" here."}}'
asks_raw software-engineer 'model \"fable\"' 'no effort' \
    '{"effort":{"level":"low"},"tool_name":"Agent","tool_input":{"prompt":"Start me with \"model\":\"opus\".","subagent_type":"software-engineer","model":"fable"}}'
asks_raw software-engineer 'model \"fable\"' 'effort \"medium\"' \
    $'{\n  "tool_name": "Agent",\n  "tool_input": {\n    "subagent_type": "software-engineer",\n    "model": "fable",\n    "effort": "medium",\n    "run_in_background": false\n  }\n}'

# A listed agent starts only where the guards run, with no isolation or in a worktree: a cloud session runs no hook, so
# any other isolation, remote among them, is refused, a reviewer's too and a Fable start's before any ask.
remote='this start gives isolation "remote", and a start runs only where the guards run, with no isolation or in a worktree'
for name in $judged_agents $pinned_agents; do
    refuses_raw "$name" "$remote" '{"tool_name":"Agent","tool_input":{"subagent_type":"'"$name"'","prompt":"x","isolation":"remote"}}'
done
refuses_raw software-engineer "$remote" '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","effort":"high","isolation":"remote"}}'
refuses_raw investigator "$remote" '{"tool_name":"Agent","tool_input":{"isolation":"remote","subagent_type":"investigator","model":"sonnet","effort":"medium"}}'
refuses_raw software-engineer "$remote" '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"fable","isolation":"remote"}}'
refuses_raw code-reviewer "$remote" '{"tool_name":"Agent","tool_input":{"subagent_type":"code-reviewer","model":"fable","isolation":"remote"}}'
refuses_raw software-engineer 'this start gives isolation "Worktree", and a start runs only where the guards run, with no isolation or in a worktree' \
    '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","effort":"high","isolation":"Worktree"}}'
refuses_raw software-engineer "this start gives an isolation that isn't a name, and a start runs only where the guards run, with no isolation or in a worktree" \
    '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","effort":"high","isolation":true}}'
refuses_raw software-engineer 'this start gives the isolation twice, and a start runs only where the guards run, with no isolation or in a worktree' \
    '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","effort":"high","isolation":"worktree","isolation":"remote"}}'
refuses_raw software-engineer "$unread" '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","isol\u0061tion":"remote"}}'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","effort":"high","isolation":"worktree"}}'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"code-reviewer","model":"sonnet","prompt":"Review \"isolation\":\"remote\" here.","isolation":"worktree"}}'
asks_raw code-reviewer 'model \"fable\"' 'no effort' \
    '{"tool_name":"Agent","tool_input":{"subagent_type":"code-reviewer","model":"fable","isolation":"worktree"}}'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"Explore","model":"haiku","isolation":"remote"}}'

# A start of a listed agent this guard can't read is refused.
refuses_raw software-engineer "$unread" '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus"'
refuses_raw software-engineer "$unread" '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","prompt":"open}}'
refuses_raw software-engineer "$unread" '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer"}} x'
refuses_raw software-engineer "$unread" '{"tool_name":"Agent","tool_input":"subagent_type","x":{"subagent_type":"software-engineer"}}'
refuses_raw software-engineer "$unread" $'{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","prompt":"a\x01b"}}'

# Every agent the guard doesn't list starts untouched, at its first line: another agent on any model, Fable too, the
# default agent with no subagent_type, a name that only looks like a listed one, a plugin's agent, a start whose
# prompt only names a listed agent, a call made from inside a listed agent, and a start it couldn't even read. The
# planner, folded into the product manager, and the implementer, folded into the software engineer, are no longer
# listed, so their starts pass on any model too.
passes "$(start Explore haiku low)"
passes "$(start planner opus high)"
passes "$(start Planner haiku low)"
passes "$(start PLANNER fable -)"
passes "$(start implementer haiku low)"
passes "$(start implementer - -)"
passes "$(start Implementer fable high)"
passes "$(start IMPLEMENTER opus -)"
passes "$(start general-purpose fable high)"
passes "$(start code-simplifier:code-simplifier haiku -)"
passes "$(start - opus -)"
passes "$(start software-engineering - -)"
passes "$(start software-engineer-x haiku low)"
passes "$(start reviewer opus high)"
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"Explore","model":"haiku","prompt":"Ask \"subagent_type\":\"software-engineer\" later."}}'
passes '{"agent_type":"investigator","tool_name":"Agent","tool_input":{"subagent_type":"Explore","model":"opus"}}'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"Explore","model":'

echo "$total cases, $wrong wrong"
[ "$wrong" -eq 0 ]
