<#
.SYNOPSIS
Writes secrets.site.env and secrets.framework.env, the files the two sites' compose services read their secrets from,
into the folder config/.env names as SITE_SECRETS_FOLDER, each from its site's user secrets (dotnet user-secrets, ids
louis-agent-site and louis-agent-framework): each key as compose passes it, Llm__Profiles__anthropic__ApiKey. No value
is ever printed. The folder must be absolute and, as it really resolves, outside this repository and outside any git
work tree. It is made when missing, on Linux for you alone. Both stores are read before either file is replaced.
config/ keeps only what git holds and your .env: the secrets.site.env and secrets.framework.env it once wrote there
go, and any other file stops it.

.DESCRIPTION
  settings.ps1            writes both files into SITE_SECRETS_FOLDER from the stores, after any change to them
  settings.ps1 -Import    once: moves the old config/.env.secrets into the site's store and config/.env.secrets.framework
                          into the framework's, under each setting's key, then writes the files; a name it doesn't
                          know is listed, by name only, to move by hand
Set a secret with: dotnet user-secrets set "Api:ApiKey" "its key" --id louis-agent-site
A key under Deploy: is the release's alone (deploy.ps1), never a container's, so it stays out of the files.
#>
#Requires -Version 7
[CmdletBinding()]
param([switch]$Import)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../../tools/StackSecrets/StackSecrets.psd1') -Force

# This repository, and its config folder, whose .env names where the files go.
$Clone = Join-Path $PSScriptRoot '../../..'
$Config = Join-Path $PSScriptRoot '../config'
$composeFile = Join-Path $Config '.env'
# Each site's store, the file compose reads for it, the old file -Import moves into it, and whether its agents ask
# its own API as their peer self.
$Sites = @(
    @{ Store = 'louis-agent-site'; Target = 'secrets.site.env'; Old = '.env.secrets'; AsksItself = $true }
    @{ Store = 'louis-agent-framework'; Target = 'secrets.framework.env'; Old = '.env.secrets.framework'
        AsksItself = $false }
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
$MayStay = @('.env')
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

# The .env that stays is compose's settings, so it names only SITE_SECRETS_FOLDER and what the sites' compose file
# reads: any other name stops the script, named, its value never read out.
Assert-KnownName $composeFile (Join-Path $PSScriptRoot 'docker-compose.yml') 'SITE_SECRETS_FOLDER'

# The folder the files go in, checked before anything is read from the stores or written: outside this repository,
# and under no folder a container mounts, the coding stack's repositories too, so it needs nothing of the
# demos.
$SecretsFolder = Assert-SecretsFolder 'SITE_SECRETS_FOLDER' (Read-EnvSetting $composeFile 'SITE_SECRETS_FOLDER') `
    $Clone $null
Assert-NotMounted 'SITE_SECRETS_FOLDER' $SecretsFolder

# Each key as compose passes it to a container, one KEY=value line each, in UTF-8 with no byte-order mark; the
# release's own keys stay out. Both stores are read before either file is written, so one that can't be read leaves
# both files as they were.
$files = foreach ($site in $Sites) {
    $secrets = Read-Store $site.Store
    # A site that asks itself writes its self peer's key from its API's key below, so the store's copy, kept for a
    # run from Rider, stays out and the file names it once. The sonnet profile's key is written from the anthropic
    # key below the same way, so a store's own copy of it stays out too.
    $fromAnthropic = $secrets.Contains('Llm:Profiles:anthropic:ApiKey')
    $kept = @($secrets.Keys | Where-Object {
        -not $_.StartsWith('Deploy:') -and -not ($site.AsksItself -and $_ -eq 'Agent:PeerKeys:self') -and
            -not ($fromAnthropic -and $_ -eq 'Llm:Profiles:sonnet:ApiKey')
    })
    $lines = foreach ($key in $kept) {
        Assert-Plain $key $secrets[$key]
        "$($key.Replace(':', '__'))=$($secrets[$key])"
    }
    # The sonnet profile runs on the anthropic profile's key, written from the store's one copy, so a key rotated in
    # the store reaches both profiles.
    if ($fromAnthropic) {
        Assert-Plain 'Llm:Profiles:sonnet:ApiKey' $secrets['Llm:Profiles:anthropic:ApiKey']
        $lines = @($lines) + "Llm__Profiles__sonnet__ApiKey=$($secrets['Llm:Profiles:anthropic:ApiKey'])"
    }
    # A site that asks itself sends that peer alone its API's key, written from the store's one copy, so a key
    # rotated in the store reaches both.
    if ($site.AsksItself -and $secrets.Contains('Api:ApiKey')) {
        $lines = @($lines) + "Agent__PeerKeys__self=$($secrets['Api:ApiKey'])"
    }
    @{
        Target = (Join-Path $SecretsFolder $site.Target); Text = (@($lines) -join "`n") + "`n"
        Count = $kept.Count; Store = $site.Store
    }
}
New-SecretsFolder $SecretsFolder
foreach ($file in $files) {
    Write-SecretsFile $file.Target $file.Text
    Write-Host "$($file.Target): $($file.Count) secret(s) from the store $($file.Store), values not shown."
}
