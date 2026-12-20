#!/usr/bin/env bash
# Runs before every command of Claude Code's Bash and PowerShell tools (.claude/settings.json, PreToolUse), and acts
# only on the commands of the agents in the list judged, below: the investigator, the code, boundary and plan
# reviewers, both architects, the test engineer and the web designer. A subagent's call carries its agent_type, and
# every other call passes at the first checks. Claude Code resolves an agent's name without regard to case, so the
# guard does too.
# Copied from Nagwag's .claude/hooks/investigator-read-only.sh at commit caadab6, with louis-agent's list and its
# narrow allow-list.
#
# These agents hold no Write or Edit, but a shell command can still write, so this guard judges every command before
# it runs. A command passes only when each of its parts is a program on the read list below, named by its bare name and
# never a path, used in a way that reads: a program that could write takes only the options listed for it, each spelt
# whole. So the words judged are the ones run, outside single quotes a command may hold only letters, digits, spaces,
# tabs, _ . / : = @ % + , -, the quotes and the operators this guard reads, and a backslash before one of those (inside
# double quotes, only before a double quote): a $, which bash expands first, a brace, a glob, a tilde, a comment, a
# backslash before a newline and any other character are refused, as is a carriage return, which bash keeps inside a
# word, anywhere in the command. The one place they may write is strictly
# under the scratchpad the call names in scratchpad_dir, for a page or a data sheet they download, by a path with
# nothing in it the shell would expand. Beside reading, a narrow list: exactly git fetch origin main, for the
# investigator and the reviewers; dotnet build and dotnet test with only the options that narrow or quieten them and a
# project inside the repository, and dotnet format only to verify; exactly git checkout --detach and a full hash, for a
# reviewer, from its own worktree under .claude/worktrees/, which git must read as a linked worktree of the project's
# repository with that folder its top; docker ps and docker volume ls. No other code runs: no interpreter, no probe. A
# part that sets GIT_DIR or GIT_WORK_TREE, on the line or through env or export, is refused as every assignment and
# those programs are, and a cd beside a checkout or a dotnet command is refused, since either could take it out of its
# folder.
#
# Claude Code hands the call over as JSON on standard input, and blocks it only when the guard ends with code 2, or
# with any other failure under onFailure "block". So every path out of this script that isn't a clear pass ends with
# code 2. Its cases are in test-read-only-guard.sh beside it. It decodes and splits a command a character at a time,
# so a judged agent's command over about 60 KB runs past its 10-second timeout and is refused with Claude Code's
# timeout rather than this guard's words.

# A call with no agent_type, the main session's, passes here, before anything else, with bash's own built-ins alone,
# so a mistake further down never refuses the session's own commands. The key is matched as JSON writes it, so a
# command's own text, whose quotes arrive escaped, can't pose as it.
IFS= read -r -N 2147483647 raw
[[ "$raw" == *\"agent_type\"* ]] || exit 0

# The agents this guard judges, on one line.
judged="investigator code-reviewer boundary-reviewer plan-reviewer systems-architect software-architect test-engineer web-designer"

# Only a judged agent's calls are judged, its name in any case of its letters and matched as JSON writes it.
shopt -s nocasematch
[[ "$raw" =~ \"agent_type\"[[:space:]]*:[[:space:]]*\"(${judged// /|})\" ]] || exit 0
shopt -u nocasematch
agent="${BASH_REMATCH[1],,}"

trap 'echo "Refused: the read-only check of the $agent failed to run (.claude/hooks/read-only-guard.sh), so the command is refused." >&2; exit 2' ERR
set -o pipefail
LC_ALL=C

# Among them, the agents that may fetch main, and the ones that may check a commit out in their own worktree.
fetchers="investigator code-reviewer boundary-reviewer plan-reviewer"
checkers="code-reviewer boundary-reviewer plan-reviewer"

refuse() {
    echo "Refused: the $agent only reads (.claude/hooks/read-only-guard.sh), and $1 could change something. Read with Read, Grep or a read-only git command; a download goes only into the scratchpad your brief names; a probe that runs code is named in your report for the session to run." >&2
    exit 2
}

# The tool's name, then the command's JSON string, decoded. An escape this can't read is refused.
[[ "$raw" =~ \"tool_name\"[[:space:]]*:[[:space:]]*\"([^\"]*)\" ]] || refuse "a call with no tool name"
[ "${BASH_REMATCH[1]}" = "Bash" ] || refuse "the tool ${BASH_REMATCH[1]}"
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
            *) refuse "a command with an escape this check doesn't read" ;;
        esac
    else
        command+="$c"
    fi
    i=$((i + 1))
done

# Nothing that runs a second command inside the first, or writes from a heredoc.
case "$command" in
    *'`'* | *'$('* | *'<('* | *'>('*) refuse "a command or process substitution" ;;
esac
heredoc="${command//<<</}"
[[ "$heredoc" != *'<<'* ]] || refuse "a heredoc"

# Nor a carriage return, which bash keeps inside a word, so the words this check would split would not be bash's.
[[ "$command" != *$'\r'* ]] || refuse "a carriage return, which bash reads as part of a word, not a break between words"

# Split the command into words and operators, the way the shell does: quotes keep their contents together, and quoted
# says whether the word being read has a quote or a backslash in it. A $ is refused anywhere but inside single quotes,
# escaped too: bash expands it before the program sees it, so the words judged here would not be the ones run.
expands="a \$ outside single quotes, which bash expands before the program sees it"

# Outside single quotes only the characters bash passes on as written may stand, so the words judged are the ones run:
# a letter or a digit, a space or a tab, one of _ . / : = @ % + , -, and the quotes and operators this split reads
# itself. Unquoted, a backslash may come before one of those, and a newline ends a command; inside double quotes, where
# bash keeps a backslash before anything else, a backslash may come only before a double quote. Any other character,
# such as a brace, a glob, a tilde, a comment or a backslash before a newline, which bash may rewrite, is refused.
plain() { [[ "$1" == [A-Za-z0-9_./:=@%+,-] || "$1" = ' ' || "$1" = $'\t' ]]; }
read_here() { [[ "$1" == [\;\|\&\<\>\(\)\"\'] ]]; }
character_name() {
    case "$1" in
        '') named="the end of the command" ;;
        $'\n') named="a newline" ;;
        *) named="the character $1" ;;
    esac
}
check_character() {
    local c="$1" next="$2"
    if [ "$c" = '\' ]; then
        if [ "$quote" = '"' ] && [ "$next" = '"' ]; then return 0; fi
        if [ "$quote" != '"' ] && { plain "$next" || read_here "$next"; }; then return 0; fi
        character_name "$next"
        refuse "a backslash before $named outside single quotes, which bash may rewrite before the program sees it"
    fi
    if plain "$c" || read_here "$c"; then return 0; fi
    if [ "$quote" != '"' ] && [ "$c" = $'\n' ]; then return 0; fi
    character_name "$c"
    refuse "$named outside single quotes, which bash may rewrite before the program sees it"
}
tokens=()
kinds=()
word=""
have=false
quoted=false
quote=""
n=${#command}
i=0
flush() { if $have; then tokens+=("$word"); kinds+=(w); fi; word=""; have=false; quoted=false; }
while [ $i -lt $n ]; do
    c="${command:i:1}"
    if [ "$quote" != "'" ]; then
        if [[ "$c" = '$' || "$c${command:i+1:1}" = '\$' ]]; then refuse "$expands"; fi
        check_character "$c" "${command:i+1:1}"
    fi
    if [ "$quote" = "'" ]; then
        if [ "$c" = "'" ]; then quote=""; else word+="$c"; fi
    elif [ "$quote" = '"' ]; then
        if [ "$c" = '"' ]; then
            quote=""
        elif [ "$c" = '\' ] && [ $((i + 1)) -lt $n ]; then
            i=$((i + 1)); word+="${command:i:1}"
        else
            word+="$c"
        fi
    else
        case "$c" in
            "'" | '"') quote="$c"; have=true; quoted=true ;;
            '\') i=$((i + 1)); word+="${command:i:1}"; have=true; quoted=true ;;
            ' ' | $'\t') flush ;;
            $'\n') flush; tokens+=(";"); kinds+=(o) ;;
            ';' | '|' | '&' | '<' | '>')
                # A digit written right against >, unquoted, is the stream the redirection takes, as in 2>/dev/null,
                # so it goes into the operator; spaced off or quoted, as in 1 > x, it stays a word of the command.
                op=""
                if [ "$c" = '>' ] && ! $quoted && [[ "$word" =~ ^[0-9]$ ]]; then op="$word"; have=false; fi
                flush
                op+="$c"
                while [ $((i + 1)) -lt $n ] && [[ "${command:i+1:1}" == [\;\|\&\<\>] ]]; do
                    i=$((i + 1)); op+="${command:i:1}"
                done
                tokens+=("$op"); kinds+=(o) ;;
            *) word+="$c"; have=true ;;
        esac
    fi
    i=$((i + 1))
done
[ -z "$quote" ] || refuse "a command with an open quote"
flush

# The program a word names: its file name in small letters, without a folder or .exe.
program_of() {
    local p="${1//\\//}"
    p="${p##*/}"
    p="${p,,}"
    program="${p%.exe}"
}

# Whether any part of the whole command moves to another folder, which a part that must stay in its folder can't
# judge alone: a program at the start of a part, after its assignments, that is cd, pushd or popd.
moves=false
start=true
for ((t = 0; t < ${#tokens[@]}; t++)); do
    if [ "${kinds[t]}" = o ]; then
        case "${tokens[t]}" in
            *'>'* | '<' | '<<<') t=$((t + 1)) ;;
            *) start=true ;;
        esac
        continue
    fi
    $start || continue
    if [[ "${tokens[t]}" =~ ^[A-Za-z_][A-Za-z0-9_]*= ]]; then continue; fi
    start=false
    program_of "${tokens[t]}"
    case "$program" in cd | pushd | popd) moves=true ;; esac
done

# A path as this guard compares it: each backslash read as /, no doubled / and none at the end, and the drive letter
# in small letters, since Windows reads it in any case.
folder() {
    local p="${1//\\//}" two='//' one='/'
    while [[ "$p" == *//* ]]; do p="${p//"$two"/$one}"; done
    if [[ "$p" == ?*/ ]]; then p="${p%/}"; fi
    if [[ "$p" =~ ^([A-Za-z]):(.*)$ ]]; then p="${BASH_REMATCH[1],,}:${BASH_REMATCH[2]}"; fi
    folded="$p"
}

# The repository: the project's folder Claude Code gives every hook, the checkout the session started in, folded.
root=""
if [ -n "${CLAUDE_PROJECT_DIR:-}" ]; then
    folder "$CLAUDE_PROJECT_DIR"
    root="$folded"
fi

# Says whether a folded path is the repository or lies inside it, with no . or .. part that could lead out again.
inside() {
    [ -n "$root" ] && [[ "/$1/" != */./* && "/$1/" != */../* ]] && [[ "$1" == "$root" || "$1" == "$root"/* ]]
}

# The folder the call runs in, from the call's cwd, folded; read only when a rule needs it. A folder this can't read,
# such as one with an escape other than \\, is refused, naming what needed it.
working=""
read_working_folder() {
    local pattern='"cwd"[[:space:]]*:[[:space:]]*"(([^"\\]|\\\\)*)"'
    [ -z "$working" ] || return 0
    [ -n "$root" ] || refuse "$1 with the project's folder unknown"
    [[ "$raw" =~ $pattern ]] || refuse "$1 from a working folder this check can't read"
    folder "${BASH_REMATCH[1]}"
    working="$folded"
}

# A path as the scratchpad check compares it: folded, in small letters, and Git Bash's /c/ read as c:/.
scratch_form() {
    folder "$1"
    folded="${folded,,}"
    if [[ "$folded" =~ ^/([a-z])(/.*)?$ ]]; then folded="${BASH_REMATCH[1]}:${BASH_REMATCH[2]}"; fi
}

# The session's scratchpad, from the call's scratchpad_dir, read once; none when the call names none.
scratch=""
read_scratchpad() {
    local pattern='"scratchpad_dir"[[:space:]]*:[[:space:]]*"(([^"\\]|\\\\)*)"'
    [ -z "$scratch" ] || return 0
    [[ "$raw" =~ $pattern ]] || return 1
    scratch_form "${BASH_REMATCH[1]}"
    scratch="$folded"
    [ -n "$scratch" ]
}

# Says whether a path lies strictly under the session's scratchpad, with nothing in it the shell would expand and no ..
in_scratchpad() {
    case "$1" in *'{'* | *'}'* | *'*'* | *'?'* | *'['* | *..* | *'$'* | *'~'*) return 1 ;; esac
    read_scratchpad || return 1
    scratch_form "$1"
    [[ "$folded" == "$scratch"/?* ]]
}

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
    [[ " $fetchers " == *" $agent "* ]] || refuse "git fetch from an agent that isn't the investigator or a reviewer"
    [ "$options" -eq 0 ] && [ $# -eq 2 ] && [ "$1" = origin ] && [ "$2" = main ] ||
        refuse "git fetch other than exactly git fetch origin main"
}

# git checkout only as exactly git checkout --detach and a full hash, with no option of git's before it, for a
# reviewer, from its own worktree under the repository's .claude/worktrees/, with no cd beside it on the line.
check_checkout() {
    local options="$1"
    shift
    [[ " $checkers " == *" $agent "* ]] || refuse "git checkout from an agent that isn't a reviewer"
    if $moves; then refuse "git checkout beside a cd, pushd or popd"; fi
    read_working_folder "git checkout"
    [[ "$working" == "$root/.claude/worktrees/"?* ]] && inside "$working" ||
        refuse "git checkout outside a worktree under .claude/worktrees/ (from $working)"
    [ "$options" -eq 0 ] && [ $# -eq 2 ] && [ "$1" = --detach ] && [[ "$2" =~ ^[0-9a-fA-F]{40}$ ]] ||
        refuse "git checkout other than exactly git checkout --detach and a 40-character hash"
    check_worktree
}

# Says, as git sees a folder, its top, its own git folder and the git folder its repository shares, each absolute and
# folded, in top, own and shared; false when git can't read the folder as a checkout.
git_folders() {
    local out
    local -a parts
    out="$(git -C "$1" rev-parse --path-format=absolute --show-toplevel --git-dir --git-common-dir 2>/dev/null)" || return 1
    mapfile -t parts <<<"$out"
    [ ${#parts[@]} -eq 3 ] || return 1
    folder "${parts[0]}"
    top="$folded"
    folder "${parts[1]}"
    own="$folded"
    folder "${parts[2]}"
    shared="$folded"
}

# The working folder must be a linked worktree of the project's repository, as git itself reads it, not only a folder
# whose path looks like one: a plain folder left under .claude/worktrees/ is part of the session's own checkout to git,
# so a checkout there would move the session's HEAD. So git must name the working folder itself as its top, share the
# project's repository, and keep a git folder of its own apart from the project's.
check_worktree() {
    local top own shared root_own root_shared
    git_folders "$working" || refuse "git checkout from $working, which git can't read as a worktree"
    [ "$top" = "$working" ] ||
        refuse "git checkout from $working, which isn't the top of a worktree: git reads it as part of $top"
    local tree_own="$own" tree_shared="$shared"
    git_folders "$root" || refuse "git checkout from $working, with the project's folder one git can't read"
    root_own="$own"
    root_shared="$shared"
    [ "$tree_shared" = "$root_shared" ] ||
        refuse "git checkout from $working, which is a repository other than the project's"
    [ "$tree_own" != "$root_own" ] || refuse "git checkout from $working, which is the session's own checkout"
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

check_curl() {
    # Only a plain download: these options and nothing else, each address an http or https one, and a file written
    # only into the scratchpad. Any other option, such as --json, --libcurl or --write-out, is refused.
    local -a a=("$@")
    local k x
    for ((k = 0; k < ${#a[@]}; k++)); do
        x="${a[k]}"
        case "$x" in
            --silent | --show-error | --location | --fail | --fail-with-body | --head | --compressed) ;;
            -m | --max-time | --connect-timeout | --max-filesize | --retry | --max-redirs)
                k=$((k + 1)); [[ "${a[k]:-}" =~ ^[0-9]+$ ]] || refuse "curl $x without a number" ;;
            -A | --user-agent) k=$((k + 1)) ;;
            -o | --output)
                k=$((k + 1))
                [ "${a[k]:-}" = "-" ] || in_scratchpad "${a[k]:-}" || refuse "curl writing outside the scratchpad" ;;
            -[sSLfI]*) [[ "$x" =~ ^-[sSLfI]+$ ]] || refuse "curl's option $x" ;;
            -*) refuse "curl's option $x" ;;
            *) [[ "$x" =~ ^https?:// ]] || refuse "curl given $x, which isn't an http or https address" ;;
        esac
    done
}

# One sed command that only reads and prints: an address or a range, then p, d, q, = or a substitution whose flags are
# g, p, I or a number. No e, w, r, R or W, so nothing is run, written or read in.
sed_addr='([0-9]+|\$|/([^/\\]|\\.)*/)'
sed_cmd="^[[:space:]]*(${sed_addr}(,${sed_addr})?)?!?(p|d|q[0-9]*|=|s/([^/\\\\]|\\\\.)*/([^/\\\\]|\\\\.)*/[gpI0-9]*)[[:space:]]*(;|\$)"

check_sed_script() {
    local rest="$1"
    [ -n "$rest" ] || refuse "sed with an empty script"
    while [ -n "$rest" ]; do
        [[ "$rest" =~ $sed_cmd ]] || refuse "sed's script $1, which does more than read and print"
        [ ${#BASH_REMATCH[0]} -gt 0 ] || refuse "sed's script $1"
        rest="${rest:${#BASH_REMATCH[0]}}"
    done
}

check_sed() {
    local -a a=("$@")
    local k x scripted=false
    local -a files=()
    for ((k = 0; k < ${#a[@]}; k++)); do
        x="${a[k]}"
        case "$x" in
            -n | -E | -r | -s | -u | -z | --quiet | --silent | --regexp-extended | --posix | --separate) ;;
            -e | --expression) k=$((k + 1)); check_sed_script "${a[k]:-}"; scripted=true ;;
            --expression=*) check_sed_script "${x#--expression=}"; scripted=true ;;
            -*) refuse "sed's option $x" ;;
            *) files+=("$x") ;;
        esac
    done
    if ! $scripted; then
        [ ${#files[@]} -gt 0 ] || refuse "sed with no script"
        check_sed_script "${files[0]}"
    fi
}

check_awk() {
    # The program only: no -f program file, no extension loaded, and nothing in it that writes, pipes or runs.
    local -a a=("$@")
    local k x program=""
    for ((k = 0; k < ${#a[@]}; k++)); do
        x="${a[k]}"
        case "$x" in
            -F?*) ;;
            -F | -v) k=$((k + 1)) ;;
            -*) refuse "awk's option $x" ;;
            *) program="$x"; break ;;
        esac
    done
    [ -n "$program" ] || refuse "awk with no program"
    if [[ "$program" =~ \>|\||system|getline|@|close|fflush ]]; then refuse "awk writing, piping or running a command"; fi
}

# A dotnet command builds only where the repository is: never beside a cd, from a working folder inside it. Any word
# after it that starts with @ is a response file, whose words dotnet reads as its own wherever it stands, so the words
# judged would not be the ones run.
check_dotnet_folder() {
    local verb="$1" x
    shift
    for x in "$@"; do [[ "$x" != @* ]] || refuse "dotnet $verb given the response file $x"; done
    if $moves; then refuse "dotnet $verb beside a cd, pushd or popd"; fi
    read_working_folder "dotnet $verb"
    inside "$working" || refuse "dotnet $verb run outside the repository (from $working)"
}

# Says whether a path a dotnet command is given lies inside the repository: nothing the shell would expand, no ..
# part, and either relative to the working folder, which is inside it, or absolute under it.
in_repository() {
    case "$1" in *'$'* | '~'* | *'*'* | *'?'* | *'['* | *'{'*) return 1 ;; esac
    folder "$1"
    [[ "/$folded/" != */../* ]] || return 1
    [[ "$folded" == /* || "$folded" =~ ^[a-z]: ]] || return 0
    inside "$folded"
}

# dotnet build or dotnet test with only the options that narrow or quieten them, and projects inside the repository;
# no option that writes elsewhere, runs a collector or a logger, sets a property or a target, or passes arguments on.
check_dotnet_build() {
    local verb="$1" k x
    local -a a=("${@:2}")
    check_dotnet_folder "$verb" "${a[@]}"
    for ((k = 0; k < ${#a[@]}; k++)); do
        x="${a[k]}"
        case "$x" in
            --no-build | --no-restore) ;;
            --filter | -c | -f | -v)
                k=$((k + 1))
                [ $k -lt ${#a[@]} ] && [[ "${a[k]}" != -* ]] || refuse "dotnet $verb's option $x without its value"
                # The configuration and the framework name folders dotnet writes into, so neither may lead elsewhere.
                case "$x:${a[k]}" in -[cf]:*/* | -[cf]:*'\'* | -[cf]:*..*) refuse "dotnet $verb's option $x given ${a[k]}" ;; esac ;;
            --) refuse "dotnet $verb given arguments after --" ;;
            -*) refuse "dotnet $verb's option $x" ;;
            *) in_repository "$x" || refuse "dotnet $verb given $x outside the repository" ;;
        esac
    done
}

# dotnet format only to verify, which writes nothing: --verify-no-changes, never --report, and only the options that
# narrow it to files or quieten it, with a workspace inside the repository.
check_dotnet_format() {
    local k x verified=false
    local -a a=("$@")
    check_dotnet_folder format "${a[@]}"
    for ((k = 0; k < ${#a[@]}; k++)); do
        x="${a[k]}"
        case "$x" in
            --verify-no-changes) verified=true ;;
            --no-restore) ;;
            -v | --verbosity)
                k=$((k + 1))
                [ $k -lt ${#a[@]} ] && [[ "${a[k]}" != -* ]] || refuse "dotnet format's option $x without its value" ;;
            --include | --exclude)
                while [ $((k + 1)) -lt ${#a[@]} ] && [[ "${a[k + 1]}" != -* ]]; do k=$((k + 1)); done ;;
            --report*) refuse "dotnet format --report" ;;
            -*) refuse "dotnet format's option $x" ;;
            *) in_repository "$x" || refuse "dotnet format given $x outside the repository" ;;
        esac
    done
    $verified || refuse "dotnet format without --verify-no-changes"
}

# Reads a program's words against the options it may take, each spelt whole, since getopt also takes a long option by
# a prefix of its name: short letters alone (flags), short letters that take a value, stuck on or next (valued), and
# the long options alone or with a value. Any other option is refused; the other words are left in operands.
check_options() {
    local p="$1" flags="$2" valued="$3" longs=" $4 " valued_longs=" $5 " k x ended=false
    local -a a=("${@:6}")
    operands=()
    for ((k = 0; k < ${#a[@]}; k++)); do
        x="${a[k]}"
        if $ended || [ "$x" = - ] || [[ "$x" != -* ]]; then operands+=("$x"); continue; fi
        if [ "$x" = -- ]; then ended=true; continue; fi
        if [[ "$x" == --* ]]; then
            if [[ "$longs" == *" $x "* ]]; then continue; fi
            [[ "$valued_longs" == *" ${x%%=*} "* ]] || refuse "$p's option $x"
            [[ "$x" == *=* ]] || k=$((k + 1))
            continue
        fi
        [[ "$x" =~ ^-[$flags]*([$valued].*)?$ ]] || refuse "$p's option $x"
        if [ ${#BASH_REMATCH[1]} -eq 1 ]; then k=$((k + 1)); fi
    done
}

check_segment() {
    local -a w=("$@")
    while [ ${#w[@]} -gt 0 ] && [[ "${w[0]}" =~ ^(MSYS_NO_PATHCONV|LC_ALL|LANG)=[A-Za-z0-9_.-]*$ ]]; do
        w=("${w[@]:1}")
    done
    [ ${#w[@]} -gt 0 ] || return 0
    case "${w[0]}" in *=* | *'$'*) refuse "a program named by a variable or an assignment, ${w[0]}" ;; esac
    # A program named by a path could be any file, one downloaded into the scratchpad too; a bare name is found on
    # PATH, which no judged command can change.
    case "${w[0]}" in */* | *'\'*) refuse "the program ${w[0]}, named by a path" ;; esac
    program_of "${w[0]}"
    local p="$program"
    local -a a=("${w[@]:1}")
    local x k
    local -a files=()
    for x in "${a[@]}"; do [[ "$x" == -* ]] || files+=("$x"); done
    case "$p" in
        # Programs with no option that writes a file or runs another program.
        cat | head | tail | grep | egrep | fgrep | ls | wc | cut | tr | nl | column | diff | cmp | comm | stat | \
            basename | dirname | realpath | pwd | echo | true | false | test | which | type | fold | \
            sha256sum | md5sum | od | strings | cd | jq) return 0 ;;
        # printf -v sets a variable, such as PATH for the next part of the line.
        printf) [[ "${a[0]:-}" != -v* ]] || refuse "printf ${a[0]}" ;;
        sort)
            check_options sort bdfgiMhnRrVcCmsuz ktS \
                "--ignore-leading-blanks --dictionary-order --ignore-case --general-numeric-sort --ignore-nonprinting --month-sort --human-numeric-sort --numeric-sort --random-sort --reverse --version-sort --check --merge --stable --unique --zero-terminated --debug" \
                "--key --field-separator --sort --check --buffer-size --parallel --batch-size" "${a[@]}" ;;
        uniq)
            check_options uniq cdDiuz fsw \
                "--count --repeated --unique --ignore-case --zero-terminated --all-repeated --group" \
                "--skip-fields --skip-chars --check-chars --all-repeated --group" "${a[@]}"
            [ ${#operands[@]} -le 1 ] || refuse "uniq given an output file" ;;
        rg)
            for x in "${a[@]}"; do
                case "$x" in
                    --pre* | --hostname-bin* | --search-zip) refuse "rg $x, which runs another program" ;;
                    -[!-]*) [[ "$x" != *z* ]] || refuse "rg $x, which runs another program" ;;
                esac
            done ;;
        file)
            for x in "${a[@]}"; do case "$x" in -C | --compile) refuse "file $x" ;; esac; done ;;
        date)
            for x in "${a[@]}"; do case "$x" in -s* | --set*) refuse "date $x" ;; esac; done ;;
        sed) check_sed "${a[@]}" ;;
        awk) check_awk "${a[@]}" ;;
        find)
            for x in "${a[@]}"; do
                case "$x" in -delete | -exec | -execdir | -ok | -okdir | -fprint | -fprint0 | -fprintf | -fls)
                    refuse "find that deletes, writes or runs a command" ;;
                esac
            done ;;
        git) check_git "${a[@]}" ;;
        gh) check_gh "${a[@]}" ;;
        curl) check_curl "${a[@]}" ;;
        pdftotext)
            # Given only the PDF, pdftotext writes its text beside it, so the output is always named: - or the scratchpad.
            files=()
            for ((k = 0; k < ${#a[@]}; k++)); do
                case "${a[k]}" in
                    -layout | -raw | -nopgbrk | -q) ;;
                    -f | -l | -enc) k=$((k + 1)) ;;
                    -?*) refuse "pdftotext's option ${a[k]}" ;;
                    *) files+=("${a[k]}") ;;
                esac
            done
            [ ${#files[@]} -eq 2 ] || refuse "pdftotext without its output named as - or a file in the scratchpad"
            [ "${files[1]}" = "-" ] || in_scratchpad "${files[1]}" || refuse "pdftotext writing outside the scratchpad" ;;
        mkdir | rm)
            for x in "${a[@]}"; do
                case "$x" in -p | -r | -f | -rf | -fr | -R) ;; -*) refuse "$p $x" ;; esac
            done
            [ ${#files[@]} -gt 0 ] || refuse "$p with nothing named"
            for x in "${files[@]}"; do in_scratchpad "$x" || refuse "$p outside the scratchpad"; done ;;
        dotnet)
            case "${a[0]:-}" in
                --info | --version | --list-sdks | --list-runtimes) return 0 ;;
                build | test) check_dotnet_build "${a[@]}"; return 0 ;;
                format) check_dotnet_format "${a[@]:1}"; return 0 ;;
            esac
            refuse "dotnet ${a[0]:-}" ;;
        docker)
            # Only the two listings, with their own options, and no option of docker's before them.
            case "${a[0]:-}" in
                ps) return 0 ;;
                volume) [ "${a[1]:-}" = ls ] || refuse "docker volume${a[1]:+ ${a[1]}}"; return 0 ;;
            esac
            refuse "docker${a[0]:+ ${a[0]}}" ;;
        *) refuse "the program $p" ;;
    esac
    return 0
}

segment=()
for ((t = 0; t < ${#tokens[@]}; t++)); do
    tok="${tokens[t]}"
    if [ "${kinds[t]}" = w ]; then
        segment+=("$tok")
        continue
    fi
    case "$tok" in
        ';' | '|' | '&&' | '||')
            check_segment "${segment[@]}"
            segment=() ;;
        *)
            if [[ "$tok" == *'>'* ]]; then
                target="${tokens[t+1]:-}"
                if [[ "$tok" == *'&' && "$target" =~ ^[0-9-]$ ]] || [ "$target" = "/dev/null" ] || in_scratchpad "$target"; then
                    :
                else
                    refuse "a redirection to ${target:-nothing}"
                fi
                t=$((t + 1))
            elif [ "$tok" = '<' ] || [ "$tok" = '<<<' ]; then
                t=$((t + 1))
            else
                refuse "the operator $tok, such as a command sent to the background"
            fi ;;
    esac
done
check_segment "${segment[@]}"
exit 0
