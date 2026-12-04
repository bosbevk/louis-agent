<#
.SYNOPSIS
What every stack's settings and start scripts share about where its secrets live: the folder outside every repository
the agent can reach, the store a file is written from, and the .env compose reads, which names no secret.
Nothing here writes to stdout, so a script that starts a stack keeps stdout for compose alone.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The settings whose names say secret but hold only where the secrets are: the one name of each stack's folder.
$NotSecret = @('SECRETS_FOLDER', 'SITE_SECRETS_FOLDER')

# A name in a .env that says it holds a secret.
$SecretWords = 'KEY|SECRET|TOKEN|PASSWORD'

# A file named as secrets are kept: a .env of any kind, a secrets file, a key or a certificate; and the examples,
# which hold none.
$SecretFileName = '^(\.env(\..+)?|secrets.*|.+\.(pem|key|pfx))$'
$ExampleName = '\.(example|sample)$'

# The folders a scan never walks: git's own, and packages restored from the web.
$SkippedFolders = '[\\/](\.git|node_modules)[\\/]'

# The compose commands that start nothing, so they may run while a file named like a secret is still found.
$WhileFound = @('down', 'stop', 'build', 'config', 'ps', 'logs', 'images')

# Compose's own options that take a value as the next word, as docker compose --help lists them.
$TakesAValue = @('--ansi', '--env-file', '-f', '--file', '--parallel', '--profile', '--progress',
    '--project-directory', '-p', '--project-name')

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

function Find-SecretName([string]$EnvFile) {
    # The names in a .env that say key, secret, token or password, save the exact names of the secrets' folders;
    # their values are never read out.
    if (-not (Test-Path -LiteralPath $EnvFile)) { return @() }
    return @(Get-Content -LiteralPath $EnvFile | ForEach-Object { ($_ -split '=', 2)[0].Trim() } |
        Where-Object { $_ -and -not $_.StartsWith('#') -and $_ -match $SecretWords -and $NotSecret -cnotcontains $_ })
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

function Assert-RepositoriesPath([string]$Folder) {
    # The repositories folder the coding stack mounts, checked: given and absolute, since compose would resolve a
    # relative one from its own folder, and as it really resolves, so the door hands compose the folder it scanned.
    if (-not $Folder) { throw 'REPOSITORIES_PATH isn''t set in config/.env: set it to the folder of your repositories.' }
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

function Test-Tracked([string]$File) {
    # Whether git holds the file in its repository, which makes it a file the repository shares, not a secret kept.
    & git -C (Split-Path $File -Parent) ls-files --error-unmatch -- (Split-Path $File -Leaf) 2>$null | Out-Null
    return $LASTEXITCODE -eq 0
}

function Find-StraySecret([string[]]$Roots) {
    # Every file under the folders named as secrets are kept that git doesn't hold, in a repository or loose, an
    # example aside, and a stack's config/.env aside when it names no secret: each path, its content never read.
    $options = [IO.EnumerationOptions]::new()
    $options.RecurseSubdirectories = $true
    $options.IgnoreInaccessible = $true
    $options.AttributesToSkip = [IO.FileAttributes]::ReparsePoint
    $found = [Collections.Generic.List[string]]::new()
    foreach ($root in @($Roots | Where-Object { $_ -and (Test-Path -LiteralPath $_) })) {
        foreach ($file in [IO.Directory]::EnumerateFiles([IO.Path]::GetFullPath($root), '*', $options)) {
            if ($file -match $SkippedFolders -or $found.Contains($file)) { continue }
            $name = [IO.Path]::GetFileName($file)
            if ($name -notmatch $SecretFileName -or $name -match $ExampleName) { continue }
            $inConfig = (Split-Path (Split-Path $file -Parent) -Leaf) -eq 'config'
            if ($name -eq '.env' -and $inConfig -and @(Find-SecretName $file).Count -eq 0) { continue }
            if (Test-Tracked $file) { continue }
            $found.Add($file)
        }
    }
    return $found.ToArray()
}

function Find-ComposeCommand([string[]]$Arguments) {
    # The command is the first word that is neither one of compose's options nor the value one of them takes.
    for ($at = 0; $at -lt $Arguments.Count; $at++) {
        $word = $Arguments[$at]
        if ($TakesAValue -ccontains $word) { $at++; continue }
        if (-not $word.StartsWith('-')) { return $word }
    }
    return ''
}

function Assert-MayRun([string[]]$Found, [string]$Command) {
    # While a file named like a secret is found, each is named on stderr and only a command that starts nothing
    # runs; any other, or one not known, is refused.
    if ($Found.Count -eq 0) { return }
    foreach ($path in $Found) {
        [Console]::Error.WriteLine("A file named like a secret, which the agent's containers can read: $path")
    }
    if ($WhileFound -ccontains $Command) { return }
    $allowed = $WhileFound -join ', '
    throw "Move each file above out of every repository the agent can reach, or delete it, before '$Command'. " +
        "Only $allowed run while one is there."
}

Export-ModuleMember -Function Read-OldValue, Assert-Plain, Read-Store, Read-EnvSetting, Find-SecretName,
    Resolve-RealPath, Test-Within, Test-InGitTree, Assert-RepositoriesPath, Assert-SecretsFolder, New-SecretsFolder, Write-SecretsFile,
    Find-StraySecret, Find-ComposeCommand, Assert-MayRun
