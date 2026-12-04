<#
.SYNOPSIS
Runs docker compose for the framework's two websites, the one way a repository workflow starts them: compose gets
this stack's file and config/.env by their full paths, then your arguments as you gave them.
It checks SITE_SECRETS_FOLDER as settings.ps1 does and hands compose that folder, whatever your shell holds. While a
file named like a secret (.env of any kind, secrets*, *.pem, *.key, *.pfx; examples, a stack's config/.env that names
no secret and files git holds aside) lies in this repository, it names each on stderr, never reading it, and runs only
down, stop, build, config, ps, logs and images. What lies elsewhere under the coding stack's REPOSITORIES_PATH is that
stack's up.ps1 to find, since it alone mounts it. What compose prints and its exit code pass through; this script
prints nothing of its own on stdout.

.DESCRIPTION
  up.ps1 up -d --build                  builds and starts both sites
  up.ps1 down                           stops them, even while a file is found
#>
#Requires -Version 7
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../../tools/StackSecrets/StackSecrets.psm1') -Force

# This repository, and the sites' compose file and .env, by their full paths so any folder may start them.
$Clone = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$ComposeFile = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'docker-compose.yml'))
$EnvFile = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../config/.env'))

# The folder the secrets are read from, checked, and what lies in this repository.
$SecretsFolder = Assert-SecretsFolder 'SITE_SECRETS_FOLDER' (Read-EnvSetting $EnvFile 'SITE_SECRETS_FOLDER') `
    $Clone $null
$found = @(Find-StraySecret @($Clone))
$command = @($args | Where-Object { -not "$_".StartsWith('-') } | Select-Object -First 1)
Assert-MayRun $found "$command"

# Compose reads the folder from its own environment, set here over anything the shell held.
$env:SITE_SECRETS_FOLDER = $SecretsFolder
& docker compose -f $ComposeFile --env-file $EnvFile @args
exit $LASTEXITCODE
