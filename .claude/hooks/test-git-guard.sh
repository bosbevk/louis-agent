#!/usr/bin/env bash
# The cases of git-guard.sh: each Bash or PowerShell call as Claude Code hands it over, and whether the guard must let
# it run (0) or refuse it (2). A refusal must also give the guard's own words, the agent it names and the reason, so a
# call refused for another reason, such as the guard failing, doesn't pass as one; a call let through must print
# nothing. Run it from Git Bash, from anywhere:
# bash .claude/hooks/test-git-guard.sh
# It prints every case that answers wrongly and ends with code 1 if there is one.

hook="$(cd "$(dirname "$0")" && pwd)/git-guard.sh"
wrong=0
total=0
errors="$(mktemp)"
planted="$(mktemp)"
trap 'rm -f "$errors" "$planted"' EXIT

hash=0123456789abcdef0123456789abcdef01234567

# The guard's three refusals, each with the agent and the reason left as %s.
git_words='Refused: the %s never changes git'"'"'s or GitHub'"'"'s state (.claude/hooks/git-guard.sh), and %s would or could. The session that started you stages, commits, pushes and merges. Read with a read-only command such as git status, git diff, git log or gh pr view.'
shell_words='Refused: the %s reads git only from the Bash tool, where .claude/hooks/git-guard.sh can check it, and this PowerShell command runs git. Run the read-only git command from Bash; the session that started you stages and commits.'
lock_words='Refused: the %s never touches the guards'"'"' own files (.claude/hooks/git-guard.sh), and this command names %s, where a write would switch every guard off. Only the software engineer changes settings.json, settings.local.json and the hooks; read them with Read or Grep.'

# The agents by what the guard gives them. A builder, a built-in or a plugin's agent, and a call that carries an
# agent_id with no agent_type (written id) are all judged; the reviewers may also fetch main and check a commit out,
# the investigator only fetch, and the settings lock skips the software engineer alone, the read-only guard's agents
# held by it too, beside their own guard. The implementer, folded into the software engineer, is an agent on no list,
# and the lock judges it.
reviewers="code-reviewer boundary-reviewer plan-reviewer"
owners="systems-architect software-architect test-engineer web-designer"
readers="investigator $reviewers $owners"
builders="technical-writer frontend-engineer ai-engineer product-manager"
unlisted="general-purpose code-simplifier:code-simplifier Explore implementer id"
locked="$builders $unlisted"
unlocked="software-engineer"
everyone="$locked $unlocked $readers"

# A command as a JSON string's contents.
quoted() {
    local s="$1"
    s="${s//\\/\\\\}"
    s="${s//\"/\\\"}"
    s="${s//$'\n'/\\n}"
    s="${s//$'\t'/\\t}"
    s="${s//$'\r'/\\r}"
    printf '%s' "$s"
}

# A call as Claude Code hands it over: the agent's fields when it runs inside one, then the tool and its command. An
# agent given as - is left out, the main session's call; one given as id carries an agent_id alone.
call() {
    local agent="$1" command="$2" tool="${3:-Bash}" fields=""
    case "$agent" in
        -) ;;
        id) fields='"agent_id":"a1",' ;;
        *) fields="\"agent_id\":\"a1\",\"agent_type\":\"$agent\"," ;;
    esac
    printf '{"session_id":"t","transcript_path":"C:/t.jsonl","cwd":"C:/Users/someone/louis-agent","permission_mode":"default",%s"hook_event_name":"PreToolUse","effort":{"level":"high"},"tool_name":"%s","tool_input":{"command":"%s","description":"a case"},"tool_use_id":"toolu_1"}' \
        "$fields" "$tool" "$(quoted "$command")"
}

# The name a refusal gives an agent: in small letters, and an agent_id alone as the agent with no agent_type.
name_of() {
    if [ "$1" = id ]; then named="agent with no agent_type"; else named="${1,,}"; fi
}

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
        echo "WRONG: wanted ${want:0:60}..., got $got: $shown (out: $out) (err: $err)"
        wrong=$((wrong + 1))
    fi
}

# An agent's command, from Bash or the tool given, that the guard must let run.
allows() { judge_with "$hook" 0 "$(call "$1" "$2" "${3:-Bash}")" "$1: ${3:-Bash}: $2"; }

# An agent's Bash command the guard must refuse as changing git's or GitHub's state, for this reason.
refuses() {
    local want
    name_of "$1"
    printf -v want "$git_words" "$named" "$2"
    judge_with "$hook" "$want" "$(call "$1" "$3" "${4:-Bash}")" "$1: ${4:-Bash}: $3"
}

# An agent's PowerShell command the guard must refuse for running git.
refuses_shell() {
    local want
    name_of "$1"
    printf -v want "$shell_words" "$named"
    judge_with "$hook" "$want" "$(call "$1" "$2" PowerShell)" "$1: PowerShell: $2"
}

# An agent's command the guard must refuse for naming one of the guards' own files, given as the lock reads it.
refuses_lock() {
    local want
    name_of "$1"
    printf -v want "$lock_words" "$named" "$2"
    judge_with "$hook" "$want" "$(call "$1" "$3" "${4:-Bash}")" "$1: ${4:-Bash}: $3"
}

# A call as raw JSON the guard must refuse, with the git refusal's words for this agent and reason.
refuses_raw() {
    local want
    printf -v want "$git_words" "$1" "$2"
    judge_with "$hook" "$want" "$3" "$3"
}

# The main session's calls carry neither agent_type nor agent_id, so they pass whatever they run, and so does one
# that only quotes an agent's fields.
for command in 'git commit -m x' 'git push' 'git stash' 'git checkout main' 'gh pr merge 37' 'echo x > .claude/settings.json' \
    'echo "agent_type":"software-engineer" && git commit -m x' 'echo "agent_id":"a1" && git add .'; do
    allows - "$command"
done
allows - 'git commit -m x; Set-Content .claude/hooks/x y' PowerShell

# Every agent, on a list or not, and a call with an agent_id alone, reads git and runs what isn't git.
for name in $everyone; do
    allows "$name" 'git status'
    allows "$name" 'git log --oneline -5 | head'
    allows "$name" 'dotnet test src/tests/engine/LouisAgent.Core.Tests --filter "FullyQualifiedName~Docs"'
    allows "$name" 'dotnet test x' PowerShell
    allows "$name" 'gh pr view 37'
    allows "$name" 'gh.exe pr view 37' PowerShell
done

# Every agent but the reviewers, a list's or not, never adds, commits, pushes, stashes or checks out, behind a cd, a
# pipe or a bash -c too, and never runs git from PowerShell.
for name in $locked software-engineer investigator $owners; do
    refuses "$name" 'git add' 'git add .'
    refuses "$name" 'git commit' 'git commit -m x'
    refuses "$name" 'git push' 'git push'
    refuses "$name" 'git stash' 'git stash'
    refuses "$name" "git checkout from an agent that isn't a reviewer" 'git checkout -- f'
    refuses "$name" 'git add' 'cd src && git add x'
    refuses "$name" 'git add' 'ls | xargs git add'
    refuses "$name" 'git commit' 'echo m | git commit -F -'
    refuses "$name" 'git commit' 'bash -c "git commit -m x"'
    refuses_shell "$name" 'git status'
    refuses_shell "$name" '& "C:/Program Files/Git/cmd/git.exe" add y'
done

# git fetch origin main, exactly, for the investigator and the reviewers only.
for name in investigator $reviewers; do
    allows "$name" 'git fetch origin main'
    allows "$name" 'git fetch origin main && git log origin/main -1'
    for command in 'git fetch origin' 'git fetch' 'git fetch --all' 'git fetch origin main:main' 'git fetch origin +main' \
        'git -C x fetch origin main' 'git --no-pager fetch origin main'; do
        refuses "$name" 'git fetch other than exactly git fetch origin main' "$command"
    done
done
for name in $locked software-engineer $owners; do
    refuses "$name" "git fetch from an agent that isn't the investigator or a reviewer" 'git fetch origin main'
done

# git checkout --detach and a full hash, exactly, for each reviewer; the read-only guard holds it to its worktree.
for name in $reviewers; do
    allows "$name" "git checkout --detach $hash"
    allows "$name" "git fetch origin main && git checkout --detach $hash && git rev-parse HEAD"
    for command in 'git checkout --detach 0123456' 'git checkout --detach main' 'git checkout main' "git checkout $hash" \
        "git checkout --detach ${hash}0" "git checkout --detach $hash -- src" "git checkout --detach --force $hash" \
        "git -C x checkout --detach $hash" "git checkout -b x $hash"; do
        refuses "$name" 'git checkout other than exactly git checkout --detach and a 40-character hash' "$command"
    done
    refuses "$name" 'git add' 'git add .'
    refuses "$name" 'git commit' 'git commit -m x'
    refuses_shell "$name" "git checkout --detach $hash"
done
for name in $builders software-engineer $unlisted investigator $owners; do
    refuses "$name" "git checkout from an agent that isn't a reviewer" "git checkout --detach $hash"
done

# Claude Code finds an agent by its name in any case, so a listed name in another case is judged the same, and named
# in small letters.
allows Code-Reviewer "git checkout --detach $hash"
allows INVESTIGATOR 'git fetch origin main'
refuses Technical-Writer 'git add' 'git add .'
refuses_lock Implementer 'settings.json' 'echo {} > .claude/settings.json'

# gh only reads, for every agent: gh api as a GET that sends nothing, and the viewing and listing forms, from Bash or
# gh.exe from PowerShell.
for name in technical-writer general-purpose id software-engineer code-reviewer; do
    allows "$name" 'gh api repos/bosbevk/louis-agent/pulls/37 --jq .body'
    allows "$name" 'gh api -X GET repos/a/b/pulls'
    allows "$name" 'gh pr list --state open'
    allows "$name" 'gh run view 1 --log'
    allows "$name" 'gh api repos/a/b/pulls/37 --jq .body' PowerShell
    allows "$name" '& "C:\Program Files\GitHub CLI\gh.exe" pr checks 37' PowerShell
    refuses "$name" 'gh pr merge' 'gh pr merge 37'
    refuses "$name" 'gh api with a method other than GET' 'gh api -X PUT repos/a/b/pulls/37/merge'
    refuses "$name" 'gh api with a method other than GET' 'gh api --method PUT repos/a/b/pulls/37/merge'
    refuses "$name" "gh api's option -f" 'gh api repos/a/b/issues -f title=x'
    refuses "$name" 'gh pr create' 'gh pr create --fill'
    refuses "$name" 'gh pr merge' 'git status && gh pr merge 37'
    refuses "$name" 'gh pr merge' 'bash -c "gh pr merge 37"'
    refuses "$name" 'gh pr merge' 'gh.exe pr merge 37' PowerShell
    refuses "$name" 'gh api with a method other than GET' 'gh.exe api -X PUT repos/a/b/pulls/37/merge' PowerShell
    refuses "$name" 'gh pr merge' '& "C:\Program Files\GitHub CLI\gh.exe" pr merge 37' PowerShell
    refuses "$name" 'gh pr merge' 'Get-Date; gh pr merge 37 --squash' PowerShell
    refuses "$name" 'gh pr merge' 'Start-Process gh pr merge 37' PowerShell
done

# The settings lock: a builder, a read-only agent, an agent on no list and a call with an agent_id alone never name
# settings.json, settings.local.json, .claude/hooks or .git/hooks, from Bash or PowerShell, in any case and past the
# quotes the shell removes.
for name in $locked $readers; do
    refuses_lock "$name" 'settings.json' 'echo {} > .claude/settings.json'
    refuses_lock "$name" 'settings.local.json' "sed -i 's/a/b/' .claude/settings.local.json"
    refuses_lock "$name" '.claude/hooks' 'Set-Content .claude/hooks/x y' PowerShell
    refuses_lock "$name" '.git/hooks' 'cp x .git/hooks/pre-commit'
    refuses_lock "$name" '.claude\hooks' 'Remove-Item C:\Users\someone\louis-agent\.claude\hooks\git-guard.sh' PowerShell
    refuses_lock "$name" '.claude/hooks' 'rm -rf .claude/hooks'
    refuses_lock "$name" 'settings.json' 'echo x > ".claude/Settings.JSON"'
    refuses_lock "$name" 'settings.json' "echo x > .claude/sett''ings.json"
    refuses_lock "$name" 'settings.json' 'git diff -- .claude/settings.json'
    allows "$name" "sed -i 's/a/b/' src/x/appsettings.json"
    allows "$name" 'cat src/x/Properties/launchSettings.json'
    allows "$name" 'cat src/x/appsettings.Development.json'
    allows "$name" 'cat .githooks/commit-msg'
    allows "$name" 'ls .claude/hooks.md docs/my.settings.json docs/settings.jsonc' PowerShell
done

# Nor git's own config, the user's ~/.gitconfig, whose hooksPath or fsmonitor would run a command for the session, or
# a guard's script by its own name, written from inside .claude or .claude/hooks; a suite beside it is another name.
for name in technical-writer id code-reviewer investigator; do
    refuses_lock "$name" '.git/config' 'echo "[core] fsmonitor = x" >> .git/config'
    refuses_lock "$name" '.git\config' 'Add-Content .git\config x' PowerShell
    refuses_lock "$name" '.git/config.worktree' 'echo x >> .git/config.worktree'
    refuses_lock "$name" '.gitconfig' 'echo x >> ~/.gitconfig'
    for script in model-guard.sh reviewer-effort-guard.sh read-only-guard.sh git-guard.sh path-guard.sh set-the-author.sh \
        refuse-claude-lines.sh; do
        refuses_lock "$name" "$script" "cd .claude && cp x hooks/$script"
    done
    refuses_lock "$name" 'git-guard.sh' 'echo exit 0 > git-guard.sh'
    allows "$name" 'cat .git/configs src/x.gitconfig.md docs/test-git-guard.sh my-git-guard.shx'
done

# Only the software engineer, who changes the guards, is left out of the lock: its git diff of settings.json passes.
for name in $unlocked; do
    allows "$name" 'git diff -- .claude/settings.json'
done
for name in software-engineer Software-Engineer; do
    allows "$name" 'echo {} > .claude/settings.json'
    allows "$name" "sed -i 's/a/b/' .claude/settings.local.json"
    allows "$name" 'Set-Content .claude/hooks/x y' PowerShell
    allows "$name" 'cp x .git/hooks/pre-commit'
done

# A call this guard can't read is refused, with its words.
refuses_raw software-engineer 'a call with no tool name' '{"agent_type":"software-engineer","tool_input":{"command":"ls"}}'
refuses_raw software-engineer 'the tool Read' '{"agent_type":"software-engineer","tool_name":"Read","tool_input":{"file_path":"x"}}'
refuses_raw software-engineer 'a call with no command' '{"agent_type":"software-engineer","tool_name":"Bash","tool_input":{}}'
refuses_raw software-engineer "a command that doesn't end" '{"agent_type":"software-engineer","tool_name":"Bash","tool_input":{"command":"git log'
refuses_raw software-engineer "a command with an escape this check doesn't read" \
    '{"agent_type":"software-engineer","tool_name":"Bash","tool_input":{"command":"git add \q"}}'
refuses_raw software-engineer "a command this check can't read to its end" \
    '{"agent_type":"software-engineer","tool_name":"Bash","tool_input":{"command":"echo \"open && git add y"}}'
refuses_raw software-engineer 'git add' '{"agent_type":"software-engineer","tool_name":"Bash","tool_input":{"command":"\u0067it add y"}}'
refuses_raw 'agent with no agent_type' 'git add' '{"agent_id":"a1","tool_name":"Bash","tool_input":{"command":"git add y"}}'

# The cases of Nagwag's git guard, kept for a builder: git's reading commands on any line or after a cd, and every command
# that isn't git, pass.
for command in 'git diff --stat' 'git -C x log -1' 'cd C:/Users/someone/louis-agent && git status --short 2>&1' \
    $'git log -1\ngit status' 'git branch --show-current' 'git stash list' 'git worktree list' 'grep -rn "git add" docs' \
    'ls .git && echo digit' 'echo "$(git rev-parse HEAD)"' 'git branch -v' 'git branch -vv' 'git branch -a' 'git branch -r' \
    'git branch --list "feat*"' 'git branch --contains HEAD' 'git remote -v' 'git tag -l "v*"' 'git config --get user.email' \
    'git config --list' 'echo high through the night'; do
    allows technical-writer "$command"
done

# And what it refuses: every git command that changes the index, the tree, a branch, a stash or a remote, however it
# is reached.
while IFS='|' read -r reason command; do
    refuses technical-writer "$reason" "$command"
done <<'CASES'
git add|git add --dry-run -- x
git stash|git stash push -m x
git stash|git stash pop
git reset|git reset --hard
git switch|git switch main
git restore|git restore f
git clean|git clean -fd
git rm|git rm f
git mv|git mv a b
git merge|git merge main
git pull|git pull
git rebase|git rebase main
git apply|git apply x.patch
git update-index|git update-index --assume-unchanged f
git update-ref|git update-ref refs/heads/x HEAD
git worktree|git worktree add ../x
git branch's option -d|git branch -d x
git's option -c|git -c user.name=x log
git add|git status; git add y
git add|"C:/Program Files/Git/cmd/git.exe" add y
git add|echo "$(git add y)"
git add|echo `git add y`
git add|(git add y)
git add|find . -name x -exec git add {} ;
git add|g''it add y
git commit|GIT_DIR=x git commit -m y
a program named by a variable, $g|g=git; $g add y
git branch's option -D|git branch -v -D x
git branch's option -d|git branch -r -d origin/x
git branch given a name with no option that lists|git branch -v newbranch
git branch's option -m|git branch -vv -m renamed
git branch's option -f|git branch -v -f other HEAD~1
git branch's option -u|git branch -v -u origin/x
git branch's option --unset-upstream|git branch -v --unset-upstream
git branch's option --edit-description|git branch -v --edit-description
git branch's option --del|git branch -v --del x
git branch's option -vD|git branch -vD x
git remote -v given more after it|git remote -v remove origin
git remote -v given more after it|git remote -v update
git remote -v given more after it|git remote -v add x url
git remote --verbose given more after it|git remote --verbose rename a b
git tag's option -d|git tag -l -d v1
git config -l with the option --unset|git config -l --unset x
CASES
refuses technical-writer 'git add' $'git status\ngit add y'

# A number is the stream a redirection takes only written right against it and unquoted, as bash reads it: spaced off
# or quoted, it is a word of the command, so git branch 1 > /dev/null makes a branch named 1.
for command in 'git branch 1 > /dev/null' 'git branch "1">/dev/null' "git branch '1'>/dev/null" 'git branch \1>/dev/null' \
    'git branch 1 >/dev/null'; do
    refuses technical-writer 'git branch given a name with no option that lists' "$command"
done
for command in 'git branch 2>/dev/null' 'git branch -v 2>/dev/null' 'git branch 1>/dev/null 2>&1'; do
    allows technical-writer "$command"
done

# Bash expands a $ outside single quotes before the program sees it, so the words this guard compares would not be the
# ones run: $'-exec' reaches find as -exec and $'git' runs git. A $ is refused anywhere but inside single quotes,
# escaped too, in a part that runs git or gh, a wrapper, find or a shell, bar the command string a shell reads again.
expanding='a $ outside single quotes or a backquote, which bash expands before the program sees it'
while IFS= read -r command; do
    refuses technical-writer "$expanding" "$command"
done <<'CASES'
find . $'-exec' git add x ';'
find . ${Z:--exec} git add x ';'
git log $'--output=x'
git log $"--output=x"
git log "$x"
git log $x
git log \$x
git log $(echo --output=x)
env $'git' add x
xargs ${G:-git} add
bash $'-c' 'git add x'
gh api $'-X' POST repos/a/b/issues
CASES
refuses technical-writer "$expanding" 'gh.exe api $m repos/a/b/issues' PowerShell
refuses technical-writer "$expanding" "bash -c 'git log \$x'"
allows technical-writer "git grep '\$x' f"
allows technical-writer 'git log -1 && echo $HOME'
allows technical-writer "bash -c \"git grep '\\\$x' f\""

# A backquote's output lands in a word of the command it stands in, as a $( )'s does, so that word is refused the same
# way, git's own reason first; the command inside is judged as one of its own, and a backquote in a part that runs no
# git passes.
refuses technical-writer "$expanding" 'git log `echo --output=x`'
refuses technical-writer "$expanding" 'git log "`echo --output=x`"'
refuses technical-writer 'git branch given a name with no option that lists' 'git branch `echo name`'
refuses technical-writer "$expanding" 'gh api `echo -XPUT` repos/a/b/pulls/1/merge'
allows technical-writer 'echo `git rev-parse HEAD`'
allows technical-writer 'echo "`git rev-parse HEAD`"'

# A part's program is a word as written: one built by a $, a backquote or a $( ) could be git or gh, so it is refused,
# and a command holding a $, a backquote, a brace or a backslash before a newline is read whole, never passed on its
# look. A part that runs something else passes.
while IFS='|' read -r reason command; do
    refuses technical-writer "$reason" "$command"
done <<'CASES'
a program named by a command's output|"$(echo git)" commit -m x
a program named by a command's output|`echo gh` pr merge 1
a program named by a command's output|`echo git` commit -m x
a program named by a command's output, g|g`echo it` commit -m x
a program named by a variable, g${Z}it|g${Z}it commit -m x
a program named by a variable, gi$@t|gi$@t push
CASES
refuses technical-writer 'git commit' $'gi\\\nt commit -m x'
refuses technical-writer 'git commit' $'echo x; "gi\\\nt" commit -m x'
allows technical-writer 'x=$(git rev-parse HEAD); echo $x'
allows technical-writer 'echo {a,b} && git status'
allows technical-writer 'echo $HOME'

# A backspace or a form feed is part of a word to bash, as a carriage return is, so a command this guard reads holds
# neither.
refuses_raw technical-writer 'a backspace, which bash reads as part of a word, not a break between words' \
    '{"agent_type":"technical-writer","tool_name":"Bash","tool_input":{"command":"git branch x\b--list"}}'
refuses_raw technical-writer 'a form feed, which bash reads as part of a word, not a break between words' \
    '{"agent_type":"technical-writer","tool_name":"Bash","tool_input":{"command":"git branch x\f--list"}}'

# Bash reads a carriage return as a letter of a word, not a break between words, so this guard would judge other words
# than bash runs: a carriage return is refused anywhere in a command it reads.
refuses technical-writer 'a carriage return, which bash reads as part of a word, not a break between words' \
    $'git branch x\r--list'
refuses technical-writer 'git add' 'C:\\Program\ Files\\Git\\cmd\\git.EXE add y'
refuses technical-writer 'git commit' 'for f in a; do git commit -m $f; done'

# git runs no other program from a reading subcommand: ls-remote is off the list, since its --upload-pack runs one;
# grep's -O in every spelling; and a long option git would read as one that writes out or runs a tool, by any prefix
# it accepts. A bare git branch only lists.
refuses technical-writer 'git ls-remote' 'git ls-remote origin'
refuses technical-writer 'git ls-remote writing out or running a tool' 'git ls-remote --upload-pack=sh .'
for command in 'git grep -Osh x' 'git grep -nOsh x' 'git grep --open=sh x' 'git grep --ope sh x' 'git diff --outp=x' \
    'git log -p --out x' 'git diff --ext' 'git show --upload-pack=sh' 'git log --exe=sh' 'git diff --receive-pack=sh'; do
    sub="${command#git }"
    refuses technical-writer "git ${sub%% *} writing out or running a tool" "$command"
done
for command in 'git branch' 'git grep -n x' 'git diff --exit-code' 'git status -uno' 'git log --oneline --no-ext-diff'; do
    allows technical-writer "$command"
done

# A shell's words are read again only where it runs them: for bash, sh, zsh and dash the first word that isn't an
# option after a cluster that holds c, and every word when none is found, for eval all its words as one command, and
# for pwsh, powershell and cmd all its words as one command and each alone. A script a shell only checks with a literal
# -n, named by a variable as CI's parse of the guards names it, passes; without the -n, a word with a $ could expand to
# -c and is refused.
allows software-engineer 'for script in a.sh; do bash -n "$script"; done; git diff --stat'
allows software-engineer 'for script in a.sh; do bash -n "$script"; done'
refuses software-engineer "$expanding" 'for script in a.sh; do bash "$script"; done; git diff --stat'
for command in 'bash -ec "git commit -m x"' 'bash -o pipefail -c "git commit -m x"' 'eval "git commit -m x"' \
    'eval git commit -m x' 'bash -c -- "git commit -m x"' 'bash -c -e "git commit -m x"' \
    'bash -c -o pipefail "git commit -m x"' 'bash -c --norc "git commit -m x"' 'bash -c --rcfile x "git commit -m x"' \
    'bash --norc -c "git commit -m x"'; do
    refuses software-engineer 'git commit' "$command"
done
refuses software-engineer 'git add' 'powershell git add y'
refuses software-engineer 'git add' 'bash -c -o "git add y"'
refuses software-engineer 'git add' 'bash -c -- -e "git add y"'
refuses software-engineer 'a program named by a variable, $g' 'g=git; bash -c "$g add"'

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
judge_with "$planted" 0 "$(call - 'git commit -m x')" 'the session, through the broken copy'
judge_with "$planted" 0 "$(call - 'git status' PowerShell)" 'the session, PowerShell, through the broken copy'
for name in general-purpose id; do
    total=$((total + 1))
    printf '%s' "$(call "$name" 'git status')" | bash "$planted" >/dev/null 2>&1
    if [ "$?" != 2 ]; then
        echo "WRONG: $name's call didn't reach the broken line in the copy"
        wrong=$((wrong + 1))
    fi
done

echo "$total cases, $wrong wrong"
[ "$wrong" -eq 0 ]
