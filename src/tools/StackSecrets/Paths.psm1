<#
.SYNOPSIS
How a stack's scripts compare paths: a folder as it really is through every link, whether one lies in
another, whether it is in a git tree, and whether it is written the one plain way.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Resolve-RealPath([string]$Path) {
    # The path a folder really is: made whole, each part that exists followed through its link or junction, so a
    # name that leads into a repository by another way is caught. A part that doesn't exist yet, or that you may
    # not look into, is kept as given, since a folder you can't reach can't hold yours and only root links there.
    $full = [IO.Path]::GetFullPath($Path)
    $root = [IO.Path]::GetPathRoot($full)
    $current = $root
    foreach ($part in $full.Substring($root.Length).Split([IO.Path]::DirectorySeparatorChar,
            [StringSplitOptions]::RemoveEmptyEntries)) {
        $next = Join-Path $current $part
        try { $seen = Test-Path -LiteralPath $next } catch [UnauthorizedAccessException] { $seen = $false }
        if ($seen) {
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

Export-ModuleMember -Function Resolve-RealPath, Test-Within, Test-InGitTree, Test-PlainPath
