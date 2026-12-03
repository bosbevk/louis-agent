<#
.SYNOPSIS
Writes secrets/secrets.env, the git-ignored file the code-review stack's compose services read their secrets from,
from your user secrets (dotnet user-secrets, id louis-agent): each key as compose passes it, Llm__Profiles__anthropic__ApiKey.
No value is ever printed.
config/ keeps only what git holds and your .env: the secrets.env it once wrote there goes, and any other file stops it.

.DESCRIPTION
  settings.ps1            writes secrets/secrets.env from the store, after any change to it
  settings.ps1 -Import    once: moves the old config/.env.secrets into the store under each setting's key, deletes
                          it when every name was known, then
                          writes the file; a name it doesn't know is listed, by name only, to move by hand
Set a secret with: dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey" "your key" --id louis-agent
#>
[CmdletBinding()]
param([switch]$Import)
$ErrorActionPreference = 'Stop'

# The store the coding programs share, and the file compose reads, in a folder of its own that every service which
# mounts the repository finds empty.
$Store = 'louis-agent'
$Config = Join-Path $PSScriptRoot '..\config'
$SecretsFolder = Join-Path $PSScriptRoot '..\secrets'
$Target = Join-Path $SecretsFolder 'secrets.env'

# The settings' keys of the names the old .env files used for a secret; a name with __ is a key already.
$Renamed = @{
    ANTHROPIC_API_KEY = 'Llm:Profiles:anthropic:ApiKey'; AGENT_API_KEY = 'Api:ApiKey'; ADMIN_API_KEY = 'Api:Admin:Key'
    MCP_API_KEY = 'Mcp:ApiKey'; TAVILY_API_KEY = 'Agent:TavilyApiKey'; GOOGLE_SEARCH_API_KEY = 'Agent:GoogleSearchApiKey'
    GOOGLE_SEARCH_ENGINE_ID = 'Agent:GoogleSearchEngineId'; RESEND_API_KEY = 'Packs:Leads:ApiKey'
    VISITOR_SALT = 'Api:Door:VisitorSalt'; NOW_GITHUB_TOKEN = 'Now:GitHubToken'; MONGO_URL = 'Api:Sessions:Url'
    SESSION_STORE_URL = 'Api:Sessions:Url'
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

function Read-Store {
    # The store's keys and values as `dotnet user-secrets list` prints them (`Key = value`), into a table, never shown.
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

if ($Import) {
    $old = Join-Path $Config '.env.secrets'
    if (-not (Test-Path $old)) { throw "There is no $old to move." }
    $moved = 0
    $unknown = @()
    foreach ($line in Get-Content $old) {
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
    # Once every value is in the store the old file goes, since the containers can read config/.
    if ($unknown.Count -eq 0) { Remove-Item $old }
}

# config/ holds only what git holds, since every container that mounts the repo can read it. The file this script
# wrote there before goes, by its exact name, since the store holds what it held; the .env compose reads, which names
# no secret, may stay; any other file stops it, named, never shown, and nothing else is deleted.
$Written = @('secrets.env')
$MayStay = @('.env')
$Written | ForEach-Object { Join-Path $Config $_ } | Where-Object { Test-Path $_ } | Remove-Item
$held = @(git -C $Config ls-files)
if ($LASTEXITCODE -ne 0) { throw "git could not list what it holds in $Config." }
$root = (Resolve-Path $Config).Path
$strays = @(Get-ChildItem $Config -Recurse -Force -File |
    ForEach-Object { $_.FullName.Substring($root.Length + 1).Replace('\', '/') } |
    Where-Object { $held -notcontains $_ -and $MayStay -notcontains $_ })
if ($strays.Count -gt 0) {
    throw "Files in config/ git doesn't hold, which the containers can read: $($strays -join ', '). Move a secret into the store (.env.secrets with -Import) and delete its file, or add a file that holds none to git."
}

# The .env that stays is compose's settings, which a child of the agent can read too, so it names no secret: a name
# in it that says key, secret, token or password stops the script, named, its value never read out.
$composeFile = Join-Path $Config '.env'
$secretNames = @(if (Test-Path $composeFile) {
    Get-Content $composeFile | ForEach-Object { ($_ -split '=', 2)[0].Trim() } |
        Where-Object { $_ -and -not $_.StartsWith('#') -and $_ -match 'KEY|SECRET|TOKEN|PASSWORD' }
})
if ($secretNames.Count -gt 0) {
    throw "config/.env names a secret, which the containers can read: $($secretNames -join ', '). Set it in the store, from which this script writes secrets/secrets.env, and take it out of .env."
}

# Each key as compose passes it to a container, one KEY=value line each, in UTF-8 with no byte-order mark.
$secrets = Read-Store
$lines = foreach ($key in $secrets.Keys) {
    Assert-Plain $key $secrets[$key]
    "$($key.Replace(':', '__'))=$($secrets[$key])"
}
# The hosts that aren't the API ask it for their skills, and send it its own key; and the API asks itself as its peer
# self, so that peer alone is sent the API's key too.
if ($secrets.Contains('Api:ApiKey')) {
    $lines = @($lines) + "Agent__SkillAuthorityApiKey=$($secrets['Api:ApiKey'])"
    $lines = @($lines) + "Agent__PeerKeys__self=$($secrets['Api:ApiKey'])"
}
New-Item -ItemType Directory -Force $SecretsFolder | Out-Null
[System.IO.File]::WriteAllText($Target, (@($lines) -join "`n") + "`n", [System.Text.UTF8Encoding]::new($false))
Write-Host "${Target}: $($secrets.Count) secret(s) from the store $Store, values not shown."
