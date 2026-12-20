#!/usr/bin/env bash
# Runs before every command of Claude Code's Bash and PowerShell tools (.claude/settings.json, PreToolUse), a command
# the Monitor tool starts too, and judges every subagent's: a call that carries an agent_type, whatever agent it names,
# on a list or not, and a call that carries an agent_id with no agent_type, as a fork's might. The main session's call
# carries neither, and passes at the first check. Claude can't start a fork of its own, since settings.json's
# permissions deny Agent(fork). Claude Code resolves an agent's name without regard to case, so the guard does too.
# Copied from Nagwag's .claude/hooks/implementer-git-read-only.sh at commit caadab6, for every agent, with the
# read-only guard's git and gh checks and the settings lock.
#
# Only the session that started an agent stages, commits, pushes and merges. The agents' own words already say so;
# this guard holds it whether they read them or not. A command that runs git, on any line or after any cd, &&, ;, |,
# $( or bash -c, passes only when git's subcommand reads, from the list check_git holds below, a copy of the read-only
# guard's (read-only-guard.sh). Two forms join it, each exactly: git fetch origin main for the investigator and the
# reviewers, and git checkout --detach and a full hash for a reviewer, whose read-only guard holds it to its own
# worktree. After branch, tag, remote or config every word is checked against that subcommand's reading forms. A
# command that runs gh, from Bash or gh.exe from PowerShell, passes only as a gh api GET that sends nothing or one of
# gh's viewing and listing forms (check_gh, the read-only guard's too), so no agent merges. So the words judged are the
# ones run: a command that holds a $, a backquote, a brace or a backslash before a newline is read even when it doesn't
# spell git or gh; a command this guard reads may hold no carriage return, backspace or form feed; every part's program
# is a word as written, never one built by a $, a backquote or a $( ); and a part that runs git or gh, a wrapper, find
# or a shell holds no $ outside single quotes and no backquote's output, bar the command string a shell reads again and
# the words after a shell's literal -n. Every other command, such as dotnet, passes. A PowerShell command that runs git
# is refused, since git is read from Bash, where this guard can parse it.
#
# The settings lock: for every agent but the software engineer, who changes the guards, the read-only guard's agents
# too, beside the guard that refuses their writes, a command that names settings.json or settings.local.json, a guard's
# script or one of the two other hooks settings.json runs, git's config or the user's .gitconfig, each as a whole file
# name, or a path under .claude/hooks or .git/hooks, is refused, from Bash or PowerShell, since a write there would
# switch every guard off at once, or have git run a command for the session. appsettings.json, launchSettings.json and
# a guard's suite, test-git-guard.sh, are other names, and pass; a reader reads the guards with Read or Grep.
#
# It stops an honest slip, not a command built to hide git: a name spelt in an escape this doesn't read, text piped
# into a shell, a script file the agent wrote, and for the lock a glob such as .claude/sett* or a program that writes
# the file all get past it. A git word in a heredoc's body is read as a command, so such a heredoc is refused too.
# It decodes a command a character at a time, so a subagent's command over about 80 KB (55 KB when it runs git) runs
# past its 10-second timeout and is refused with Claude Code's timeout, not the guard's words.
#
# Claude Code hands the call over as JSON on standard input, and blocks it only when the guard ends with code 2, or
# with any other failure under onFailure "block". So every path out of this script that isn't a clear pass ends with
# code 2. Its cases are in test-git-guard.sh beside it.

# A call with neither agent_type nor agent_id, the main session's, passes here, before anything else, with bash's own
# built-ins alone, so a mistake further down never refuses the session's own commands. Each key is matched as JSON
# writes it, so a command's own text, whose quotes arrive escaped, can't pose as it.
IFS= read -r -N 2147483647 raw
[[ "$raw" == *\"agent_type\"* || "$raw" == *\"agent_id\"* ]] || exit 0

# The agent, in small letters; a call with an agent_id alone is judged as an agent with no name.
agent="agent with no agent_type"
if [[ "$raw" =~ \"agent_type\"[[:space:]]*:[[:space:]]*\"([^\"]*)\" ]]; then agent="${BASH_REMATCH[1],,}"; fi

trap 'echo "Refused: the git check of the $agent failed to run (.claude/hooks/git-guard.sh), so the command is refused." >&2; exit 2' ERR
set -o pipefail
LC_ALL=C

# The agents the settings lock doesn't judge, then the ones that may fetch main and the ones that may check a commit
# out, as the read-only guard's, each on one line.
unlocked="software-engineer"
fetchers="investigator code-reviewer boundary-reviewer plan-reviewer"
checkers="code-reviewer boundary-reviewer plan-reviewer"

# Says whether the agent is one of a list's, by its whole name.
listed() { [[ "$agent" =~ ^(${1// /|})$ ]]; }

refuse() {
    echo "Refused: the $agent never changes git's or GitHub's state (.claude/hooks/git-guard.sh), and $1 would or could. The session that started you stages, commits, pushes and merges. Read with a read-only command such as git status, git diff, git log or gh pr view." >&2
    exit 2
}

lock() {
    echo "Refused: the $agent never touches the guards' own files (.claude/hooks/git-guard.sh), and this command names $1, where a write would switch every guard off. Only the software engineer changes settings.json, settings.local.json and the hooks; read them with Read or Grep." >&2
    exit 2
}

# The tool's name, then the command's JSON string, decoded. An escape this can't read is refused.
[[ "$raw" =~ \"tool_name\"[[:space:]]*:[[:space:]]*\"([^\"]*)\" ]] || refuse "a call with no tool name"
tool="${BASH_REMATCH[1]}"
case "$tool" in Bash | PowerShell) ;; *) refuse "the tool $tool" ;; esac
[[ "$raw" =~ \"command\"[[:space:]]*:[[:space:]]*\" ]] || refuse "a call with no command"
rest="${raw#*\"command\"}"
rest="${rest#*\"}"
command=""
i=0
while :; do
    c="${rest:i:1}"
    [ -n "$c" ] || refuse "a command that doesn't end"
    if [ "$c" = '"' ]; then break; fi
    if [ "$c" = '\' ]; then
        i=$((i + 1))
        case "${rest:i:1}" in
            '"') command+='"' ;;
            '\') command+='\' ;;
            '/') command+='/' ;;
            n) command+=$'\n' ;;
            t) command+=$'\t' ;;
            r) command+=$'\r' ;;
            b) command+=$'\b' ;;
            f) command+=$'\f' ;;
            u)
                # A letter below 128 is decoded, so g is still a g; anything above can't spell git.
                hex="${rest:i+1:4}"
                [[ "$hex" =~ ^[0-9a-fA-F]{4}$ ]] || refuse "a command with an escape this check doesn't read"
                if [[ "$hex" =~ ^00[1-7] ]]; then
                    printf -v ch '%b' "\\x${hex:2:2}"; command+="$ch"
                else
                    command+='?'
                fi
                i=$((i + 4)) ;;
            *) refuse "a command with an escape this check doesn't read" ;;
        esac
    else
        command+="$c"
    fi
    i=$((i + 1))
done

# The settings lock reads the command past the quotes the shell removes, in small letters, since Windows finds a file
# by its name in any case.
if ! listed "$unlocked"; then
    text="${command,,}"
    text="${text//[\"\'\`]/}"
    guarded='(^|[^a-z0-9_.-])(settings\.json|settings\.local\.json|\.claude[/\\]+hooks|\.git[/\\]+hooks|\.git[/\\]+config(\.worktree)?|\.gitconfig|model-guard\.sh|reviewer-effort-guard\.sh|read-only-guard\.sh|git-guard\.sh|path-guard\.sh|set-the-author\.sh|refuse-claude-lines\.sh)([^a-z0-9_.-]|$)'
    if [[ "$text" =~ $guarded ]]; then lock "${BASH_REMATCH[2]}"; fi
fi

if [ "$tool" = PowerShell ] && [[ "${command,,}" =~ (^|[^a-z0-9_.-])git(\.exe)?([^a-z0-9_.-]|$) ]]; then
    echo "Refused: the $agent reads git only from the Bash tool, where .claude/hooks/git-guard.sh can check it, and this PowerShell command runs git. Run the read-only git command from Bash; the session that started you stages and commits." >&2
    exit 2
fi

# A command that can't spell git, even split by quotes or backslashes, and names no gh, passes before any parsing,
# unless it holds a $, a backquote, a brace or a backslash before a newline, any of which could build either name.
gitish="g[\"'\\\\]*i[\"'\\\\]*t"
ghish="(^|[^a-z0-9_.-])g[\"'\\\\]*h(\\.exe)?([^a-z0-9_.-]|\$)"
builds='[$`{]'
if [ "$tool" = PowerShell ]; then
    [[ "${command,,}" =~ $ghish ]] || exit 0
elif ! [[ "${command,,}" =~ $gitish || "${command,,}" =~ $ghish || "$command" =~ $builds ]] &&
    [[ "$command" != *$'\\\n'* ]]; then
    exit 0
fi

# A command this guard reads holds no carriage return, backspace or form feed, which bash keeps inside a word, so the
# words this guard would split would not be bash's.
case "$command" in
    *$'\r'*) refuse "a carriage return, which bash reads as part of a word, not a break between words" ;;
    *$'\b'*) refuse "a backspace, which bash reads as part of a word, not a break between words" ;;
    *$'\f'*) refuse "a form feed, which bash reads as part of a word, not a break between words" ;;
esac

# The reason a part is refused for a $ outside single quotes or a backquote: bash expands either before the program
# sees it, so the words judged would not be the ones run.
expands="a \$ outside single quotes or a backquote, which bash expands before the program sees it"

# Split a command into words and operators, the way the shell does: quotes keep their contents together, and a
# $( ), a backquote or a ( ) starts a command of its own, so it ends the one before as a ; does. PowerShell's escape
# is the backquote, and a backslash is a letter of a path, so a PowerShell command is split with those. quoted says
# whether the word being read has a quote or an escape in it, and expanding whether it has a $ outside single quotes,
# escaped too, or a backquote's output, which lands in it as a $( )'s does; expanded holds that for each token.
cut() { flush; tokens+=(";"); kinds+=(o); expanded+=(false); }
flush() {
    if $have; then tokens+=("$word"); kinds+=(w); expanded+=("$expanding"); fi
    word=""; have=false; quoted=false; expanding=false
}
tokenize() {
    local s="$1" n=${#1} k=0 quote="" stack="" c op ps=false
    [ "$tool" != PowerShell ] || ps=true
    tokens=(); kinds=(); expanded=(); word=""; have=false; quoted=false; expanding=false
    while [ $k -lt $n ]; do
        c="${s:k:1}"
        if [ "$quote" != "'" ] && [[ "$c" = '$' || "$c${s:k+1:1}" = '\$' || "$c${s:k+1:1}" = '`$' ]]; then
            expanding=true
        fi
        # Bash drops a backslash before a newline outside single quotes, joining the two lines' words.
        if ! $ps && [ "$quote" != "'" ] && [ "$c${s:k+1:1}" = $'\\\n' ]; then k=$((k + 2)); continue; fi
        if [ "$quote" = "'" ]; then
            if [ "$c" = "'" ]; then quote=""; else word+="$c"; fi
        elif $ps && [ "$c" = '`' ]; then
            k=$((k + 1)); word+="${s:k:1}"; have=true; quoted=true
        elif $ps && [ "$c" = '\' ]; then
            word+="$c"; have=true
        elif [ "$quote" = '"' ]; then
            if [ "$c" = '"' ]; then
                quote=""
            elif [ "$c" = '\' ] && [ $((k + 1)) -lt $n ]; then
                k=$((k + 1)); word+="${s:k:1}"
            elif [ "$c" = '`' ]; then
                expanding=true; cut; stack+="B"; quote=""
            elif [ "$c" = '$' ] && [ "${s:k+1:1}" = '(' ]; then
                k=$((k + 1)); cut; stack+="P"; quote=""
            else
                word+="$c"
            fi
        else
            case "$c" in
                "'" | '"') quote="$c"; have=true; quoted=true ;;
                '\') k=$((k + 1)); word+="${s:k:1}"; have=true; quoted=true ;;
                ' ' | $'\t') flush ;;
                $'\n') cut ;;
                '(') cut; stack+="u" ;;
                ')')
                    cut
                    if [ "${stack: -1}" = P ]; then quote='"'; fi
                    stack="${stack%?}" ;;
                '`')
                    case "${stack: -1}" in
                        B) cut; stack="${stack%?}"; quote='"' ;;
                        b) cut; stack="${stack%?}" ;;
                        *) expanding=true; have=true; cut; stack+="b" ;;
                    esac ;;
                ';' | '|' | '&' | '<' | '>')
                    # A digit written right against >, unquoted, is the stream the redirection takes, as in
                    # 2>/dev/null, so it goes into the operator; spaced off or quoted, as in 1 > x, it stays a word.
                    op=""
                    if [ "$c" = '>' ] && ! $quoted && [[ "$word" =~ ^[0-9]$ ]]; then op="$word"; have=false; fi
                    flush
                    op+="$c"
                    while [ $((k + 1)) -lt $n ] && [[ "${s:k+1:1}" == [\;\|\&\<\>] ]]; do
                        k=$((k + 1)); op+="${s:k:1}"
                    done
                    tokens+=("$op"); kinds+=(o); expanded+=(false) ;;
                *) word+="$c"; have=true ;;
            esac
        fi
        k=$((k + 1))
    done
    [ -z "$quote" ] && [ -z "$stack" ] || refuse "a command this check can't read to its end"
    flush
}

# A program's name as it runs: its last path part, in lower case, without .exe.
name_of() { name="${1//\\//}"; name="${name##*/}"; name="${name,,}"; name="${name%.exe}"; }

# git's options and subcommands that only read: a copy of read-only-guard.sh's writes_out, check_git, check_fetch and
# check_listing, their message aside, kept identical so both guards let the same git commands through.

# Says whether a word after git's subcommand writes out or runs a tool: -O in any short cluster, its command stuck on or
# not, or a long option git would read as --output, --open-files-in-pager, --ext-diff, --upload-pack, --receive-pack or
# --exec, since git takes a long option by any prefix of its name.
writes_out() {
    local name="${1%%=*}" long
    case "$1" in
        --?*)
            for long in output open-files-in-pager ext-diff upload-pack receive-pack exec; do
                [[ "$long" != "${name#--}"* ]] || return 0
            done ;;
        -[!-]*) [[ "$1" != *O* ]] || return 0 ;;
    esac
    return 1
}

check_git() {
    local -a a=("$@")
    local k=0 sub
    while [ $k -lt ${#a[@]} ] && [[ "${a[k]}" == -* ]]; do
        case "${a[k]}" in
            -C) k=$((k + 2)) ;;
            --no-pager | -P) k=$((k + 1)) ;;
            *) refuse "git's option ${a[k]}" ;;
        esac
    done
    [ $k -lt ${#a[@]} ] || refuse "git with no subcommand"
    sub="${a[k]}"
    local -a o=("${a[@]:k+1}")
    local x
    for x in "${o[@]}"; do
        if writes_out "$x"; then refuse "git $sub writing out or running a tool"; fi
    done
    case "$sub" in
        log | show | diff | status | grep | ls-files | ls-tree | rev-parse | rev-list | blame | cat-file | \
            merge-base | describe | shortlog | for-each-ref | name-rev | show-ref | whatchanged) return 0 ;;
        fetch) check_fetch "$k" "${o[@]}"; return 0 ;;
        checkout) check_checkout "$k" "${o[@]}"; return 0 ;;
    esac
    local first="${o[0]:-}"
    case "$sub:$first" in
        worktree:list | stash:list) return 0 ;;
        branch:* | tag:*) check_listing "$sub" "${o[@]}"; return 0 ;;
        remote:-v | remote:--verbose) [ ${#o[@]} -eq 1 ] || refuse "git remote $first given more after it"; return 0 ;;
        config:--get | config:--get-all | config:--get-regexp | config:--list | config:-l)
            for x in "${o[@]:1}"; do [[ "$x" != -* ]] || refuse "git config $first with the option $x"; done
            return 0 ;;
    esac
    refuse "git $sub"
}

# git fetch only as exactly git fetch origin main, with no option of git's before it, and only for the investigator
# and the reviewers, who read the change against main.
check_fetch() {
    local options="$1"
    shift
    listed "$fetchers" || refuse "git fetch from an agent that isn't the investigator or a reviewer"
    [ "$options" -eq 0 ] && [ $# -eq 2 ] && [ "$1" = origin ] && [ "$2" = main ] ||
        refuse "git fetch other than exactly git fetch origin main"
}

# git checkout only as exactly git checkout --detach and a full hash, with no option of git's before it, for a
# reviewer; the read-only guard holds it to the reviewer's own worktree.
check_checkout() {
    local options="$1"
    shift
    listed "$checkers" || refuse "git checkout from an agent that isn't a reviewer"
    [ "$options" -eq 0 ] && [ $# -eq 2 ] && [ "$1" = --detach ] && [[ "$2" =~ ^[0-9a-fA-F]{40}$ ]] ||
        refuse "git checkout other than exactly git checkout --detach and a 40-character hash"
}

# git branch or git tag only when it lists: every word one of its listing options, the commit or object after
# --contains, --merged or --points-at, and a name only as a pattern beside an option that makes git list.
check_listing() {
    local sub="$1" k lists=false named=false
    local -a w=("${@:2}")
    for ((k = 0; k < ${#w[@]}; k++)); do
        case "$sub:${w[k]}" in
            branch:-v | branch:-vv | branch:-a | branch:-r | branch:--show-current) ;;
            branch:--list | branch:-l | tag:--list | tag:-l) lists=true ;;
            branch:--contains | branch:--merged | tag:--contains | tag:--points-at)
                lists=true
                k=$((k + 1))
                [[ "${w[k]:-}" != -* ]] || refuse "git $sub ${w[k - 1]} given ${w[k]}" ;;
            branch:-* | tag:-*) refuse "git $sub's option ${w[k]}" ;;
            *) named=true ;;
        esac
    done
    if $named && ! $lists; then refuse "git $sub given a name with no option that lists"; fi
    return 0
}

# gh only as a GET of gh api that sends nothing, or one of gh's viewing and listing forms: read-only-guard.sh's
# check_gh, its message aside.
check_gh() {
    local -a a=("$@")
    [ ${#a[@]} -gt 0 ] || refuse "gh with no command"
    if [ "${a[0]}" = "api" ]; then
        # Only these options, so a call stays a GET that sends nothing: no field, no input, no header, no other method.
        local k
        for ((k = 1; k < ${#a[@]}; k++)); do
            case "${a[k]}" in
                -q | --jq | -t | --template | --cache) k=$((k + 1)) ;;
                --paginate | --slurp | -i | --include | --silent | --verbose) ;;
                -X | --method) k=$((k + 1)); [ "${a[k]:-}" = "GET" ] || refuse "gh api with a method other than GET" ;;
                -*) refuse "gh api's option ${a[k]}" ;;
            esac
        done
        return 0
    fi
    case "${a[0]}:${a[1]:-}" in
        pr:view | pr:list | pr:diff | pr:checks | issue:view | issue:list | run:view | run:list | repo:view | \
            release:view | release:list | search:*) return 0 ;;
    esac
    refuse "gh ${a[0]} ${a[1]:-}"
}

# Says whether any word of the part being judged, in marks, has a $ outside single quotes.
any_expanding() {
    local x
    for x in "${marks[@]}"; do if $x; then return 0; fi; done
    return 1
}

# One command from Bash: past its assignments and the shell's keywords, git and gh are judged, a wrapper's git or gh
# found, and what a shell runs read again as a command of its own: bash's command string, eval's words as one
# command, and PowerShell's or cmd's words as one command and each alone, since their options are many. A part that
# runs git or gh, a wrapper, find or a shell is refused for any word with a $ outside single quotes, but the command
# string a shell reads again, whose own words are judged when it is; marks holds that for each word.
check_segment() {
    local -a w=("$@") m=("${marks[@]}")
    local k j string=-1
    while [ ${#w[@]} -gt 0 ]; do
        case "${w[0]}" in
            if | then | else | elif | do | while | until | '!' | '{' | '}' | time) w=("${w[@]:1}"); m=("${m[@]:1}") ;;
            *)
                if [[ "${w[0]}" =~ ^[A-Za-z_][A-Za-z0-9_]*= ]]; then w=("${w[@]:1}"); m=("${m[@]:1}"); else break; fi ;;
        esac
    done
    [ ${#w[@]} -gt 0 ] || return 0
    [[ "${w[0]}" != *'$'* ]] || refuse "a program named by a variable, ${w[0]}"
    [ -n "${w[0]}" ] && ! ${m[0]} || refuse "a program named by a command's output${w[0]:+, ${w[0]}}"
    name_of "${w[0]}"
    case "$name" in
        git) check_git "${w[@]:1}"; if any_expanding; then refuse "$expands"; fi ;;
        gh) check_gh "${w[@]:1}"; if any_expanding; then refuse "$expands"; fi ;;
        env | command | exec | nohup | xargs | sudo | nice | timeout | builtin | stdbuf | watch)
            for ((k = 1; k < ${#w[@]}; k++)); do
                name_of "${w[k]}"
                case "$name" in
                    git) check_git "${w[@]:k+1}"; break ;;
                    gh) check_gh "${w[@]:k+1}"; break ;;
                esac
            done
            if any_expanding; then refuse "$expands"; fi ;;
        find)
            if any_expanding; then refuse "$expands"; fi
            for ((k = 1; k + 1 < ${#w[@]}; k++)); do
                case "${w[k]}" in -exec | -execdir | -ok | -okdir) queue+=("${w[*]:k+1}") ;; esac
            done ;;
        bash | sh | zsh | dash)
            # Only the command string runs: after an option cluster that holds c, as -c, -ec or -Cc, the first word
            # that isn't an option, past other clusters, long options, the argument of -o, -O, --rcfile or
            # --init-file, and --. A script's name or a bash -n's file is no command of its own. When no such word
            # is found, or the one found starts as an option would, every word is read again, as nothing is passed
            # unread.
            for ((k = 1; k < ${#w[@]}; k++)); do
                [[ "${w[k]}" =~ ^-[A-Za-z]*c[A-Za-z]*$ ]] || continue
                for ((j = k + 1; j < ${#w[@]}; j++)); do
                    case "${w[j]}" in
                        --) j=$((j + 1)); break ;;
                        -o | +o | -O | +O | --rcfile | --init-file) j=$((j + 1)) ;;
                        --* | [-+][A-Za-z]*) ;;
                        *) break ;;
                    esac
                done
                if [ $j -lt ${#w[@]} ] && [[ "${w[j]}" != [-+]* ]]; then
                    queue+=("${w[j]}")
                    string=$j
                else
                    queue+=("${w[@]:1}")
                fi
            done
            # A shell given a literal -n, as -n or -en, before any word with a $ only checks a script's syntax and
            # runs none of it, as CI's parse of the guards does, so the words after it pass.
            local checks=false
            for ((k = 1; k < ${#w[@]}; k++)); do
                if ${m[k]} && [ $k -ne $string ] && ! $checks; then refuse "$expands"; fi
                if ! ${m[k]} && [[ "${w[k]}" =~ ^-[A-Za-z]*n[A-Za-z]*$ && "${w[k]}" != *c* ]]; then checks=true; fi
            done ;;
        eval) queue+=("${w[*]:1}") ;;
        pwsh | powershell | cmd) queue+=("${w[*]:1}" "${w[@]:1}") ;;
    esac
    return 0
}

# One command from PowerShell, which runs no git here: gh named anywhere in it, as Start-Process or a script block
# would run it, is judged with the words after it, and refused for any word with a $ outside single quotes.
check_shell_segment() {
    local -a w=("$@")
    local k
    for ((k = 0; k < ${#w[@]}; k++)); do
        name_of "${w[k]}"
        if [ "$name" = gh ]; then
            check_gh "${w[@]:k+1}"
            if any_expanding; then refuse "$expands"; fi
            return 0
        fi
    done
    return 0
}

queue=("$command")
for ((q = 0; q < ${#queue[@]}; q++)); do
    tokenize "${queue[q]}"
    segment=()
    marks=()
    for ((t = 0; t < ${#tokens[@]}; t++)); do
        tok="${tokens[t]}"
        if [ "${kinds[t]}" = w ]; then
            segment+=("$tok")
            marks+=("${expanded[t]}")
        elif [[ "$tok" == *'>'* || "$tok" == *'<'* ]]; then
            # A redirection's target is a file, not a word of the command.
            if [ "${kinds[t+1]:-}" = w ]; then t=$((t + 1)); fi
        else
            if [ "$tool" = PowerShell ]; then check_shell_segment "${segment[@]}"; else check_segment "${segment[@]}"; fi
            segment=()
            marks=()
        fi
    done
    if [ "$tool" = PowerShell ]; then check_shell_segment "${segment[@]}"; else check_segment "${segment[@]}"; fi
done
exit 0
