<#
.SYNOPSIS
Writes config/secrets.env, the git-ignored file the code-review stack's compose services read their secrets from,
from your user secrets (dotnet user-secrets, id louis-agent): each key as compose passes it, Llm__Profiles__anthropic__ApiKey.
No value is ever printed.

.DESCRIPTION
  settings.ps1            writes config/secrets.env from the store, after any change to it
  settings.ps1 -Import    once: moves the old config/.env.secrets into the store under each setting's key, then
                          writes the file; a name it doesn't know is listed, by name only, to move by hand
Set a secret with: dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey" "your key" --id louis-agent
#>
[CmdletBinding()]
param([switch]$Import)
$ErrorActionPreference = 'Stop'

# The store the coding programs share, and the file compose reads beside it.
$Store = 'louis-agent'
$Config = Join-Path $PSScriptRoot '..\config'
$Target = Join-Path $Config 'secrets.env'

# The settings' keys of the names the old .env files used for a secret; a name with __ is a key already.
$Renamed = @{
    ANTHROPIC_API_KEY = 'Llm:Profiles:anthropic:ApiKey'; AGENT_API_KEY = 'Api:ApiKey'; ADMIN_API_KEY = 'Api:Admin:Key'
    MCP_API_KEY = 'Mcp:ApiKey'; TAVILY_API_KEY = 'Agent:TavilyApiKey'; GOOGLE_SEARCH_API_KEY = 'Agent:GoogleSearchApiKey'
    GOOGLE_SEARCH_ENGINE_ID = 'Agent:GoogleSearchEngineId'; RESEND_API_KEY = 'Packs:Leads:ApiKey'
    VISITOR_SALT = 'Api:Door:VisitorSalt'; NOW_GITHUB_TOKEN = 'Now:GitHubToken'; MONGO_URL = 'Api:Sessions:Url'
    SESSION_STORE_URL = 'Api:Sessions:Url'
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
        $value = $line.Substring($at + 1).Trim()
        if ($value.Length -eq 0) { continue }
        $key = if ($name.Contains('__')) { $name.Replace('__', ':') } elseif ($Renamed.Contains($name)) { $Renamed[$name] } else { $null }
        if (-not $key) { $unknown += $name; continue }
        & dotnet user-secrets set $key $value --id $Store | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Could not set $key in the store $Store." }
        $moved++
    }
    Write-Host "$moved secret(s) moved into the store $Store, values not shown."
    if ($unknown.Count -gt 0) { Write-Host "Not moved, set each by hand under its setting's key: $($unknown -join ', ')" }
}

# Each key as compose passes it to a container, one KEY=value line each, in UTF-8 with no byte-order mark.
$secrets = Read-Store
$lines = foreach ($key in $secrets.Keys) { "$($key.Replace(':', '__'))=$($secrets[$key])" }
[System.IO.File]::WriteAllText($Target, (@($lines) -join "`n") + "`n", [System.Text.UTF8Encoding]::new($false))
Write-Host "${Target}: $($secrets.Count) secret(s) from the store $Store, values not shown."
