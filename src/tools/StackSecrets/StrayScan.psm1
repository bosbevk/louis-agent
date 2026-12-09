<#
.SYNOPSIS
What a stack's door finds where the agent's containers can read: every file named like a secret, every link
that could reach one unseen and every folder it can't read, and which commands may run while one is found.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# A file named as secrets are kept, the same names the file tools hide (SensitiveFiles) and the build leaves out
# (.dockerignore): a .env of any kind, direnv's .envrc and act's .secrets, a secrets file ("secrets" as a whole
# stem, followed by nothing or by anything but a letter, so code named SecretStore is not one), an SSH key,
# credentials.json, a key or a certificate; and the templates, which hold none.
$SecretFileName = '^(\.env(\..+)?|\.envrc|\.secrets|.+\.env|secrets([^a-z].*)?|id_rsa|id_ed25519|credentials\.json|.+\.(pem|key|pfx))$'
$ExampleName = '\.(example|sample|template)$'

# The folders a scan never goes into: git's own, and packages restored from the web, Node's and Python's.
$SkippedFolders = @('.git', 'node_modules', 'site-packages')

# The compose commands that start nothing, so they may run while a file named like a secret is still found.
$WhileFound = @('down', 'stop', 'build', 'config', 'ps', 'logs', 'images')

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

Export-ModuleMember -Function Test-SecretName, New-Finding, Find-LinkSecret, Find-StraySecret, Assert-MayRun
