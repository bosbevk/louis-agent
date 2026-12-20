#!/usr/bin/env bash
# The cases of path-guard.sh: each Write, Edit or Rider writing call as Claude Code hands it over, and whether the guard
# must let it run (0) or refuse it (2). A refusal must also give the guard's own words, the agent it names and the
# reason, so a call refused for another reason, such as the guard failing, doesn't pass as one; a call let through must
# print nothing. Run it from Git Bash, from anywhere:
# bash .claude/hooks/test-path-guard.sh
# It prints every case that answers wrongly and ends with code 1 if there is one.
#
# The guard asks git where a path is, so the cases run in a folder of their own: louis-agent's checkout, a worktree of
# it, another checkout and a planning clone in a scratchpad, each a repository written by hand, the files git reads to
# find one, so no git command here changes anything.

hook="$(cd "$(dirname "$0")" && pwd)/path-guard.sh"
wrong=0
total=0
errors="$(mktemp)"
planted="$(mktemp)"
box="$(mktemp -d)"
trap 'rm -rf "$errors" "$planted" "$box"' EXIT

# The folder as Windows writes it under Git Bash, C:/..., and as itself elsewhere, since git answers in that form.
root="$(cd "$box" && { pwd -W 2>/dev/null || pwd; })"

# A repository as git finds it: HEAD, objects and refs in its .git folder.
repository() { mkdir -p "$1/.git/objects" "$1/.git/refs/heads"; printf 'ref: refs/heads/main\n' >"$1/.git/HEAD"; }

# louis-agent's checkout, its worktree in .claude/worktrees, another checkout beside it, and a session's scratchpad
# that holds a planning clone, each as the guard finds them.
repo="$root/louis-agent"
repository "$repo"
mkdir -p "$repo/src/docs/guides" "$repo/.claude/hooks" "$repo/.claude/worktrees/w1/src" "$repo/.git/worktrees/w1"
printf 'ref: refs/heads/w1\n' >"$repo/.git/worktrees/w1/HEAD"
printf '../..\n' >"$repo/.git/worktrees/w1/commondir"
printf '%s\n' "$repo/.claude/worktrees/w1/.git" >"$repo/.git/worktrees/w1/gitdir"
printf 'gitdir: ../../../.git/worktrees/w1\n' >"$repo/.claude/worktrees/w1/.git"
worktree="$repo/.claude/worktrees/w1"
other="$root/louis-agent-nagwag"
repository "$other"
mkdir -p "$other/src" "$other/demos/louis-agent/docs"
scratch="$root/AppData/Local/Temp/claude/s/1/scratchpad"
mkdir -p "$scratch/notes"
repository "$scratch/lp"
mkdir -p "$scratch/lp/louis-agent/docs"
# A worktree of the other checkout beside it, and a checkout whose git folder is kept apart from it, each found by its
# .git file.
otherwt="$root/louis-agent-nagwag-w2"
mkdir -p "$otherwt" "$other/.git/worktrees/w2"
printf 'ref: refs/heads/w2\n' >"$other/.git/worktrees/w2/HEAD"
printf '../..\n' >"$other/.git/worktrees/w2/commondir"
printf '%s\n' "$otherwt/.git" >"$other/.git/worktrees/w2/gitdir"
printf 'gitdir: %s\n' "$other/.git/worktrees/w2" >"$otherwt/.git"
apart="$root/apart"
apartgit="$root/apart-git"
mkdir -p "$apart" "$apartgit/objects" "$apartgit/refs/heads"
printf 'ref: refs/heads/main\n' >"$apartgit/HEAD"
printf 'gitdir: %s\n' "$apartgit" >"$apart/.git"
export CLAUDE_PROJECT_DIR="$repo"

# The guard's refusal, with the agent and the reason left as %s.
words='Refused: the %s writes only the files of its own craft (.claude/hooks/path-guard.sh), and %s. Hand the change back to the session that started you, which gives it to that craft'"'"'s builder.'

# The agents by what the guard gives them.
builders="software-engineer technical-writer frontend-engineer ai-engineer product-manager"
rowless="investigator code-reviewer boundary-reviewer plan-reviewer systems-architect software-architect test-engineer web-designer planner implementer general-purpose code-simplifier:code-simplifier Explore"

# A string as a JSON string's contents: a backslash and a quote escaped.
quoted() {
    local s="$1"
    s="${s//\\/\\\\}"
    s="${s//\"/\\\"}"
    printf '%s' "$s"
}

# A call as Claude Code hands it over: the agent's fields when it runs inside one, the scratchpad, then the tool and its
# input as JSON. An agent given as - is left out, the main session's call.
call() {
    local agent="$1" tool="$2" input="$3" fields=""
    [ "$agent" = - ] || fields="\"agent_id\":\"a1\",\"agent_type\":\"$agent\","
    printf '{"session_id":"t","transcript_path":"C:/t.jsonl","cwd":"%s","scratchpad_dir":"%s","permission_mode":"default",%s"hook_event_name":"PreToolUse","effort":{"level":"high"},"tool_name":"%s","tool_input":%s,"tool_use_id":"toolu_1"}' \
        "$(quoted "$repo")" "$(quoted "$scratch")" "$fields" "$tool" "$input"
}

# A Write's input, an Edit's, and each Rider writing tool's: what the tool's schema names, files and rootFolder for
# reformat_file, filePath and rootFolder for the other three, with rootFolder left out when given as -.
write_input() { printf '{"file_path":"%s","content":"x"}' "$(quoted "$1")"; }
edit_input() { printf '{"file_path":"%s","old_string":"a","new_string":"b","replace_all":false}' "$(quoted "$1")"; }
rooted() { [ "$1" = - ] || printf ',"rootFolder":"%s"' "$(quoted "$1")"; }
reformat_input() { printf '{"files":["%s"]%s}' "$(quoted "$1")" "$(rooted "${2:--}")"; }
rename_input() { printf '{"filePath":"%s","symbolName":"X","newName":"Y"%s}' "$(quoted "$1")" "$(rooted "${2:--}")"; }

# Judges one input against one guard. want is 0, or the exact words a refusal must give.
judge_with() {
    local guard="$1" want="$2" input="$3" shown="$4" got out err right=1
    total=$((total + 1))
    out=$(printf '%s' "$input" | bash "$guard" 2>"$errors")
    got=$?
    err="$(<"$errors")"
    if [ "$want" = 0 ]; then
        [ "$got" = 0 ] && [ -z "$out" ] || right=0
    else
        [ "$got" = 2 ] && [ "$err" = "$want" ] || right=0
    fi
    if [ "$right" = 0 ]; then
        echo "WRONG: wanted ${want:0:70}..., got $got: $shown (out: $out) (err: $err)"
        wrong=$((wrong + 1))
    fi
}

# An agent's call of a tool with this input, which the guard must let run.
allows_call() { judge_with "$hook" 0 "$(call "$1" "$2" "$3")" "$1: $2: $3"; }

# An agent's call of a tool with this input, which the guard must refuse for this reason, naming the agent in small
# letters.
refuses_call() {
    local want
    printf -v want "$words" "${1,,}" "$2"
    judge_with "$hook" "$want" "$(call "$1" "$3" "$4")" "$1: $3: $4"
}

# An agent's Write and Edit of a file, the path given relative to louis-agent's checkout or whole when it starts at the
# root, which the guard must let run, or refuse for this reason.
whole() { if [[ "$1" == "$root"* ]]; then printf '%s' "$1"; else printf '%s' "$repo/$1"; fi; }
allows() {
    allows_call "$1" Write "$(write_input "$(whole "$2")")"
    allows_call "$1" Edit "$(edit_input "$(whole "$2")")"
}
refuses() {
    refuses_call "$1" "$3" Write "$(write_input "$(whole "$2")")"
    refuses_call "$1" "$3" Edit "$(edit_input "$(whole "$2")")"
}

# The reason a path in louis-agent is another craft's, and the owner of the software engineer's rows.
whose() { printf '%s in louis-agent is the %s' "$1" "$2"; }
se="software-engineer's"

# The main session's calls carry no agent_type, so they pass whatever they write, and so does one whose content only
# quotes an agent's fields.
allows_call - Write "$(write_input "$repo/.claude/settings.local.json")"
allows_call - Write "$(write_input "$other/src/x.cs")"
allows_call - Write '{"file_path":"relative.txt","content":"\"agent_type\":\"general-purpose\""}'
allows_call - mcp__rider__rename_refactoring "$(rename_input "src/x.cs" "$other")"

# Row 1, the software engineer's: the code, its tests, the guards, settings.json, CI and the build's own files.
for path in src/engine/LouisAgent.Core/Agent/AgentLoop.cs packs/tools/LouisAgent.Packs.Git/GitTools.cs \
    demos/louis-agent/hosts/Program.cs src/tests/engine/LouisAgent.Core.Tests/X.cs .claude/hooks/path-guard.sh \
    .claude/settings.json .github/workflows/ci.yml Directory.Build.props Directory.Build.targets .editorconfig \
    .gitattributes .gitignore .config/dotnet-tools.json .dockerignore .gitmessage THIRD-PARTY-NOTICES.md; do
    allows software-engineer "$path"
done
refuses technical-writer src/engine/LouisAgent.Core/Agent/AgentLoop.cs "$(whose src/engine/LouisAgent.Core/Agent/AgentLoop.cs "$se")"
refuses frontend-engineer .claude/settings.json "$(whose .claude/settings.json "$se")"
refuses ai-engineer .claude/hooks/git-guard.sh "$(whose .claude/hooks/git-guard.sh "$se")"

# Row 2, the technical writer's: the docs, Claude Code's and Codex's agents, skills and rules, and the guides at the
# root; the software engineer's src/ gives way to it.
for path in src/docs/guides/get-started.md src/docs/adr/0145-each-craft-builds-its-own-files.md \
    packs/docs/README.md demos/louis-agent/docs/README.md demos/starter/docs/x.md .claude/agents/code-reviewer.md \
    .claude/skills/do-a-step/SKILL.md .claude/rules/docs.md .claude/README.md .codex/agents/investigator.toml \
    .agents/skills/review-the-code/SKILL.md CLAUDE.md AGENTS.md README.md ROADMAP.md LICENSE \
    src/engine/LouisAgent.Core/CLAUDE.md src/engine/LouisAgent.Core/AGENTS.md; do
    allows technical-writer "$path"
done
refuses software-engineer src/docs/guides/get-started.md "$(whose src/docs/guides/get-started.md "technical-writer's")"
refuses software-engineer src/engine/LouisAgent.Core/CLAUDE.md "$(whose src/engine/LouisAgent.Core/CLAUDE.md "technical-writer's")"

# Row 3: a project's design doc is its code's builder's, in each of the three docs folders.
for path in src/docs/projects/core.md packs/docs/projects/web.md demos/louis-agent/docs/projects/orchestrator-runbooks.md \
    src/docs/projects/diagrams/core.svg; do
    allows software-engineer "$path"
    refuses technical-writer "$path" "$(whose "$path" "$se")"
done

# Row 4, the frontend engineer's: Razor, its code-behind, styles and scripts, wwwroot, and a page's words and content
# in each web and site project.
for path in src/web/LouisAgent.Web/Controls/Cards/Panel.razor src/web/LouisAgent.Web/Controls/Cards/Panel.razor.cs \
    src/web/LouisAgent.Web/Controls/Cards/Panel.razor.css src/web/LouisAgent.Web/Styles/web/settings/_colours.scss \
    src/web/LouisAgent.Web/Controls/Site/Mock/SiteMock.razor.js src/site/LouisAgent.Site/wwwroot/css/site.css \
    src/site/LouisAgent.Site/Components/Guide/GuideWords.cs src/site/LouisAgent.Site/Content/Landing/LandingWords.cs \
    src/site/LouisAgent.Site/Content/Privacy/Parts/PrivacyPart.cs src/site/LouisAgent.SiteFramework/Layout/FrameworkWords.cs \
    src/web/LouisAgent.Web/Chats/Words/ChatWords.cs src/web/LouisAgent.Web.Budgets/Words/BudgetsWords.cs \
    src/web/LouisAgent.Web.Evals/Words/EvalsWords.cs src/web/LouisAgent.Web.Evals.Public/Words/PublicEvalsWords.cs \
    src/web/LouisAgent.Web.Framework/Content/Question/QuestionWords.cs packs/web/LouisAgent.Packs.Git.Web/GitWords.cs \
    demos/louis-agent/web/LouisAgent.CodeReview/Content/Home.cs; do
    allows frontend-engineer "$path"
    refuses software-engineer "$path" "$(whose "$path" "frontend-engineer's")"
done
# A words file outside the web and the sites isn't a page's, and stays the software engineer's.
for path in src/engine/LouisAgent.Core.Mcp/Messages/ServerWords.cs src/tools/LouisAgent.FilmExport/Cards/Pages/PageCardWords.cs \
    src/engine/LouisAgent.Abstractions/Logging/Content/LogText.cs; do
    allows software-engineer "$path"
    refuses frontend-engineer "$path" "$(whose "$path" "$se")"
done

# Row 4a: the thirteen bUnit test projects are the frontend and software engineers' both.
for path in src/tests/web/LouisAgent.Web.Tests/Pages/Admin/AdminHomeTests.cs \
    src/tests/web/LouisAgent.Web.Docs.Tests/DocsAddressTests.cs src/tests/web/LouisAgent.Web.Evals.Public.Tests/X.cs \
    demos/starter/tests/LouisAgent.Starter.Tests/X.cs src/tests/site/LouisAgent.Site.Tests/X.razor \
    packs/tests/LouisAgent.Packs.Git.Web.Tests/X.cs demos/louis-agent/tests/LouisAgent.CodeReview.Tests/X.cs; do
    allows frontend-engineer "$path"
    allows software-engineer "$path"
    refuses technical-writer "$path" "$(whose "$path" "frontend-engineer's or the software-engineer's")"
done
refuses frontend-engineer src/tests/engine/LouisAgent.Core.Tests/X.cs "$(whose src/tests/engine/LouisAgent.Core.Tests/X.cs "$se")"

# Row 5, the AI engineer's: the prompts our agents read, the evals and the recordings, wwwroot's too, and the
# published eval files, which win over the frontend engineer's wwwroot.
for path in src/site/LouisAgent.Identities.Guide/agents/louis-agent-guide/voice.md \
    demos/louis-agent/identity/LouisAgent.Identities.Triage/agents/triage/subagents/sorter/sorter.md \
    src/engine/LouisAgent.Core/shared/principles.md src/engine/LouisAgent.Core/skills/agents/x.md \
    packs/tools/LouisAgent.Packs.Git/skills/git.md \
    src/site/LouisAgent.Identities.Guide/agents/louis-agent-guide/guide.eval.json \
    demos/louis-agent/identity/LouisAgent.Identities.Coding/agents/louis-agent/coding.eval.json \
    demos/louis-agent/recordings/coding/a.json src/site/recordings/guide/a.json \
    src/site/LouisAgent.Site/wwwroot/recordings/a.json src/site/LouisAgent.Site/wwwroot/evals/guide.json \
    src/site/LouisAgent.Site/wwwroot/evals/guide.note.json src/site/LouisAgent.SiteFramework/wwwroot/evals/framework.json \
    src/site/LouisAgent.SiteFramework/wwwroot/evals/framework.note.json; do
    allows ai-engineer "$path"
done
refuses frontend-engineer src/site/LouisAgent.Site/wwwroot/evals/guide.json "$(whose src/site/LouisAgent.Site/wwwroot/evals/guide.json "ai-engineer's")"
refuses frontend-engineer src/site/LouisAgent.Site/wwwroot/recordings/a.json "$(whose src/site/LouisAgent.Site/wwwroot/recordings/a.json "ai-engineer's")"
refuses software-engineer src/engine/LouisAgent.Core/shared/principles.md "$(whose src/engine/LouisAgent.Core/shared/principles.md "ai-engineer's")"
# An agent's file in .claude, .codex or the tests isn't a prompt of ours, and an eval file elsewhere isn't one of the five.
refuses ai-engineer .claude/agents/code-reviewer.md "$(whose .claude/agents/code-reviewer.md "technical-writer's")"
refuses ai-engineer .codex/agents/x/y.md "$(whose .codex/agents/x/y.md "technical-writer's")"
refuses ai-engineer src/tests/engine/LouisAgent.Core.Tests/agents/testprod/voice.md "$(whose src/tests/engine/LouisAgent.Core.Tests/agents/testprod/voice.md "$se")"
refuses ai-engineer src/tests/evals/LouisAgent.Evals.Tests/Files/Json/Fixtures/guide.eval.json "$(whose src/tests/evals/LouisAgent.Evals.Tests/Files/Json/Fixtures/guide.eval.json "$se")"

# Row 6: the framework's word machinery stays the software engineer's, inside the frontend engineer's projects.
for path in src/web/LouisAgent.Web/Words/PartWords.cs src/web/LouisAgent.Web/Chats/Calls/CallWords.cs \
    src/web/LouisAgent.Web/Content/Source.cs src/web/LouisAgent.Web/Content/Sources.cs; do
    allows software-engineer "$path"
    refuses frontend-engineer "$path" "$(whose "$path" "$se")"
done

# Rows 7 and 8: the solution is the software engineer's and the technical writer's, the six prompt goldens the
# software engineer's and the AI engineer's.
allows software-engineer louis-agent-solution.sln
allows technical-writer louis-agent-solution.sln
refuses frontend-engineer louis-agent-solution.sln "$(whose louis-agent-solution.sln "software-engineer's or the technical-writer's")"
for path in demos/louis-agent/tests/LouisAgent.Coding.Catalog.Tests/Golden/ModelRequestSnapshot.json \
    demos/louis-agent/tests/LouisAgent.Coding.Catalog.Tests/Golden/ToolMessageSnapshot.json \
    packs/tests/LouisAgent.Packs.Calculator.Tests/Messages/CalculatorToolMessageSnapshot.json \
    packs/tests/LouisAgent.Packs.Docs.Tests/Messages/DocsToolMessageSnapshot.json \
    packs/tests/LouisAgent.Packs.Triage.Tests/Messages/TriageToolMessageSnapshot.json \
    src/tests/engine/LouisAgent.Core.Mcp.Tests/Messages/McpServersToolMessageSnapshot.json; do
    allows software-engineer "$path"
    allows ai-engineer "$path"
    refuses technical-writer "$path" "$(whose "$path" "software-engineer's or the ai-engineer's")"
done

# The implementer, folded into the software engineer, has no row, so it writes none of the paths it once shared, in
# any case of its name; the ADRs, .claude/README.md and the technical writer's own two files are the writer's alone.
for path in src/engine/LouisAgent.Core/Agent/AgentLoop.cs .claude/hooks/path-guard.sh .claude/settings.json \
    src/docs/projects/core.md src/web/LouisAgent.Web/Words/PartWords.cs louis-agent-solution.sln \
    packs/tests/LouisAgent.Packs.Docs.Tests/Messages/DocsToolMessageSnapshot.json \
    src/docs/adr/0145-each-craft-builds-its-own-files.md .claude/README.md .claude/agents/technical-writer.md \
    .codex/agents/technical-writer.toml; do
    refuses implementer "$path" "it has no row in the guard's table"
done
refuses Implementer src/engine/X.cs "it has no row in the guard's table"
for path in src/docs/adr/0145-each-craft-builds-its-own-files.md .claude/README.md .claude/agents/technical-writer.md \
    .codex/agents/technical-writer.toml; do
    refuses software-engineer "$path" "$(whose "$path" "technical-writer's")"
done

# A worktree of louis-agent is read as louis-agent, from its own root.
allows software-engineer "$worktree/src/engine/X.cs"
allows technical-writer "$worktree/src/docs/guides/x.md"
refuses software-engineer "$worktree/src/docs/guides/x.md" "$(whose src/docs/guides/x.md "technical-writer's")"

# A path is matched in any case, and a backslash read as a slash, as Windows gives it.
allows software-engineer SRC/Engine/X.CS
refuses software-engineer SRC/DOCS/Guides/X.md "$(whose SRC/DOCS/Guides/X.md "technical-writer's")"
allows software-engineer "src/engine/A Folder/X.cs"
refuses software-engineer "src/docs/guides/A Guide/x.md" "$(whose "src/docs/guides/A Guide/x.md" "technical-writer's")"
allows_call software-engineer Write "$(write_input "${repo//\//\\}\\src\\engine\\X.cs")"
refuses_call software-engineer "$(whose src/docs/guides/x.md "technical-writer's")" Write "$(write_input "${repo//\//\\}\\src\\docs\\guides\\x.md")"
allows_call software-engineer Write "$(write_input "$repo/src//engine/./X.cs")"
refuses_call software-engineer "$(whose src/docs/guides/x.md "technical-writer's")" Write "$(write_input "$repo/src/./docs//guides/x.md")"

# Rows 9 and 10, outside louis-agent: the planning clone's plans are the product manager's wherever it is cloned, a
# clone in the scratchpad too, and the scratchpad's own files every builder's.
allows product-manager "$scratch/lp/louis-agent/docs/CL103-x.md"
allows product-manager "$root/louis-planning/louis-agent/docs/CL103-x.md"
refuses technical-writer "$scratch/lp/louis-agent/docs/CL103-x.md" "$scratch/lp/louis-agent/docs/CL103-x.md is the product-manager's"
refuses software-engineer "$scratch/lp/louis-agent/docs/CL103-x.md" "$scratch/lp/louis-agent/docs/CL103-x.md is the product-manager's"
for agent in $builders; do
    allows "$agent" "$scratch/notes/a.md"
    allows "$agent" "$scratch/b.txt"
done
# The rest of a planning clone in the scratchpad is no one's, and so is the product manager's path inside louis-agent.
refuses software-engineer "$scratch/lp/README.md" "no row claims $scratch/lp/README.md outside louis-agent's checkout"
refuses product-manager "$scratch/lp/README.md" "no row claims $scratch/lp/README.md outside louis-agent's checkout"
refuses product-manager louis-agent/docs/x.md "no row claims louis-agent/docs/x.md in louis-agent"
# In another checkout a path is read from that checkout's root, so another louis-agent clone's demo docs aren't the
# planning clone's plans.
refuses product-manager "$other/demos/louis-agent/docs/x.md" "no row claims $other/demos/louis-agent/docs/x.md outside louis-agent's checkout"
refuses product-manager src/engine/X.cs "$(whose src/engine/X.cs "$se")"
# Another checkout's worktree and one whose git folder is kept apart are read from their own roots too.
allows product-manager "$otherwt/louis-agent/docs/x.md"
allows product-manager "$apart/louis-agent/docs/x.md"

# Another checkout's own git folder is no one's, as louis-agent's is: the planning clone's, another clone's, a
# worktree's .git file and a git folder kept apart from its checkout, for everyone, whatever row its path would match.
for agent in $builders; do
    for path in "$scratch/lp/.git/louis-agent/docs/x.md" "$other/.git/louis-agent/docs/x.md" "$other/.git/config" \
        "$otherwt/.git" "$otherwt/.git/louis-agent/docs/x.md" "$apart/.git" "$apartgit/louis-agent/docs/x.md" \
        "$apartgit/config"; do
        refuses "$agent" "$path" "$path is inside git's own folder, which no agent writes"
    done
done

# Refused outside every row: an unclaimed path, settings.local.json and .git for everyone, a .. part, another checkout,
# a relative path, and a call that gives no path.
for agent in $builders; do
    refuses "$agent" .idea/workspace.xml "no row claims .idea/workspace.xml in louis-agent"
    refuses "$agent" .claude/settings.local.json ".claude/settings.local.json in louis-agent is no agent's to write"
    refuses "$agent" .git/config "$repo/.git/config is inside git's own folder, which no agent writes"
    refuses "$agent" .git/hooks/pre-commit "$repo/.git/hooks/pre-commit is inside git's own folder, which no agent writes"
    refuses "$agent" "$worktree/.git" ".git in louis-agent is no agent's to write"
    refuses "$agent" "src/../.claude/settings.local.json" "the path $repo/src/../.claude/settings.local.json holds a .. part"
    refuses "$agent" "$other/src/x.cs" "no row claims $other/src/x.cs outside louis-agent's checkout"
done
# A device path, \\?\ or \\.\, and a network path, \\host\share, in backslashes or slashes, can't be placed, even one
# that names a builder's own file or holds louis-agent/docs, so each is refused for everyone.
win_repo="${repo//\//\\}"
win_scratch="${scratch//\//\\}"
for agent in software-engineer product-manager; do
    for path in "\\\\?\\$win_repo\\src\\engine\\X.cs" "\\\\.\\$win_repo\\src\\engine\\X.cs" "//?/$repo/src/engine/X.cs" \
        "//./$repo/src/engine/X.cs" "\\\\?\\$win_scratch\\lp\\louis-agent\\docs\\x.md" \
        '\\host\share\louis-agent\docs\x.md' '//host/share/louis-agent/docs/x.md' '\\host\share\notes\a.md'; do
        refuses_call "$agent" "the path ${path//\\//} is a device or a network path, which this check can't place" Write \
            "$(write_input "$path")"
    done
done
refuses_call software-engineer "Rider's rootFolder //?/$repo is a device or a network path, which this check can't place" \
    mcp__rider__reformat_file "$(reformat_input src/engine/X.cs "\\\\?\\$win_repo")"
refuses_call software-engineer "Rider's rootFolder //host/share is a device or a network path, which this check can't place" \
    mcp__rider__reformat_file "$(reformat_input src/engine/X.cs '\\host\share')"
refuses_call software-engineer "the path src/x.cs isn't a whole path" Write "$(write_input src/x.cs)"
refuses_call software-engineer "the call names no file" Write '{"content":"x"}'
refuses_call software-engineer "this check can't read the call" Write "{\"file_path\":\"$(quoted "$repo/src/x.cs")\",\"content\":\"x\",\"file_path\":\"$(quoted "$repo/src/y.cs")\"}"

# An agent with no row writes nothing, anywhere.
for agent in $rowless; do
    refuses "$agent" src/engine/X.cs "it has no row in the guard's table"
    refuses "$agent" "$scratch/notes/a.md" "it has no row in the guard's table"
done

# Rider's formatter is judged by its files, placed from the solution's root, in louis-agent or a worktree of it.
allows_call frontend-engineer mcp__rider__reformat_file "$(reformat_input src/web/LouisAgent.Web/Controls/Cards/Panel.razor "$repo")"
allows_call software-engineer mcp__rider__reformat_file "$(reformat_input src/engine/X.cs "$worktree")"
allows_call software-engineer mcp__rider__reformat_file "$(reformat_input "$repo/src/engine/X.cs")"
allows_call software-engineer mcp__rider__reformat_file '{"files":["'"$(quoted "$repo/src/a.cs")"'","src/b.cs"],"rootFolder":"'"$(quoted "${repo//\//\\}")"'"}'
refuses_call software-engineer "$(whose src/docs/x.md "technical-writer's")" mcp__rider__reformat_file '{"files":["src/a.cs","src/docs/x.md"],"rootFolder":"'"$(quoted "$repo")"'"}'
refuses_call frontend-engineer "$(whose src/engine/X.cs "$se")" mcp__rider__reformat_file "$(reformat_input src/engine/X.cs "$repo")"
refuses_call software-engineer "the path src/engine/X.cs isn't a whole path, and the call gives no rootFolder to place it" mcp__rider__reformat_file "$(reformat_input src/engine/X.cs)"
refuses_call software-engineer "the call names no file" mcp__rider__reformat_file '{"files":[],"rootFolder":"'"$(quoted "$repo")"'"}'
# A foreign root, by either name Rider has given it, is refused, even for a file of louis-agent's.
refuses_call software-engineer "Rider's rootFolder $other isn't louis-agent's checkout or one of its worktrees" mcp__rider__reformat_file "$(reformat_input src/x.cs "$other")"
refuses_call software-engineer "Rider's rootFolder $other isn't louis-agent's checkout or one of its worktrees" mcp__rider__reformat_file "$(reformat_input "$repo/src/x.cs" "$other")"
refuses_call software-engineer "Rider's projectPath $other isn't louis-agent's checkout or one of its worktrees" mcp__rider__reformat_file '{"files":["src/x.cs"],"projectPath":"'"$(quoted "$other")"'"}'
refuses_call software-engineer "Rider's rootFolder $scratch isn't louis-agent's checkout or one of its worktrees" mcp__rider__reformat_file "$(reformat_input notes/a.md "$scratch")"

# Rider's rename, safe delete and namespace move change files besides the one they name, so only the software
# engineer runs them, and still only on its own paths.
for tool in rename_refactoring safe_delete move_type_to_namespace; do
    allows_call software-engineer "mcp__rider__$tool" "$(rename_input src/engine/X.cs "$repo")"
    refuses_call software-engineer "$(whose src/docs/x.md "technical-writer's")" "mcp__rider__$tool" "$(rename_input src/docs/x.md "$repo")"
    refuses_call software-engineer "Rider's rootFolder $other isn't louis-agent's checkout or one of its worktrees" "mcp__rider__$tool" "$(rename_input src/x.cs "$other")"
    for agent in frontend-engineer technical-writer ai-engineer product-manager; do
        refuses_call "$agent" "Rider's $tool changes files besides the one it names, which this check can't see, so only the software-engineer runs it" \
            "mcp__rider__$tool" "$(rename_input src/web/LouisAgent.Web/Controls/Cards/Panel.razor "$repo")"
    done
done

# A tool the guard doesn't read is refused, should its matcher ever reach one.
refuses_call software-engineer "the tool NotebookEdit is one this check doesn't read" NotebookEdit "$(write_input "$repo/src/x.ipynb")"

# The checks that need no repository come before git runs: a git that fails the check if it is ever started.
fake="$box/fake-git"
mkdir -p "$fake"
printf '#!/usr/bin/env bash\ntouch "%s/ran"\nexit 1\n' "$box" >"$fake/git"
chmod +x "$fake/git"
before_git() {
    local name="$1"
    shift
    rm -f "$box/ran"
    PATH="$fake:$PATH" "$@"
    total=$((total + 1))
    if [ -e "$box/ran" ]; then
        echo "WRONG: git ran before $name was decided"
        wrong=$((wrong + 1))
    fi
}
before_git "the main session's call" allows_call - Write "$(write_input "$repo/src/x.cs")"
before_git "an agent with no row" refuses_call general-purpose "it has no row in the guard's table" Write "$(write_input "$repo/src/x.cs")"
before_git "a rename by the frontend engineer" refuses_call frontend-engineer \
    "Rider's rename_refactoring changes files besides the one it names, which this check can't see, so only the software-engineer runs it" \
    mcp__rider__rename_refactoring "$(rename_input src/x.cs "$repo")"
# With no git to answer, or no checkout where CLAUDE_PROJECT_DIR points, a builder's path can't be placed, and is
# refused.
PATH="$fake:$PATH" refuses software-engineer src/engine/X.cs "this check can't find louis-agent's checkout from CLAUDE_PROJECT_DIR"
CLAUDE_PROJECT_DIR="$box/nowhere" refuses software-engineer src/engine/X.cs "this check can't find louis-agent's checkout from CLAUDE_PROJECT_DIR"

# A mistake below the guard's first check must not block the main session. A copy of the guard with one line that
# isn't bash, put just after that check (the last line ending in || exit 0 before the guard's trap), still lets the
# session's calls through, while bash -n refuses the copy and an agent's call reaches the broken line.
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
judge_with "$planted" 0 "$(call - Write "$(write_input "$repo/src/x.cs")")" 'the session, through the broken copy'
judge_with "$planted" 0 "$(call - mcp__rider__reformat_file "$(reformat_input src/x.cs "$repo")")" 'the session, Rider, through the broken copy'
total=$((total + 1))
printf '%s' "$(call software-engineer Write "$(write_input "$repo/src/x.cs")")" | bash "$planted" >/dev/null 2>&1
if [ "$?" != 2 ]; then
    echo "WRONG: the software engineer's call didn't reach the broken line in the copy"
    wrong=$((wrong + 1))
fi

echo "$total cases, $wrong wrong"
[ "$wrong" -eq 0 ]
