<#
.SYNOPSIS
Runs docker compose for the starter's stack, the one way it is started: compose gets this stack's file and config/.env
by their full paths, then your arguments, once every option before the command, the command and each of its options is
one it knows, so none reaches a host file, a host folder or the environment.
It checks STARTER_SECRETS_FOLDER as settings.ps1 does and hands compose that folder as STARTER_STACK_SECRETS_FOLDER,
which only this script sets. While a file named like a secret (.env of any kind, *.env, .envrc, .secrets, secrets with
no letter after it, an SSH key, credentials.json, *.pem, *.key, *.pfx; templates and a stack's config/.env aside),
tracked by git or not, a link that could lead to one, or a folder it can't read, lies in this repository, it names each
on stderr, never reading it, and runs only down, stop, config, ps, logs and images, since the build sends this
repository to Docker. What compose prints and its exit code pass through; this script prints nothing of its own on
stdout.

.DESCRIPTION
  up.ps1 up -d --build                  builds and starts the API, SQL Server and MongoDB
  up.ps1 down                           stops them and keeps what they hold, even while a file is found
#>
#Requires -Version 7
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../../../src/tools/StackSecrets/StackSecrets.psd1') -Force

# What compose is asked for, refused when it names a file or a folder of its own or reaches a host one.
[string[]]$arguments = $args
$command = Assert-ComposeArguments $arguments

# This repository as it really is, through any link it was reached by, and the starter's compose file and .env in it
# by their full paths, so any folder may start it and every path is compared as the scan finds it.
$Clone = Resolve-RealPath ([IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..')))
$ComposeFile = [IO.Path]::GetFullPath((Join-Path $Clone 'demos/starter/docker/docker-compose.yml'))
$EnvFile = [IO.Path]::GetFullPath((Join-Path $Clone 'demos/starter/config/.env'))

# The folder the secrets are read from, checked, and what lies in this repository.
Assert-KnownName $EnvFile $ComposeFile 'STARTER_SECRETS_FOLDER'
$SecretsFolder = Assert-SecretsFolder 'STARTER_SECRETS_FOLDER' (Read-EnvSetting $EnvFile 'STARTER_SECRETS_FOLDER') `
    $Clone $null
# A stack's .env sits in a config folder of this repository; no container of the starter's mounts the repository, and
# its .dockerignore keeps every .env out of an image.
$stackEnv = {
    param($File)
    (Split-Path $File -Leaf) -ceq '.env' -and (Split-Path (Split-Path $File) -Leaf) -ceq 'config'
}
$found = @(Find-StraySecret @($Clone) $stackEnv)
Assert-MayRun $found $command $Clone

# Compose reads the secrets from a folder only this script hands it, from the checked one, so compose started any
# other way stops.
$env:STARTER_STACK_SECRETS_FOLDER = $SecretsFolder
[string[]]$arguments = Add-ComposeDefault $arguments $command
& docker compose -f $ComposeFile --env-file $EnvFile @arguments
exit $LASTEXITCODE
