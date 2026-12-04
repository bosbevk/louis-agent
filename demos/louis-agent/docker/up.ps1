<#
.SYNOPSIS
Runs docker compose for the code-review stack, the one way a repository workflow starts it: compose gets this
stack's file and config/.env by their full paths, then your arguments as you gave them.
It checks SECRETS_FOLDER as settings.ps1 does and hands compose that folder, whatever your shell holds. While a file
named like a secret (.env of any kind, secrets*, *.pem, *.key, *.pfx; examples, a stack's config/.env that names no
secret and files git holds aside) lies anywhere under this repository or REPOSITORIES_PATH, which the agent's
containers mount, it names each on stderr, never reading it, and runs only down, stop, build, config, ps, logs and
images. What compose prints and its exit code pass through; this script prints nothing of its own on stdout.

.DESCRIPTION
  up.ps1 up -d                          starts the stack
  up.ps1 run --rm -T acp-server         starts Rider's agent, as its template does
  up.ps1 down                           stops it, even while a file is found
#>
#Requires -Version 7
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../../../src/tools/StackSecrets/StackSecrets.psm1') -Force

# This repository, and the stack's compose file and .env, by their full paths so any folder may start it.
$Clone = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$ComposeFile = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'docker-compose.yml'))
$EnvFile = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../config/.env'))

# The folder the secrets are read from, checked, and what lies where the containers can read.
$Repositories = Assert-RepositoriesPath (Read-EnvSetting $EnvFile 'REPOSITORIES_PATH')
$SecretsFolder = Assert-SecretsFolder 'SECRETS_FOLDER' (Read-EnvSetting $EnvFile 'SECRETS_FOLDER') $Clone $Repositories
$found = @(Find-StraySecret @($Clone, $Repositories))
Assert-MayRun $found (Find-ComposeCommand ([string[]]$args))

# Compose reads both folders from its own environment, set here over anything the shell held, so it mounts the
# repositories that were scanned and reads the secrets from the folder that was checked.
$env:SECRETS_FOLDER = $SecretsFolder
$env:REPOSITORIES_PATH = $Repositories
& docker compose -f $ComposeFile --env-file $EnvFile @args
exit $LASTEXITCODE
