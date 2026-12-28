<#
.SYNOPSIS
Runs docker compose for the code-review stack, the one way a repository workflow starts it: compose gets this
stack's file and config/.env by their full paths, then your arguments, once every option before the command, the
command and each of its options is one it knows, so none reaches a host file, a host folder or the environment.
It checks SECRETS_FOLDER as settings.ps1 does and hands compose that folder as STACK_SECRETS_FOLDER, which only
this script sets. While a file named like a secret (.env of any kind, *.env, .envrc, .secrets, secrets with no
letter after it, an SSH key, credentials.json, *.pem, *.key, *.pfx; templates and this clone's three stacks'
config/.env aside, while each names only what its compose file reads), tracked by git or not, a link that could
lead to one, or a folder it can't read, lies anywhere under this repository or REPOSITORIES_PATH, which the agent's
containers mount, it names each on stderr, never reading it, and runs only down, stop, build, config, ps, logs and
images, build only while none lies in this repository, which the build sends to Docker. What compose prints and its
exit code pass through; this script prints nothing of its own on stdout.

.DESCRIPTION
  up.ps1 up -d                          starts the stack
  up.ps1 run --rm -T acp-server         starts Rider's agent, as its template does
  up.ps1 down                           stops it, even while a file is found
#>
#Requires -Version 7
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../../../src/tools/StackSecrets/StackSecrets.psd1') -Force

# What compose is asked for, refused when it names a file or a folder of its own or reaches a host one.
[string[]]$arguments = $args
$command = Assert-ComposeArguments $arguments

# This repository as it really is, through any link it was reached by, and the stack's compose file and .env in it
# by their full paths, so any folder may start it and every path is compared as the scan finds it.
$Clone = Resolve-RealPath ([IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..')))
$ComposeFile = [IO.Path]::GetFullPath((Join-Path $Clone 'demos/louis-agent/docker/docker-compose.yml'))
$EnvFile = [IO.Path]::GetFullPath((Join-Path $Clone 'demos/louis-agent/config/.env'))

# This clone's other stacks, the sites' and the starter's: the agent's containers can read each one's .env as well, so
# it is held to what that stack's own compose file reads.
$OtherStacks = @(
    @{ Folder = 'src/site'; Setting = 'SITE_SECRETS_FOLDER' }
    @{ Folder = 'demos/starter'; Setting = 'STARTER_SECRETS_FOLDER' }
) | ForEach-Object {
    @{
        EnvFile = [IO.Path]::GetFullPath((Join-Path $Clone "$($_.Folder)/config/.env"))
        ComposeFile = [IO.Path]::GetFullPath((Join-Path $Clone "$($_.Folder)/docker/docker-compose.yml"))
        Setting = $_.Setting
    }
}

# The .env names only what compose reads, and the folders are checked.
Assert-KnownName $EnvFile $ComposeFile 'SECRETS_FOLDER'
$Repositories = Assert-RepositoriesPath (Read-EnvSetting $EnvFile 'REPOSITORIES_PATH')
$SecretsFolder = Assert-SecretsFolder 'SECRETS_FOLDER' (Read-EnvSetting $EnvFile 'SECRETS_FOLDER') $Clone $Repositories

# What lies where the containers can read: every file named like a secret, the three stacks' own .env files of this
# clone aside, and another stack's too once it names what its compose file doesn't read.
$StackEnvFiles = @($EnvFile) + @($OtherStacks | ForEach-Object { $_.EnvFile })
$ownEnv = {
    param($File)
    (Split-Path $File -Leaf) -ceq '.env' -and @($StackEnvFiles | Where-Object { Test-Within $File $_ }).Count -gt 0
}
$found = @(Find-StraySecret @($Clone, $Repositories) $ownEnv)
foreach ($stack in $OtherStacks) {
    $unknown = @(Find-UnknownName $stack.EnvFile $stack.ComposeFile $stack.Setting)
    if ($unknown.Count -gt 0) { $found += New-Finding $stack.EnvFile ", which names $($unknown -join ', ')" }
}
Assert-MayRun $found $command $Clone

# Compose reads the secrets from a folder only this script hands it, from the checked one, so compose started any
# other way stops; and it mounts the repositories that were scanned, set here over anything the shell held.
$env:STACK_SECRETS_FOLDER = $SecretsFolder
$env:REPOSITORIES_PATH = $Repositories
[string[]]$arguments = Add-ComposeDefault $arguments $command
& docker compose -f $ComposeFile --env-file $EnvFile @arguments
exit $LASTEXITCODE
