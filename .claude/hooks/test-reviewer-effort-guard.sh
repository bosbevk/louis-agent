#!/usr/bin/env bash
# The cases of reviewer-effort-guard.sh: each tool call as Claude Code hands it over, and whether the guard must let it
# run (0) or refuse it (2). A refusal must also give the guard's own words, the reviewer it names and the reason it
# names, so a call refused for another reason, such as the guard failing, doesn't pass as one; a call let through must
# print nothing. Run it from Git Bash, from anywhere:
# bash .claude/hooks/test-reviewer-effort-guard.sh
# It prints every case that answers wrongly and ends with code 1 if there is one.

hook="$(cd "$(dirname "$0")" && pwd)/reviewer-effort-guard.sh"
wrong=0
total=0
errors="$(mktemp)"
planted="$(mktemp)"
trap 'rm -f "$errors" "$planted"' EXIT

rule='runs only at effort "high" (.claude/hooks/reviewer-effort-guard.sh)'
advice='Its own file pins Opus 5.5 at high, so start it with no model or effort passed and without CLAUDE_CODE_EFFORT_LEVEL set.'

# The reviewers the guard judges.
reviewers="code-reviewer boundary-reviewer plan-reviewer"

# A Bash call's input, and a Write's.
bash_input='{"command":"git log -1","description":"a case"}'
write_input='{"file_path":"C:/x/a.cs","content":"var a = \"b\";\nvar c = \"C:\\\\d\\\\\";\n"}'

# A call as Claude Code hands it over: the agent's fields when it runs inside one, the session's effort, then the tool
# and its input. An agent or an effort given as - is left out.
call() {
    local agent="$1" level="$2" tool="$3" input="$4" agent_fields="" effort=""
    [ "$agent" = - ] || agent_fields="\"agent_id\":\"a1\",\"agent_type\":\"$agent\","
    [ "$level" = - ] || effort="\"effort\":{\"level\":\"$level\"},"
    printf '{"session_id":"t","transcript_path":"C:/t.jsonl","cwd":"C:/x","permission_mode":"default",%s"hook_event_name":"PreToolUse",%s"tool_name":"%s","tool_input":%s,"tool_use_id":"toolu_1"}' \
        "$agent_fields" "$effort" "$tool" "$input"
}

# Judges one input against one guard. want is 0 or 2; for a refusal, who and reason are the words it must give.
judge_with() {
    local guard="$1" want="$2" input="$3" shown="$4" who="$5" reason="$6" got out err
    total=$((total + 1))
    out=$(printf '%s' "$input" | bash "$guard" 2>"$errors")
    got=$?
    err="$(<"$errors")"
    local right=1
    case "$want" in
        0) [ "$got" = 0 ] && [ -z "$out" ] || right=0 ;;
        2) [ "$got" = 2 ] && [[ "$err" == *"Refused: the $who $rule, and $reason. $advice"* ]] || right=0 ;;
    esac
    if [ "$right" = 0 ]; then
        echo "WRONG: wanted $want, got $got: $shown (out: $out) (err: $err)"
        wrong=$((wrong + 1))
    fi
}

# A call the guard must let through, printing nothing.
passes() { judge_with "$hook" 0 "$2" "$1"; }

# A reviewer's call the guard must refuse, naming the reviewer in small letters and the reason.
refused() { judge_with "$hook" 2 "$4" "$1" "$2" "$3"; }

# The main session's calls carry no agent_type, so they pass at any effort or none, whatever the tool's input says.
passes 'the session, Bash at medium' "$(call - medium Bash "$bash_input")"
passes 'the session, Write at low' "$(call - low Write "$write_input")"
passes 'the session, no effort' "$(call - - Bash "$bash_input")"
passes 'the session, a Write quoting a reviewer' \
    "$(call - medium Write '{"file_path":"C:/x/a.json","content":"{\"agent_type\":\"code-reviewer\",\"effort\":{\"level\":\"low\"}}"}')"
passes 'the session, starting a reviewer' \
    "$(call - medium Agent '{"subagent_type":"code-reviewer","prompt":"Review it."}')"
passes 'the session, a tool whose own input names a reviewer' \
    "$(call - medium mcp__x__y '{"agent_type":"code-reviewer","effort":{"level":"low"}}')"

# Every other agent's call passes, at any effort or none: a builder, the investigator, a built-in agent, a plugin's, a
# name that only looks like a reviewer's, and one whose prompt names a reviewer.
for name in technical-writer investigator software-engineer Explore general-purpose code-simplifier:code-simplifier \
    code-reviewer-x reviewer plan-reviewers; do
    passes "$name, Bash at medium" "$(call "$name" medium Bash "$bash_input")"
done
passes 'software-engineer, Write at low' "$(call software-engineer low Write "$write_input")"
passes 'investigator, no effort' "$(call investigator - Bash "$bash_input")"
passes 'software-engineer, starting a reviewer' \
    "$(call software-engineer medium Agent '{"subagent_type":"code-reviewer","prompt":"Say \"agent_type\":\"plan-reviewer\"."}')"

# Each reviewer runs at effort high and at nothing else; with no effort its level is unknown, so it is refused too.
for name in $reviewers; do
    passes "$name at high" "$(call "$name" high Bash "$bash_input")"
    for level in low medium xhigh max; do
        refused "$name at $level" "$name" "this call runs at effort \"$level\"" "$(call "$name" "$level" Bash "$bash_input")"
    done
    refused "$name, no effort" "$name" 'this call gives no effort' "$(call "$name" - Bash "$bash_input")"
done

# Claude Code finds an agent by its name in any case, so a reviewer named in another case is judged the same.
passes 'Code-Reviewer at high' "$(call Code-Reviewer high Bash "$bash_input")"
refused 'PLAN-REVIEWER at medium' plan-reviewer 'this call runs at effort "medium"' \
    "$(call PLAN-REVIEWER medium Bash "$bash_input")"

# Only the effort at the top of the call counts: one inside the tool's input is the tool's, not the run's.
refused 'a reviewer, high only inside its input' code-reviewer 'this call runs at effort "medium"' \
    '{"agent_type":"code-reviewer","effort":{"level":"medium"},"tool_name":"mcp__x__y","tool_input":{"effort":{"level":"high"}}}'
refused 'a reviewer, high only inside its input, none at the top' code-reviewer 'this call gives no effort' \
    '{"agent_type":"code-reviewer","tool_name":"mcp__x__y","tool_input":{"effort":{"level":"high"}}}'
refused 'a reviewer whose Bash quotes high' boundary-reviewer 'this call runs at effort "low"' \
    '{"agent_type":"boundary-reviewer","effort":{"level":"low"},"tool_name":"Bash","tool_input":{"command":"echo \"effort\":{\"level\":\"high\"}"}}'
passes 'a reviewer at high, the effort last' \
    '{"agent_type":"plan-reviewer","tool_name":"Bash","tool_input":{"command":"echo \"C:\\\\x\\\\\" \"\\\"\""},"effort":{"level":"high"}}'
passes 'a reviewer at high, written out over lines' \
    $'{\n  "agent_type": "code-reviewer",\n  "effort": {\n    "level": "high"\n  },\n  "tool_name": "Read",\n  "tool_input": {\n    "file_path": "C:/x/a.cs"\n  }\n}'

# An effort that isn't one level written as a name, given twice, or in another case, is refused.
refused 'a reviewer, the effort twice' code-reviewer "this call's effort isn't one level" \
    '{"agent_type":"code-reviewer","effort":{"level":"high"},"effort":{"level":"medium"},"tool_name":"Bash","tool_input":{}}'
refused 'a reviewer, the level twice' code-reviewer "this call's effort isn't one level" \
    '{"agent_type":"code-reviewer","effort":{"level":"high","level":"low"},"tool_name":"Bash","tool_input":{}}'
refused 'a reviewer, the effort a string' code-reviewer "this call's effort isn't one level" \
    '{"agent_type":"code-reviewer","effort":"high","tool_name":"Bash","tool_input":{}}'
refused 'a reviewer, the effort empty' code-reviewer "this call's effort isn't one level" \
    '{"agent_type":"code-reviewer","effort":{},"tool_name":"Bash","tool_input":{}}'
refused 'a reviewer, the level null' code-reviewer "this call's effort isn't one level" \
    '{"agent_type":"code-reviewer","effort":{"level":null},"tool_name":"Bash","tool_input":{}}'
refused 'a reviewer at High' code-reviewer 'this call runs at effort "High"' \
    '{"agent_type":"code-reviewer","effort":{"level":"High"},"tool_name":"Bash","tool_input":{}}'
refused 'a reviewer, a level with a quote' code-reviewer 'this call runs at effort "hi\"gh"' \
    '{"agent_type":"code-reviewer","effort":{"level":"hi\"gh"},"tool_name":"Bash","tool_input":{}}'

# A reviewer's call this guard can't read is refused.
refused 'a reviewer, cut off' code-reviewer "this check can't read the call" \
    '{"agent_type":"code-reviewer","effort":{"level":"high"},"tool_name":"Bash","tool_input":{"command":"x"'
refused 'a reviewer, two agent types' code-reviewer "this check can't read the call" \
    '{"agent_type":"code-reviewer","agent_type":"software-engineer","effort":{"level":"high"},"tool_name":"Bash","tool_input":{}}'
refused 'a reviewer, the level spelt in an escape' code-reviewer "this check can't read the call" \
    '{"agent_type":"code-reviewer","effort":{"lev\u0065l":"high"},"tool_name":"Bash","tool_input":{}}'
refused 'a reviewer, a byte JSON never carries' code-reviewer "this check can't read the call" \
    $'{"agent_type":"code-reviewer","effort":{"level":"high"},"tool_name":"Bash","tool_input":{"command":"a\x01b"}}'
refused 'a reviewer, more after the call' code-reviewer "this check can't read the call" \
    '{"agent_type":"code-reviewer","effort":{"level":"high"},"tool_name":"Bash","tool_input":{}} x'

# A mistake below the guard's first check must not block anyone it doesn't judge. A copy of the guard with one line
# that isn't bash, put just after that check (its last line ending in || exit 0 before the guard's trap), still lets
# the session's and another agent's calls through, while bash -n refuses the copy and a reviewer's call reaches the
# broken line.
mapfile -t lines 2>/dev/null <"$hook"
after=-1
for i in "${!lines[@]}"; do
    [[ "${lines[i]}" == trap\ * ]] && break
    [[ "${lines[i]}" == *'|| exit 0' ]] && after=$i
done
for i in "${!lines[@]}"; do
    printf '%s\n' "${lines[i]}"
    [ "$i" = "$after" ] && printf 'fi )\n'
done >"$planted"
total=$((total + 1))
if [ "$after" = -1 ]; then
    echo "WRONG: the guard has no first check ending in || exit 0 before its trap to plant a broken line after"
    wrong=$((wrong + 1))
elif bash -n "$planted" 2>/dev/null; then
    echo "WRONG: the planted line didn't break the copy"
    wrong=$((wrong + 1))
fi
judge_with "$planted" 0 "$(call - medium Bash "$bash_input")" 'the session, through the broken copy'
judge_with "$planted" 0 "$(call - medium Agent '{"subagent_type":"code-reviewer","prompt":"Review it."}')" \
    'the session starting a reviewer, through the broken copy'
judge_with "$planted" 0 "$(call software-engineer medium Write "$write_input")" 'software-engineer, through the broken copy'
judge_with "$planted" 0 "$(call software-engineer medium Agent '{"subagent_type":"plan-reviewer","prompt":"Review it."}')" \
    'software-engineer starting a reviewer, through the broken copy'
total=$((total + 1))
printf '%s' "$(call code-reviewer high Bash "$bash_input")" | bash "$planted" >/dev/null 2>&1
if [ "$?" != 2 ]; then
    echo "WRONG: a reviewer's call didn't reach the broken line in the copy"
    wrong=$((wrong + 1))
fi

echo "$total cases, $wrong wrong"
[ "$wrong" -eq 0 ]
