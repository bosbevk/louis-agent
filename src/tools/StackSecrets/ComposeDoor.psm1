<#
.SYNOPSIS
What a stack's door lets compose be asked for: the options before the command, the commands it runs and each
one's options, so nothing reaches a host file, a host folder or the environment the door never checked.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The options a caller may give compose before its command, as docker compose --help lists them, the last six
# taking a value; any other, a compose file, an env file or a project folder among them, hidden aliases too, is the
# door's own or one it doesn't know, since another compose file could mount any host folder.
$RootFlags = @('--all-resources', '--compatibility', '--dry-run')
$TakesAValue = @('--ansi', '--parallel', '--profile', '--progress', '-p', '--project-name')

# The commands the door runs, each with the options it may take, as its docker compose help lists them, a flag
# apart from one that takes a value; any other command or option is refused, since one could copy a host file in,
# write one out, mount a host folder, watch one, forward the host's SSH agent or send the environment away. Run and
# exec take theirs only up to the service, after which the container's own command follows.
$Commands = @{
    up = @{
        Flags = @('-d', '--detach', '--build', '--no-build', '--force-recreate', '--no-recreate', '--no-deps',
            '--remove-orphans', '--wait', '--quiet-pull', '--quiet-build', '--no-color', '--no-log-prefix',
            '--timestamps', '--abort-on-container-exit', '--abort-on-container-failure', '--always-recreate-deps',
            '--attach-dependencies', '--no-start', '-V', '--renew-anon-volumes', '-y', '--yes')
        Values = @('--pull', '--scale', '-t', '--timeout', '--wait-timeout', '--exit-code-from', '--attach',
            '--no-attach')
    }
    down = @{ Flags = @('--remove-orphans', '-v', '--volumes'); Values = @('--rmi', '-t', '--timeout') }
    stop = @{ Flags = @(); Values = @('-t', '--timeout') }
    start = @{ Flags = @('--wait'); Values = @('--wait-timeout') }
    restart = @{ Flags = @('--no-deps'); Values = @('-t', '--timeout') }
    build = @{
        Flags = @('--no-cache', '--pull', '-q', '--quiet', '--with-dependencies', '--check')
        Values = @('--build-arg')
    }
    pull = @{
        Flags = @('-q', '--quiet', '--ignore-pull-failures', '--include-deps', '--ignore-buildable')
        Values = @('--policy')
    }
    ps = @{
        Flags = @('-a', '--all', '-q', '--quiet', '--services', '--no-trunc', '--orphans')
        Values = @('--format', '--filter', '--status')
    }
    logs = @{
        Flags = @('-f', '--follow', '--no-color', '--no-log-prefix', '-t', '--timestamps')
        Values = @('--since', '--until', '-n', '--tail', '--index')
    }
    images = @{ Flags = @('-q', '--quiet'); Values = @('--format') }
    config = @{
        Flags = @('-q', '--quiet', '--services', '--variables', '--profiles', '--images', '--volumes', '--networks',
            '--no-interpolate', '--no-env-resolution')
        Values = @('--format', '--hash')
    }
    run = @{
        Flags = @('--rm', '-T', '--no-tty', '-i', '--interactive', '-d', '--detach', '--no-deps', '--build')
        Values = @('-e', '--env', '-w', '--workdir')
        UpToTheService = $true
    }
    exec = @{
        Flags = @('-T', '--no-tty', '-d', '--detach')
        Values = @('-e', '--env', '-w', '--workdir')
        UpToTheService = $true
    }
}

function Get-OptionName([string]$Word) {
    # The option a word gives, its value cut off: --file=x is --file, and -fx and -f=x are -f.
    if ($Word.StartsWith('--')) { return $Word.Split('=')[0] }
    return $Word.Substring(0, [Math]::Min(2, $Word.Length))
}

function Assert-CommandOptions([string]$Command, [string[]]$Options) {
    # Each option of the command one the door knows for it; a run's or an exec's up to its service only.
    $known = $Commands[$Command]
    for ($at = 0; $at -lt $Options.Count; $at++) {
        $word = $Options[$at]
        if (-not $word.StartsWith('-')) {
            if ($known.ContainsKey('UpToTheService')) { return }
            continue
        }
        if ($known.Flags -ccontains $word) { continue }
        $name = Get-OptionName $word
        if ($known.Values -cnotcontains $name) {
            throw "'$Command' takes only the options up.ps1 knows for it, not '$word', which could reach a host " +
                'folder, a host file or the environment.'
        }
        if ($word -ceq $name) { $at++ }
    }
}

function Assert-ComposeArguments([string[]]$Arguments) {
    # The command compose is asked for, once every option before it, the command and each of its options are ones
    # the door knows.
    $at = 0
    for (; $at -lt $Arguments.Count; $at++) {
        $word = $Arguments[$at]
        if (-not $word.StartsWith('-')) { break }
        if ($RootFlags -ccontains $word) { continue }
        $name = Get-OptionName $word
        if ($TakesAValue -cnotcontains $name) {
            throw "up.ps1 hands compose its own compose file, .env and project folder, so '$word' isn't taken."
        }
        if ($word -ceq $name) { $at++ }
    }
    if ($at -ge $Arguments.Count) { return '' }
    $command = $Arguments[$at]
    # A hashtable's keys match any case, and compose's commands don't.
    if ($command -cnotin @($Commands.Keys)) {
        $allowed = ($Commands.Keys | Sort-Object) -join ', '
        throw "'$command' isn't run through up.ps1, which runs only ${allowed}: another could copy a host file in " +
            'or out, or send the environment away.'
    }
    Assert-CommandOptions $command ([string[]]@($Arguments | Select-Object -Skip ($at + 1)))
    return $command
}

function Add-ComposeDefault([string[]]$Arguments, [string]$Command) {
    # The arguments compose gets: config always with its env files unread, so what it prints never holds a
    # secret's value.
    if ($Command -cne 'config' -or $Arguments -ccontains '--no-env-resolution') { return $Arguments }
    return [string[]]($Arguments + '--no-env-resolution')
}

Export-ModuleMember -Function Get-OptionName, Assert-CommandOptions, Assert-ComposeArguments, Add-ComposeDefault
