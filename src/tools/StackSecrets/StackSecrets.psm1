<#
.SYNOPSIS
What every stack's settings and start scripts share about where its secrets live: the folder outside every repository
the agent can reach, the store a file is written from, and the .env compose reads, which names no secret.
Nothing here writes to stdout, so a script that starts a stack keeps stdout for compose alone.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The folders compose reads the secrets from, which only a stack's door hands it, from the checked folder; a .env that
# set one would let compose start without the door.
$DoorOnly = @('STACK_SECRETS_FOLDER', 'SITE_STACK_SECRETS_FOLDER')

# A file named as secrets are kept: a .env of any kind, a secrets file, a key or a certificate; and the examples,
# which hold none.
$SecretFileName = '^(\.env(\..+)?|secrets.*|.+\.(pem|key|pfx))$'
$ExampleName = '\.(example|sample)$'

# The folders a scan never goes into: git's own, and packages restored from the web, Node's and Python's.
$SkippedFolders = @('.git', 'node_modules', 'site-packages')

# The compose commands that start nothing, so they may run while a file named like a secret is still found.
$WhileFound = @('down', 'stop', 'build', 'config', 'ps', 'logs', 'images')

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

function Read-OldValue([string]$Text) {
    # A value as compose reads an old .env line: a quoted one without its quotes, a bare one up to a ' #' comment.
    $value = $Text.Trim()
    if ($value.Length -ge 2 -and ($value[0] -eq '"' -or $value[0] -eq "'") -and $value.IndexOf($value[0], 1) -gt 0) {
        return $value.Substring(1, $value.IndexOf($value[0], 1) - 1)
    }
    $comment = $value.IndexOf(' #')
    if ($comment -ge 0) { $value = $value.Substring(0, $comment).TrimEnd() }
    return $value
}

function Assert-Plain([string]$Key, [string]$Value) {
    # Compose expands a $ and cuts a ' #' in a value written as it is, and a quote or a line break moves where it
    # ends, so such a value would reach the container changed: it is refused, naming its key and never its value.
    if ($Value -match '[$#"''\r\n]') {
        throw "The value of $Key holds a `$, a #, a quote or a line break, which compose would change. Set it without."
    }
}

function Read-Store([string]$Store) {
    # A store's keys and values as `dotnet user-secrets list` prints them (`Key = value`), into a table, never shown.
    # A store that can't be read stops the script, so a good secrets file is never written over with nothing.
    $table = [ordered]@{}
    $lines = @(& dotnet user-secrets list --id $Store 2>$null)
    if ($LASTEXITCODE -ne 0) { throw "Could not read the store $Store." }
    foreach ($line in $lines) {
        $at = $line.IndexOf(' = ')
        if ($at -gt 0) { $table[$line.Substring(0, $at)] = $line.Substring($at + 3) }
    }
    return $table
}

function Read-EnvSetting([string]$EnvFile, [string]$Name) {
    # One setting of a .env as compose reads it, or nothing when the file or the line isn't there or it is empty.
    if (-not (Test-Path -LiteralPath $EnvFile)) { return $null }
    foreach ($line in Get-Content -LiteralPath $EnvFile) {
        # compose also reads "export NAME=" and "NAME: value"; such a line would be read here as no setting at all.
        $bare = $line.Trim()
        if ($bare.StartsWith("export $Name") -or $bare.StartsWith("${Name}:") -or $bare.StartsWith("$Name :")) {
            throw "config/.env names $Name in a form this script doesn't read: write it as $Name=value."
        }
        $at = $line.IndexOf('=')
        if ($line.TrimStart().StartsWith('#') -or $at -le 0) { continue }
        if ($line.Substring(0, $at).Trim() -ne $Name) { continue }
        $value = Read-OldValue $line.Substring($at + 1)
        if ($value.Length -gt 0) { return $value }
    }
    return $null
}

function Get-ComposeVariable([string]$ComposeFile) {
    # The variables a compose file reads, as compose itself lists them; no answer stops the script, since without
    # it no .env can be held to them.
    $listed = & docker compose -f $ComposeFile config --variables --format json 2>$null
    if ($LASTEXITCODE -ne 0) { throw "docker compose could not list the variables $ComposeFile reads." }
    return @(($listed | Out-String | ConvertFrom-Json).PSObject.Properties.Name)
}

function Find-UnknownName([string]$EnvFile, [string]$ComposeFile, [string]$FolderName) {
    # The names a stack's .env sets that are neither its folder nor what its compose file reads, or the folder only
    # the door hands compose; their values are never read out.
    if (-not (Test-Path -LiteralPath $EnvFile)) { return @() }
    $known = @(@(Get-ComposeVariable $ComposeFile) + $FolderName | Where-Object { $DoorOnly -cnotcontains $_ })
    return @(Get-Content -LiteralPath $EnvFile | ForEach-Object { ($_ -split '=', 2)[0].Trim() } |
        Where-Object { $_ -and -not $_.StartsWith('#') -and $known -cnotcontains $_ })
}

function Assert-KnownName([string]$EnvFile, [string]$ComposeFile, [string]$FolderName) {
    # A .env the agent's containers can read names only the stack's folder and what its compose file reads; any
    # other name is refused, so a secret, a connection string or a salt never lands there.
    $unknown = @(Find-UnknownName $EnvFile $ComposeFile $FolderName)
    if ($unknown.Count -eq 0) { return }
    $names = $unknown -join ', '
    $where = 'a secret goes in the store settings.ps1 writes from, a program''s setting in its appsettings'
    $what = "$EnvFile names what its stack's compose file doesn't read, which the agent's containers can read: $names."
    throw "$what Take each out: $where."
}

function Resolve-RealPath([string]$Path) {
    # The path a folder really is: made whole, each part that exists followed through its link or junction, so a
    # name that leads into a repository by another way is caught; the parts that don't exist yet are kept as given.
    $full = [IO.Path]::GetFullPath($Path)
    $root = [IO.Path]::GetPathRoot($full)
    $current = $root
    foreach ($part in $full.Substring($root.Length).Split([IO.Path]::DirectorySeparatorChar,
            [StringSplitOptions]::RemoveEmptyEntries)) {
        $next = Join-Path $current $part
        if (Test-Path -LiteralPath $next) {
            $item = Get-Item -LiteralPath $next -Force
            if ($item.LinkTarget) { $next = Resolve-RealPath $item.ResolveLinkTarget($true).FullName }
        }
        $current = $next
    }
    return $current
}

function Test-Within([string]$Path, [string]$Folder) {
    # Whether a real path is the folder or under it; Windows and macOS ignore case in a path, Linux doesn't.
    $comparison = if ($IsLinux) { [StringComparison]::Ordinal } else { [StringComparison]::OrdinalIgnoreCase }
    $separator = [IO.Path]::DirectorySeparatorChar
    $inner = $Path.TrimEnd($separator) + $separator
    $outer = $Folder.TrimEnd($separator) + $separator
    return $inner.StartsWith($outer, $comparison)
}

function Test-InGitTree([string]$Path) {
    # Whether the nearest folder of the path that exists is inside a git work tree or a repository's .git.
    $nearest = $Path
    while ($nearest -and -not (Test-Path -LiteralPath $nearest)) { $nearest = Split-Path $nearest -Parent }
    if (-not $nearest) { return $false }
    $answers = @(& git -C $nearest rev-parse --is-inside-work-tree --is-inside-git-dir 2>$null)
    return $LASTEXITCODE -eq 0 -and $answers -contains 'true'
}

function Test-PlainPath([string]$Path) {
    # A path written the one plain way, a drive on Windows and a root elsewhere: a device path (\\?\, \\.\) or a
    # share (\\host\C$) can name a folder no comparison of names would know for the same one.
    if ($IsWindows) { return $Path -match '^[A-Za-z]:[\\/]' }
    return $Path.StartsWith('/')
}

function Get-MountedFolder {
    # The host folders the containers mount, stopped ones too, since a restart policy may start one again, as
    # Docker itself says. Only Docker listing no container means none; no docker, or one that can't answer, stops
    # the check, since what runs is unknown then.
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        throw 'docker isn''t on the PATH, so whether a container mounts the folder is unknown: install it.'
    }
    $containers = @(& docker ps -aq 2>$null)
    if ($LASTEXITCODE -ne 0) {
        throw 'docker could not list the containers, so what they mount is unknown: start Docker and try again.'
    }
    if ($containers.Count -eq 0) { return @() }
    $described = & docker inspect @containers 2>$null
    if ($LASTEXITCODE -ne 0) { throw 'docker could not describe the containers, so their mounts are unknown.' }
    $sources = @(($described | Out-String | ConvertFrom-Json) | ForEach-Object { $_.Mounts } |
        Where-Object { $_.Type -eq 'bind' -and $_.Source } | ForEach-Object { $_.Source })
    # Docker Desktop may show a Windows folder as the path its own Linux machine reaches it by.
    return @($sources | ForEach-Object {
        if ($_ -inotmatch '^/(run/desktop/mnt/host|host_mnt)/([a-z])(/.*)?$') { return $_ }
        # A whole drive has no path after its letter, and is the drive's root.
        $under = if ($Matches[3]) { $Matches[3] } else { '/' }
        "$($Matches[2]):$under"
    })
}

function Assert-NotMounted([string]$Name, [string]$Folder) {
    # The secrets folder is under no folder a container mounts, whatever any file the agent can write says, since
    # the container could read a file the moment it lands; a mount in a form no name comparison can read stops it.
    $real = Resolve-RealPath $Folder
    foreach ($source in @(Get-MountedFolder)) {
        if (-not (Test-PlainPath $source)) {
            throw "A container mounts $source, a form whose folder can't be compared with $Name's: remove that " +
                'container, then run this again.'
        }
        if (Test-Within $real (Resolve-RealPath $source)) {
            throw "$Name, $Folder, is inside $source, which a container mounts: pick a folder none mounts."
        }
    }
}

function Assert-RepositoriesPath([string]$Folder) {
    # The repositories folder the coding stack mounts, checked: given and absolute, since compose would resolve a
    # relative one from its own folder, and as it really resolves, so the door hands compose the folder it scanned.
    if (-not $Folder) {
        throw 'REPOSITORIES_PATH isn''t set in config/.env: set it to the folder of your repositories.'
    }
    if (-not [IO.Path]::IsPathFullyQualified($Folder)) {
        throw "REPOSITORIES_PATH must be an absolute path, not $Folder."
    }
    return Resolve-RealPath $Folder
}

function Assert-SecretsFolder([string]$Name, [string]$Folder, [string]$Clone, [string]$RepositoriesPath) {
    # The folder a stack's secrets are written to and read from, checked: given, absolute, and, as it really
    # resolves, outside this clone, outside the repositories the agent mounts and outside any git work tree.
    if (-not $Folder) { throw "$Name isn't set in config/.env: set it to a folder outside every repository." }
    if (-not [IO.Path]::IsPathFullyQualified($Folder)) { throw "$Name must be an absolute path, not $Folder." }
    if (-not (Test-PlainPath $Folder)) {
        throw "$Name, $Folder, must be a plain path (C:\… on Windows, /… elsewhere), never a device or a share."
    }
    $real = Resolve-RealPath $Folder
    if (Test-Within $real (Resolve-RealPath $Clone)) { throw "$Name, $Folder, is inside this repository." }
    if ($RepositoriesPath -and (Test-Within $real (Resolve-RealPath $RepositoriesPath))) {
        throw "$Name, $Folder, is inside REPOSITORIES_PATH, which the agent's containers mount."
    }
    if (Test-InGitTree $real) { throw "$Name, $Folder, is inside a git repository." }
    return $real
}

function New-SecretsFolder([string]$Folder) {
    # Makes the folder when it is missing, on Linux and macOS for its owner alone, and refuses one others can write,
    # since they could swap a file in it for their own.
    $ownerOnly = [IO.UnixFileMode]'UserRead, UserWrite, UserExecute'
    if (-not (Test-Path -LiteralPath $Folder)) {
        if ($IsWindows) { [IO.Directory]::CreateDirectory($Folder) | Out-Null }
        else { [IO.Directory]::CreateDirectory($Folder, $ownerOnly) | Out-Null }
    }
    if ($IsWindows) { return }
    $othersWrite = [IO.UnixFileMode]'GroupWrite, OtherWrite'
    if ([IO.File]::GetUnixFileMode($Folder) -band $othersWrite) {
        throw "$Folder can be written by others: make it yours alone (chmod 700) and run this again."
    }
}

function Write-SecretsFile([string]$Path, [string]$Text) {
    # Writes the file whole or not at all: into a new file beside it, on Linux and macOS readable by its owner
    # alone, which then takes the old one's place, so a failure leaves the old file as it was.
    $unique = [guid]::NewGuid().ToString('N')
    $temporary = Join-Path (Split-Path $Path -Parent) ".$(Split-Path $Path -Leaf).$unique.tmp"
    $options = [IO.FileStreamOptions]::new()
    $options.Mode = [IO.FileMode]::CreateNew
    $options.Access = [IO.FileAccess]::Write
    if (-not $IsWindows) { $options.UnixCreateMode = [IO.UnixFileMode]'UserRead, UserWrite' }
    try {
        $bytes = [Text.UTF8Encoding]::new($false).GetBytes($Text)
        $stream = [IO.FileStream]::new($temporary, $options)
        try { $stream.Write($bytes, 0, $bytes.Length); $stream.Flush($true) } finally { $stream.Dispose() }
        [IO.File]::Move($temporary, $Path, $true)
    }
    finally {
        if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -Force }
    }
}

function Test-SecretName([string]$Name) {
    # Whether a file's name is one secrets are kept under, and no template's.
    return $Name -match $SecretFileName -and $Name -notmatch $ExampleName
}

function New-Finding([string]$Path, [string]$Note) {
    # One thing found where the agent's containers can read: its path, and what makes it one when its name doesn't.
    return [pscustomobject]@{ Path = $Path; Note = $Note }
}

function Find-LinkSecret($Link, [string[]]$Scanned) {
    # Why a link could reach a secret the walk never sees, or nothing: a link named like a secret, one this machine
    # can't follow, as a link made inside a Linux container is on Windows, one to where nothing resolves, a file link
    # to a file named like one, and a link that leads out of what is scanned. Untyped, so a test can hand it a link
    # no machine of the tests' can make.
    if (Test-SecretName $Link.Name) { return ', a link named like a secret' }
    if (-not $Link.LinkTarget) { return ", a link the scan can't follow, as one made inside a container is" }
    $target = $Link.ResolveLinkTarget($true)
    if (-not $target -or -not $target.Exists) { return ", a link to $($Link.LinkTarget), which isn't there" }
    if ($Link -isnot [IO.DirectoryInfo] -and (Test-SecretName $target.Name)) {
        return ", a link to $($target.FullName)"
    }
    $real = Resolve-RealPath $target.FullName
    foreach ($root in $Scanned) { if (Test-Within $real $root) { return $null } }
    return ", a link to $($target.FullName), which isn't scanned"
}

function Find-StraySecret([string[]]$Roots, [scriptblock]$IsOwnEnv) {
    # Every file under the folders named as secrets are kept, in a repository or loose, tracked by git or not, a
    # template aside, and a .env the door says is a stack's own aside: each path, its content never read. A link
    # that could reach one the walk never sees is named too, and never gone into, and so is a folder that can't be
    # read, since what lies in it is unknown; a folder of git's own or of restored packages is never gone into.
    $found = [Collections.Generic.List[object]]::new()
    $folders = [Collections.Generic.Stack[IO.DirectoryInfo]]::new()
    $scanned = @($Roots | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | ForEach-Object { Resolve-RealPath $_ })
    foreach ($root in $scanned) { $folders.Push([IO.DirectoryInfo]::new($root)) }
    while ($folders.Count -gt 0) {
        $folder = $folders.Pop()
        try { $entries = @($folder.EnumerateFileSystemInfos()) }
        catch [UnauthorizedAccessException], [IO.IOException] {
            $unknown = ", which can't be read, so whether a secret lies in it is unknown"
            $found.Add((New-Finding $folder.FullName $unknown))
            continue
        }
        foreach ($entry in $entries) {
            # Any reparse point is a link, a junction too and one with no target this machine can follow.
            if ($entry.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or $entry.LinkTarget) {
                $why = Find-LinkSecret $entry $scanned
                if ($why) { $found.Add((New-Finding $entry.FullName $why)) }
                continue
            }
            if ($entry -is [IO.DirectoryInfo]) {
                if ($SkippedFolders -notcontains $entry.Name) { $folders.Push($entry) }
                continue
            }
            $file = $entry.FullName
            if (-not (Test-SecretName $entry.Name)) { continue }
            if ($IsOwnEnv -and (& $IsOwnEnv $file)) { continue }
            $found.Add((New-Finding $file ''))
        }
    }
    return $found.ToArray()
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

function Assert-MayRun([object[]]$Found, [string]$Command, [string]$Clone) {
    # While a file named like a secret is found, each is named on stderr and only a command that starts nothing
    # runs; any other, or one not known, is refused. A build is refused too while one lies in the clone, which every
    # image is built from, since Docker's ignore rules match a name's case exactly and the scan doesn't.
    if ($Found.Count -eq 0) { return }
    foreach ($finding in $Found) {
        $what = "$($finding.Path)$($finding.Note)"
        [Console]::Error.WriteLine("Where the agent's containers can read, a secret could be: $what")
    }
    $inClone = @($Found | Where-Object { Test-Within $_.Path $Clone })
    if ($Command -ceq 'build' -and $inClone.Count -gt 0) {
        throw "Move each file above that lies in $Clone out of it, or delete it, before 'build': " +
            'the build sends this repository to Docker.'
    }
    if ($WhileFound -ccontains $Command) { return }
    $allowed = $WhileFound -join ', '
    throw "Move each file above out of every repository the agent can reach, or delete it, before '$Command'. " +
        "Only $allowed run while one is there."
}

Export-ModuleMember -Function Read-OldValue, Assert-Plain, Read-Store, Read-EnvSetting, Get-ComposeVariable,
    Find-UnknownName, Find-LinkSecret, Assert-KnownName, Resolve-RealPath, Test-Within, Test-InGitTree, Test-PlainPath,
    Get-MountedFolder, Assert-NotMounted, Assert-RepositoriesPath, Assert-SecretsFolder, New-SecretsFolder,
    Write-SecretsFile, New-Finding, Find-StraySecret, Assert-ComposeArguments, Add-ComposeDefault,
    Assert-MayRun
