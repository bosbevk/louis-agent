<#
.SYNOPSIS
Writes secrets.api.env, secrets.sql.env and secrets.mongo.env, the files the starter's three compose services read
their secrets from, into the folder config/.env names as STARTER_SECRETS_FOLDER, from the starter's user secrets
(dotnet user-secrets, id louis-agent-starter). No value is ever printed. The folder must be absolute and, as it really
resolves, outside this repository and outside any git work tree. It is made when missing, on Linux for you alone. The
store is read and checked before any file is replaced.

.DESCRIPTION
  settings.ps1            writes the three files from the store, after any change to it
Set each once, the two passwords ones you make up for this stack alone. The API starts only with both its own key and
the model's:
  dotnet user-secrets set "Api:ApiKey" "its key" --id louis-agent-starter
  dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey" "the model's key" --id louis-agent-starter
  dotnet user-secrets set "Stack:SqlPassword" "a password" --id louis-agent-starter
  dotnet user-secrets set "Stack:MongoPassword" "another" --id louis-agent-starter
Each database gets its own password alone. The API gets every other key as compose passes it, Api__ApiKey, and the two
databases' addresses inside the stack, made from the passwords, so the addresses the store keeps for a run on the PC
stay out. A database takes its password the first time it starts on an empty volume, and keeps that one.
#>
#Requires -Version 7
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../../../src/tools/StackSecrets/StackSecrets.psd1') -Force

# This repository, the .env that names where the files go, and the store they are written from.
$Clone = Join-Path $PSScriptRoot '../../..'
$EnvFile = Join-Path $PSScriptRoot '../config/.env'
$Store = 'louis-agent-starter'

# The keys that are the stack's own, and those it gives the API a value of its own for.
$SqlKey = 'Stack:SqlPassword'
$MongoKey = 'Stack:MongoPassword'
$MadeHere = @('Accounts:SqlUrl', 'Api:Sessions:Url')

function Read-Password([System.Collections.IDictionary]$Secrets, [string]$Key) {
    # A database's password: long enough and of the kinds SQL Server asks for, and only characters that mean nothing
    # in an address or to compose, so it reaches every service as it is. The refusal names the key, never the value.
    $password = $Secrets.Contains($Key) ? $Secrets[$Key] : ''
    $fits = $password -cmatch '^[A-Za-z0-9._~-]{12,128}$' -and $password -cmatch '[a-z]' -and
        $password -cmatch '[0-9]' -and $password -cmatch '[A-Z._~-]'
    if ($fits) { return $password }
    $kinds = 'small letters, digits, and capitals or one of . _ ~ -, and nothing else'
    throw "$Key in the store $Store must be 12 to 128 characters: $kinds. Set it with dotnet user-secrets."
}

# The .env is compose's settings, so it names only the folder and what the compose file reads.
Assert-KnownName $EnvFile (Join-Path $PSScriptRoot 'docker-compose.yml') 'STARTER_SECRETS_FOLDER'

# The folder the files go in, checked before anything is read from the store or written, and under no folder a
# container mounts.
$SecretsFolder = Assert-SecretsFolder 'STARTER_SECRETS_FOLDER' (Read-EnvSetting $EnvFile 'STARTER_SECRETS_FOLDER') `
    $Clone $null
Assert-NotMounted 'STARTER_SECRETS_FOLDER' $SecretsFolder

$secrets = Read-Store $Store
$sqlPassword = Read-Password $secrets $SqlKey
$mongoPassword = Read-Password $secrets $MongoKey

# The API's own keys as compose passes them, then the databases' addresses on the compose network. SQL Server's
# certificate there is one it made itself, so the traffic is encrypted and the certificate isn't checked.
$kept = @($secrets.Keys | Where-Object { -not $_.StartsWith('Stack:') -and $MadeHere -notcontains $_ })
$api = @(foreach ($key in $kept) {
    Assert-Plain $key $secrets[$key]
    "$($key.Replace(':', '__'))=$($secrets[$key])"
})
$api += "Accounts__SqlUrl=Server=sql;Database=LouisAgentStarter;User Id=sa;Password=$sqlPassword;" +
    'Encrypt=true;TrustServerCertificate=true'
$api += "Api__Sessions__Url=mongodb://starter:$mongoPassword@mongo:27017/?authSource=admin"

$files = [ordered]@{
    'secrets.api.env' = $api
    'secrets.sql.env' = @("MSSQL_SA_PASSWORD=$sqlPassword")
    'secrets.mongo.env' = @("MONGO_INITDB_ROOT_PASSWORD=$mongoPassword")
}
New-SecretsFolder $SecretsFolder
foreach ($file in $files.Keys) {
    $target = Join-Path $SecretsFolder $file
    Write-SecretsFile $target (($files[$file] -join "`n") + "`n")
    Write-Host "${target}: $($files[$file].Count) secret(s) from the store $Store, values not shown."
}
