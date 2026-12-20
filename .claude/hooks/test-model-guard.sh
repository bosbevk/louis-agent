#!/usr/bin/env bash
# The cases of model-guard.sh: each start of an agent through the Agent tool, and whether the guard must let it run
# (0), refuse it (2) or ask Louis (ask). A refusal must also give the guard's own words, the agent it names, the rule
# that agent starts under and the reason it names, so a start refused for another reason, such as the guard failing,
# doesn't pass as one; a start let through must print nothing, and an ask must print exactly the ask. Run it from Git
# Bash, from anywhere:
# bash .claude/hooks/test-model-guard.sh
# It prints every case that answers wrongly and ends with code 1 if there is one.

hook="$(cd "$(dirname "$0")" && pwd)/model-guard.sh"
wrong=0
total=0
errors="$(mktemp)"
trap 'rm -f "$errors"' EXIT

judged_rule='starts on one of two pairs only (.claude/hooks/model-guard.sh)'
judged_advice='Give it model "opus" with effort "high", or model "sonnet" with effort "medium"; model "fable" asks Louis first.'
pinned_rule='starts only with no model and no effort passed (.claude/hooks/model-guard.sh)'
pinned_advice='Its own file pins Opus 5.5 at high, so give it neither, Fable included.'

# The agents the guard judges by the two pairs, and the ones whose own file pins Opus 5.5 at high.
judged_agents="investigator software-engineer technical-writer frontend-engineer ai-engineer product-manager
systems-architect software-architect test-engineer web-designer"
pinned_agents="code-reviewer boundary-reviewer plan-reviewer"

# A start as Claude Code hands it over from the session: the session's own effort at the top, then the Agent tool's
# input, and no agent_type, since the session isn't a subagent. A field given as - is left out.
start() {
    local sub="$1" model="$2" effort="$3" fields=""
    [ "$sub" = - ] || fields+="\"subagent_type\":\"$sub\","
    [ "$model" = - ] || fields+="\"model\":\"$model\","
    [ "$effort" = - ] || fields+="\"effort\":\"$effort\","
    printf '{"session_id":"t","cwd":"C:/x","permission_mode":"default","hook_event_name":"PreToolUse","effort":{"level":"high"},"tool_name":"Agent","tool_input":{%s"description":"a case","prompt":"Build the step."},"tool_use_id":"toolu_1"}' "$fields"
}

# The ask the guard prints for a Fable start of one agent, the effort given as its words.
ask_of() {
    printf '{"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"ask","permissionDecisionReason":"Start the %s on model \\"fable\\" with %s? Fable runs only on Louis'"'"'s word (.claude/hooks/model-guard.sh)."}}' "$1" "$2"
}

# Judges one input. want is 0, 2 or ask; for a refusal, who, rule, advice and reason are the words it must give, and
# for an ask, reason is the exact ask.
judge() {
    local want="$1" reason="$2" input="$3" shown="$4" who="$5" rule="$6" advice="$7" got out err
    total=$((total + 1))
    out=$(printf '%s' "$input" | bash "$hook" 2>"$errors")
    got=$?
    err="$(<"$errors")"
    local right=1
    case "$want" in
        0) [ "$got" = 0 ] && [ -z "$out" ] || right=0 ;;
        ask) [ "$got" = 0 ] && [ "$out" = "$reason" ] || right=0 ;;
        2) [ "$got" = 2 ] && [[ "$err" == *"Refused: the $who $rule, and $reason. $advice"* ]] || right=0 ;;
    esac
    if [ "$right" = 0 ]; then
        echo "WRONG: wanted $want, got $got: $shown (out: $out) (err: $err)"
        wrong=$((wrong + 1))
    fi
}

# A judged agent's start, named in small letters by the refusal whatever case the start wrote it in; an ask's reason
# is the effort's words.
expect() {
    local want="$1" reason="${5:-}"
    [ "$want" = ask ] && reason="$(ask_of "${2,,}" "$reason")"
    judge "$want" "$reason" "$(start "$2" "$3" "$4")" "subagent $2, model $3, effort $4" "${2,,}" "$judged_rule" \
        "$judged_advice"
}
expect_raw() { judge "$1" "${4:-}" "$3" "$3" "$2" "$judged_rule" "$judged_advice"; }

# A pinned agent's start, the same way.
pinned() {
    judge "$1" "${5:-}" "$(start "$2" "$3" "$4")" "subagent $2, model $3, effort $4" "${2,,}" "$pinned_rule" \
        "$pinned_advice"
}

# A start the guard must leave alone, printing nothing.
passes() { judge 0 "" "$1" "$1"; }

# Every judged agent starts on Opus at high or Sonnet at medium, is refused with neither, since it would run on the
# session's own model, is refused on Haiku, and asks Louis on Fable, naming the effort.
for name in $judged_agents; do
    expect 0 "$name" opus high
    expect 0 "$name" sonnet medium
    expect 2 "$name" - - 'this start gives no model and no effort'
    expect 2 "$name" haiku medium 'this start gives model "haiku" and effort "medium"'
    expect ask "$name" fable high 'effort \"high\"'
done

# What a judged agent must refuse: a model without its effort, an effort without a model, the pairs crossed, Haiku in
# every form, a full model name, another case of a model or effort, and inherit. Fable asks at any effort or none.
for name in investigator software-engineer; do
    expect 2 "$name" opus - 'this start gives model "opus" and no effort'
    expect 2 "$name" sonnet - 'this start gives model "sonnet" and no effort'
    expect 2 "$name" - high 'this start gives no model and effort "high"'
    expect 2 "$name" - medium 'this start gives no model and effort "medium"'
    expect 2 "$name" opus medium 'this start gives model "opus" and effort "medium"'
    expect 2 "$name" sonnet high 'this start gives model "sonnet" and effort "high"'
    expect 2 "$name" opus xhigh 'this start gives model "opus" and effort "xhigh"'
    expect 2 "$name" sonnet low 'this start gives model "sonnet" and effort "low"'
    expect 2 "$name" haiku - 'this start gives model "haiku" and no effort'
    expect 2 "$name" haiku low 'this start gives model "haiku" and effort "low"'
    expect 2 "$name" Opus high 'this start gives model "Opus" and effort "high"'
    expect 2 "$name" opus High 'this start gives model "opus" and effort "High"'
    expect 2 "$name" claude-opus-5-5 high 'this start gives model "claude-opus-5-5" and effort "high"'
    expect 2 "$name" claude-sonnet-4-6 medium 'this start gives model "claude-sonnet-4-6" and effort "medium"'
    expect 2 "$name" inherit high 'this start gives model "inherit" and effort "high"'
    expect 2 "$name" '' - 'this start gives model "" and no effort'
    expect 2 "$name" Fable high 'this start gives model "Fable" and effort "high"'
    expect 2 "$name" fable Medium 'this start gives model "fable" and effort "Medium"'
    expect ask "$name" fable - 'no effort'
    expect ask "$name" fable low 'effort \"low\"'
    expect ask "$name" fable max 'effort \"max\"'
done

# A reviewer starts only with neither model nor effort passed, so its own file's Opus 5.5 at high holds: any model or
# effort passed is refused, Fable and the judged agents' pairs included.
for name in $pinned_agents; do
    pinned 0 "$name" - -
    pinned 2 "$name" opus high 'this start gives model "opus" and effort "high"'
    pinned 2 "$name" sonnet medium 'this start gives model "sonnet" and effort "medium"'
    pinned 2 "$name" fable - 'this start gives model "fable" and no effort'
    pinned 2 "$name" fable high 'this start gives model "fable" and effort "high"'
    pinned 2 "$name" haiku low 'this start gives model "haiku" and effort "low"'
    pinned 2 "$name" - high 'this start gives no model and effort "high"'
    pinned 2 "$name" opus - 'this start gives model "opus" and no effort'
done

# Claude Code finds an agent by its name in any case, so an agent named in another case is judged the same.
expect 0 Software-Engineer opus high
expect 0 INVESTIGATOR sonnet medium
expect 2 TEST-ENGINEER - - 'this start gives no model and no effort'
expect ask Web-Designer fable high 'effort \"high\"'
pinned 0 Code-Reviewer - -

# The session's own start carries no agent_type, and is judged; a start from inside an agent is judged the same.
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","prompt":"x"}}' \
    'this start gives no model and no effort'
expect_raw 2 software-engineer '{"agent_type":"technical-writer","tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"haiku","effort":"low"}}' \
    'this start gives model "haiku" and effort "low"'
passes '{"agent_type":"technical-writer","tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","effort":"high"}}'

# A model or effort that isn't a plain name, given twice, or spelt in an escape, is refused; so is a Fable start whose
# effort the ask can't show plainly.
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":null}}' \
    'this start gives a model that isn'"'"'t a name and no effort'
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"sonnet","effort":{"level":"medium"}}}' \
    'this start gives model "sonnet" and an effort that isn'"'"'t a name'
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"sonnet","effort":"medium","model":"opus"}}' \
    'this start gives the model twice and effort "medium"'
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"sonn\u0065t","effort":"medium"}}' \
    'this start gives model "sonn\u0065t" and effort "medium"'
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","mod\u0065l":"opus"}}' \
    "this check can't read the start"
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"son\\net\"x","effort":"medium"}}' \
    'this start gives model "son\\net\"x" and effort "medium"'
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"fable","effort":"hi\"gh"}}' \
    'this start gives model "fable" and effort "hi\"gh"'
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"fable","effort":3}}' \
    'this start gives model "fable" and an effort that isn'"'"'t a name'

# A string that ends in an escaped backslash still ends at its quote, so the field after it is read.
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","prompt":"C:\\x\\","model":"opus"}}' \
    'this start gives model "opus" and no effort'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","prompt":"\\\"\\\\\"","model":"sonnet","effort":"medium"}}'

# Only the Agent tool's own fields count: the session's effort at the top, and a prompt that quotes a pair, are
# neither the agent's model nor its effort.
expect_raw 2 software-engineer '{"effort":{"level":"high"},"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","prompt":"Not \"model\":\"opus\",\"effort\":\"high\" here, nor a \\ alone."}}' \
    'this start gives no model and no effort'
passes '{"effort":{"level":"low"},"tool_name":"Agent","tool_input":{"prompt":"x","effort":"medium","subagent_type":"software-engineer","model":"sonnet"}}'
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","prompt":"Start me with \"model\":\"sonnet\",\"effort\":\"medium\"."}}' \
    'this start gives model "opus" and no effort'
passes $'{\n  "tool_name": "Agent",\n  "tool_input": {\n    "subagent_type": "software-engineer",\n    "model": "sonnet",\n    "effort": "medium",\n    "run_in_background": false\n  }\n}'
expect_raw 2 software-engineer $'{\n  "tool_name": "Agent",\n  "tool_input": {\n    "subagent_type": "software-engineer",\n    "model": "haiku"\n  }\n}' \
    'this start gives model "haiku" and no effort'
judge 2 'this start gives model "opus" and effort "high"' \
    '{"effort":{"level":"medium"},"tool_name":"Agent","tool_input":{"subagent_type":"code-reviewer","model":"opus","effort":"high","prompt":"Review it."}}' \
    'a reviewer given a pair' code-reviewer "$pinned_rule" "$pinned_advice"
passes '{"effort":{"level":"medium"},"tool_name":"Agent","tool_input":{"subagent_type":"code-reviewer","prompt":"Review \"model\":\"opus\" here."}}'

# A listed agent starts only where the guards run, with no isolation or in a worktree: a cloud session runs no hook, so
# any other isolation, remote among them, is refused, a reviewer's too and a Fable start's before any ask.
remote='this start gives isolation "remote", and a start runs only where the guards run, with no isolation or in a worktree'
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","effort":"high","isolation":"remote"}}' \
    "$remote"
expect_raw 2 investigator '{"tool_name":"Agent","tool_input":{"isolation":"remote","subagent_type":"investigator","model":"sonnet","effort":"medium"}}' \
    "$remote"
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"fable","isolation":"remote"}}' \
    "$remote"
judge 2 "$remote" '{"tool_name":"Agent","tool_input":{"subagent_type":"code-reviewer","prompt":"Review it.","isolation":"remote"}}' \
    'a reviewer started remote' code-reviewer "$pinned_rule" "$pinned_advice"
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","effort":"high","isolation":"Worktree"}}' \
    'this start gives isolation "Worktree", and a start runs only where the guards run, with no isolation or in a worktree'
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","effort":"high","isolation":true}}' \
    "this start gives an isolation that isn't a name, and a start runs only where the guards run, with no isolation or in a worktree"
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","effort":"high","isolation":"worktree","isolation":"remote"}}' \
    'this start gives the isolation twice, and a start runs only where the guards run, with no isolation or in a worktree'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus","effort":"high","isolation":"worktree"}}'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"code-reviewer","prompt":"Review \"isolation\":\"remote\" here.","isolation":"worktree"}}'
passes '{"tool_name":"Agent","tool_input":{"subagent_type":"Explore","model":"haiku","isolation":"remote"}}'

# A start of a listed agent this guard can't read is refused.
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","model":"opus"' \
    "this check can't read the start"
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","prompt":"open}}' \
    "this check can't read the start"
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer"}} x' \
    "this check can't read the start"
expect_raw 2 software-engineer '{"tool_name":"Agent","tool_input":"subagent_type","x":{"subagent_type":"software-engineer"}}' \
    "this check can't read the start"
expect_raw 2 software-engineer $'{"tool_name":"Agent","tool_input":{"subagent_type":"software-engineer","prompt":"a\x01b"}}' \
    "this check can't read the start"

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
