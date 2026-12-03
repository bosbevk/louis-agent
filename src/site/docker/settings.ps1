<#
.SYNOPSIS
Writes secrets/secrets.site.env and secrets/secrets.framework.env, the git-ignored files the two sites' compose services
read their secrets from, each from its site's user secrets (dotnet user-secrets, ids louis-agent-site and
louis-agent-framework): each key as compose passes it, Llm__Profiles__anthropic__ApiKey. No value is ever printed.
config/ keeps only what git holds: the secrets.site.env and secrets.framework.env it once wrote there go, and any other
file stops it.

.DESCRIPTION
  settings.ps1            writes both files from the stores, after any change to them
  settings.ps1 -Import    once: moves the old config/.env.secrets into the site's store and config/.env.secrets.framework
                          into the framework's, under each setting's key, then writes the files; a name it doesn't
                          know is listed, by name only, to move by hand
Set a secret with: dotnet user-secrets set "Api:ApiKey" "its key" --id louis-agent-site
A key under Deploy: is the release's alone (deploy.ps1), never a container's, so it stays out of the files.
#>
[CmdletBinding()]
param([switch]$Import)
$ErrorActionPreference = 'Stop'

$Config = Join-Path $PSScriptRoot '..\config'
# The files compose reads, in a folder of their own that every agent container which mounts the repo finds empty.
$SecretsFolder = Join-Path $PSScriptRoot '..\secrets'
# Each site's store, the file compose reads for it, and the old file -Import moves into it.
$Sites = @(
    @{ Store = 'louis-agent-site'; Target = 'secrets.site.env'; Old = '.env.secrets' }
    @{ Store = 'louis-agent-framework'; Target = 'secrets.framework.env'; Old = '.env.secrets.framework' }
)

# The settings' keys of the names the old .env files used for a secret; a name with __ is a key already.
$Renamed = @{
    ANTHROPIC_API_KEY = 'Llm:Profiles:anthropic:ApiKey'; AGENT_API_KEY = 'Api:ApiKey'; ADMIN_API_KEY = 'Api:Admin:Key'
    RESEND_API_KEY = 'Packs:Leads:ApiKey'; VISITOR_SALT = 'Api:Door:VisitorSalt'; NOW_GITHUB_TOKEN = 'Now:GitHubToken'
    SESSION_STORE_URL = 'Api:Sessions:Url'; CHATS_DATABASE_PASSWORD = 'Deploy:ChatsDatabasePassword'
    AUTH_GOOGLE_CLIENT_ID = 'Accounts:Google:ClientId'; AUTH_GOOGLE_CLIENT_SECRET = 'Accounts:Google:ClientSecret'
    AUTH_MICROSOFT_CLIENT_ID = 'Accounts:Microsoft:ClientId'; AUTH_MICROSOFT_CLIENT_SECRET = 'Accounts:Microsoft:ClientSecret'
    AUTH_LINKEDIN_CLIENT_ID = 'Accounts:LinkedIn:ClientId'; AUTH_LINKEDIN_CLIENT_SECRET = 'Accounts:LinkedIn:ClientSecret'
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
    $lines = @(& dotnet user-secrets list --id $Store)
    if ($LASTEXITCODE -ne 0) { throw "Could not read the store $Store." }
    foreach ($line in $lines) {
        $at = $line.IndexOf(' = ')
        if ($at -gt 0) { $table[$line.Substring(0, $at)] = $line.Substring($at + 3) }
    }
    return $table
}

function Move-OldFile([string]$Old, [string]$Store) {
    # Each secret of an old .env file into the store under its setting's key; the names it doesn't know, listed.
    if (-not (Test-Path $Old)) { Write-Host "No $Old to move."; return }
    $moved = 0
    $unknown = @()
    foreach ($line in Get-Content $Old) {
        $at = $line.IndexOf('=')
        if ($line.TrimStart().StartsWith('#') -or $at -le 0) { continue }
        $name = $line.Substring(0, $at).Trim()
        $value = Read-OldValue $line.Substring($at + 1)
        if ($value.Length -eq 0) { continue }
        $key = if ($name.Contains('__')) { $name.Replace('__', ':') } elseif ($Renamed.Contains($name)) { $Renamed[$name] } else { $null }
        if (-not $key) { $unknown += $name; continue }
        & dotnet user-secrets set $key $value --id $Store | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Could not set $key in the store $Store." }
        $moved++
    }
    Write-Host "$moved secret(s) moved into the store $Store, values not shown."
    if ($unknown.Count -gt 0) { Write-Host "Not moved, set each by hand under its setting's key: $($unknown -join ', ')" }
    # Once every value is in the store the old file goes, since the agents' containers can read config/.
    if ($unknown.Count -eq 0) { Remove-Item $Old }
}

if ($Import) { foreach ($site in $Sites) { Move-OldFile (Join-Path $Config $site.Old) $site.Store } }

# config/ holds only what git holds, since every agent container that mounts the repo can read it. The files this
# script wrote there before go, by their exact names, since the stores hold what they held; any other file stops it,
# named, never shown, and nothing else is deleted.
$Written = @('secrets.site.env', 'secrets.framework.env')
$MayStay = @()
$Written | ForEach-Object { Join-Path $Config $_ } | Where-Object { Test-Path $_ } | Remove-Item
$held = @(git -C $Config ls-files)
if ($LASTEXITCODE -ne 0) { throw "git could not list what it holds in $Config." }
$root = (Resolve-Path $Config).Path
$strays = @(Get-ChildItem $Config -Recurse -Force -File |
    ForEach-Object { $_.FullName.Substring($root.Length + 1).Replace('\', '/') } |
    Where-Object { $held -notcontains $_ -and $MayStay -notcontains $_ })
if ($strays.Count -gt 0) {
    throw "Files in config/ git doesn't hold, which the agents' containers can read: $($strays -join ', '). Move a secret into its site's store (.env.secrets and .env.secrets.framework with -Import) and delete its file, or add a file that holds none to git."
}

New-Item -ItemType Directory -Force $SecretsFolder | Out-Null
foreach ($site in $Sites) {

    # Each key as compose passes it to a container, one KEY=value line each, in UTF-8 with no byte-order mark; the
    # release's own keys stay out.
    $secrets = Read-Store $site.Store
    $kept = @($secrets.Keys | Where-Object { -not $_.StartsWith('Deploy:') })
    $lines = foreach ($key in $kept) {
        Assert-Plain $key $secrets[$key]
        "$($key.Replace(':', '__'))=$($secrets[$key])"
    }
    $target = Join-Path $SecretsFolder $site.Target
    [System.IO.File]::WriteAllText($target, (@($lines) -join "`n") + "`n", [System.Text.UTF8Encoding]::new($false))
    Write-Host "${target}: $($kept.Count) secret(s) from the store $($site.Store), values not shown."
}
