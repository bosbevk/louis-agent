<#
.SYNOPSIS
Where a stack's secrets live: the folder outside every repository the agent can reach, checked and made, the
store a file is written from, and the .env compose reads, which names no secret.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The folders compose reads the secrets from, which only a stack's door hands it, from the checked folder; a .env that
# set one would let compose start without the door.
$DoorOnly = @('STACK_SECRETS_FOLDER', 'SITE_STACK_SECRETS_FOLDER')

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

Export-ModuleMember -Function Read-OldValue, Assert-Plain, Read-Store, Read-EnvSetting, Get-ComposeVariable,
    Find-UnknownName, Assert-KnownName, Get-MountedFolder, Assert-NotMounted, Assert-RepositoriesPath,
    Assert-SecretsFolder, New-SecretsFolder, Write-SecretsFile
