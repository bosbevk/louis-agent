<#
.SYNOPSIS
Deploys the framework's two sites to Azure (the apps in rg-louis-agent-za, what they share in rg-puls-za): what
they stand on, from the framework's own Bicep file beside this script, and their revisions, as verbs that are each a
few az commands with the names filled in. louis-agent.dev runs, sleeping when unused, with no VM and no database; the
framework's own site, framework.louis-agent.dev, runs beside it the same way. The environment, the identity and the
vault the releases need are read back from the Bicep deployment's recorded outputs.

.DESCRIPTION
  deploy.ps1 infra                                shows Azure's what-if of main.bicep with main.bicepparam, and deploys it on
                                                  a yes, as louis-agent-infra; run by a person, since it gives rights
  deploy.ps1 build   [-App ...] [-Tag 2026-11-08-1200]   builds the app's image (louis-agent-site, louis-agent-site-framework) in the registry
  deploy.ps1 workspace [-App ...]                 copies config/prices.json and rates.json from the app's config into its share
  deploy.ps1 secrets [-App ...]                   puts the app's secrets in the vault puls-keys, from the app's user secrets
                                                  (dotnet user-secrets, its id); never printed, a missing value skipped by name
  deploy.ps1 update  [-App ...] -Tag ... -Revision v021   fills TAG, REVISION, ENVIRONMENT_ID, the app's identity, the
                                                  secrets the vault holds, the providers and the keys it runs without into the app's yaml and creates or updates it
  deploy.ps1 release [-App ...] [-Tag ...]        build, then update as the next revision after the one Azure runs
  deploy.ps1 domain  [-App ...] [-Hostname ...]   prints the DNS records Cloudflare needs, then adds the hostname (the app's
                                                  apex by default) with a managed certificate once they resolve
  deploy.ps1 logs    [-App ...] [-Follow]
  deploy.ps1 images  [-App ...]                   lists which of the app's images stay in the registry (the version online, the ten
                                                  newest besides it, any under an hour old or locked) and which would go; it only asks
The how-to, and what each piece is, is src/docs/guides/deploy-the-sites.md. Run `az login` first.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('infra', 'build', 'workspace', 'secrets', 'update', 'release', 'domain', 'logs', 'images')]
    [string]$Verb,
    # Which app a verb works on: louis-agent.dev's, or the framework's site's.
    [ValidateSet('louis-agent-app', 'louis-agent-framework-app')]
    [string]$App = 'louis-agent-app',
    # build and release make one from the date and time when none is given, so two releases on one day keep both images
    # and either can be rolled back to; update needs the tag of an image already built (review, 2026-10-24).
    [string]$Tag,
    [string]$Revision,
    [string]$Hostname,
    [switch]$Follow
)
$ErrorActionPreference = 'Stop'
if (-not $Tag -and $Verb -in @('build', 'release')) { $Tag = Get-Date -Format 'yyyy-MM-dd-HHmm' }
$ResourceGroup = 'rg-puls-za'
# The apps and their environment have a group of their own, on no network of ours; the registry, the vault,
# the storage and the identities stay in the first group, where the infra deployment and its outputs are.
$AppsGroup = 'rg-louis-agent-za'
$Location = 'southafricanorth'
$Registry = 'acrpulsza'
$Environment = 'louis-agent-env'
$Vault = 'puls-keys'
$Deployment = 'louis-agent-infra'
# The vault secret both apps read their chats' database's address from: one database for both, since a session's id
# is a GUID neither site can repeat.
$ChatsSecret = 'session-store-url'
$Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
# The sign-in providers, each by the vault's word for it and by its section under Accounts.
$Providers = [ordered]@{ google = 'Google'; microsoft = 'Microsoft'; linkedin = 'LinkedIn' }
# The site's store holds the chats' database's password too, a key no host reads: only a deploy needs it.
$ChatsPasswordKey = 'Deploy:ChatsDatabasePassword'
# How many versions of an app's image stay in the registry besides the one online, to go back to.
$KeptBesides = 10
# The kinds of manifest our build makes: an image, and an index that points at images. The parts of any other kind
# can't be told.
$ImageKinds = @('application/vnd.oci.image.manifest.v1+json', 'application/vnd.docker.distribution.manifest.v2+json')
$IndexKinds = @('application/vnd.oci.image.index.v1+json', 'application/vnd.docker.distribution.manifest.list.v2+json')
# What is each app's: its image and Dockerfile, its config folder, the user-secrets store its values come from, its
# yaml, the Bicep output that names its identity, its share and the folders a release makes on it, its domain, the
# suffix on the vault secrets that are its own (the model's key both apps share), and WhenSet: the keys the app runs
# without, each setting with its vault secret, named in the yaml only once the vault holds it.
$Apps = @{
    'louis-agent-app' = @{
        # louis-agent.dev: its own host, image, settings and yaml, all under src/site.
        Image = 'louis-agent-site'; Dockerfile = 'src\site\docker\Dockerfile'
        Config = 'src\site\config'; SecretsId = 'louis-agent-site'; Yaml = 'src\site\deploy\azure\louis-agent-app.yaml'; IdentityOutput = 'codingAppIdentityId'
        Share = 'louis-agent-workspace'; Hostname = 'louis-agent.dev'; Suffix = '-louis-agent'; Folders = @()
        WhenSet = @{ 'Packs:Leads:ApiKey' = 'resend-api-key'; 'Api:Door:VisitorSalt' = 'visitor-salt-louis-agent'; 'Now:GitHubToken' = 'now-github-token' }
    }
    'louis-agent-framework-app' = @{
        # The framework's own site, with keys of its own in its own store. It reads the vault with louis-agent.dev's
        # identity and logs to its share.
        Image = 'louis-agent-site-framework'; Dockerfile = 'src\site\docker\Dockerfile.framework'
        Config = 'src\site\config'; SecretsId = 'louis-agent-framework'; Yaml = 'src\site\deploy\azure\louis-agent-framework-app.yaml'; IdentityOutput = 'codingAppIdentityId'
        Share = 'louis-agent-workspace'; Hostname = 'framework.louis-agent.dev'; Suffix = '-framework'
        # The folders its yaml mounts from the share, a parent before its child, which a release makes first.
        Folders = @('framework', 'framework/logs', 'framework/data')
        WhenSet = @{ 'Api:Door:VisitorSalt' = 'visitor-salt-framework'; 'Now:GitHubToken' = 'now-github-token' }
    }
}
$AppInfo = $Apps[$App]
$AppConfig = Join-Path $Repo $AppInfo.Config
if (-not $Hostname) { $Hostname = $AppInfo.Hostname }

function Get-StoreValue([string]$Id, [string]$Key) {
    # One value of a user-secrets store, by its key as `dotnet user-secrets list` prints it (`Key = value`); $null when
    # the store or the key is missing, or the value is blank. The list is read into this variable and never printed.
    $ErrorActionPreference = 'Continue'
    $lines = @(& dotnet user-secrets list --id $Id 2>$null)
    $ErrorActionPreference = 'Stop'
    $prefix = "$Key = "
    $line = $lines | Where-Object { $_.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1
    if ($null -eq $line) { return $null }
    $value = $line.Substring($prefix.Length).Trim()
    if ($value.Length -eq 0) { return $null }
    return $value
}

function Get-AppSecret([string]$Key) {
    # One of this app's values, from its own store.
    return Get-StoreValue $AppInfo.SecretsId $Key
}

function Invoke-Az {
    # az is a native command: its progress spinner and warnings go to stderr, which Windows PowerShell turns into errors
    # when the output is redirected, so judge it by its exit code alone (its own stderr has already said why).
    $ErrorActionPreference = 'Continue'
    & az @args
    $ErrorActionPreference = 'Stop'
    if ($LASTEXITCODE -ne 0) { throw "az $($args[0]) $($args[1]) failed ($LASTEXITCODE)" }
}

function Invoke-Docker {
    # Docker is a native command too, its build progress on stderr, so it is judged by its exit code alone, as az is.
    $ErrorActionPreference = 'Continue'
    & docker @args
    $ErrorActionPreference = 'Stop'
    if ($LASTEXITCODE -ne 0) { throw "docker $($args[0]) failed ($LASTEXITCODE)" }
}

function Read-Az {
    # A read that may come back empty (an app that doesn't exist yet): az's "not found" goes to stderr, which Windows
    # PowerShell turns into a terminating error under 'Stop' when it is redirected, so the read runs under 'Continue'
    # with stderr dropped, and the caller judges by $LASTEXITCODE and the value.
    $ErrorActionPreference = 'Continue'
    $value = (& az @args 2>$null)
    $ErrorActionPreference = 'Stop'
    return $value
}

function Get-Output([string]$Name) {
    # One output Azure recorded for main.bicep's deployment (infra): the environment's id and address, the vault, the
    # identity.
    $value = Read-Az deployment group show -n $Deployment -g $ResourceGroup --query "properties.outputs.$Name.value" -o tsv
    if ($LASTEXITCODE -ne 0 -or -not $value) { throw "Azure has no output $Name recorded for the deployment $Deployment in $ResourceGroup." }
    return $value
}

function Get-ChatsAddress {
    # The chats' database's address with its sign-in: Azure's address for the cluster names <user> and <password>,
    # filled with the name Azure holds and the cluster's one password, which is in the site's store whichever app is
    # released; $null before infra made it.
    $clusterId = Read-Az deployment group show -n $Deployment -g $ResourceGroup --query 'properties.outputs.chatsClusterId.value' -o tsv
    if ($LASTEXITCODE -ne 0 -or -not $clusterId) { return $null }
    $password = Get-StoreValue $Apps['louis-agent-app'].SecretsId $ChatsPasswordKey
    if (-not $password) { return $null }
    $cluster = Read-Az resource show --ids $clusterId --query '{address:properties.connectionString, user:properties.administrator.userName}' -o json | ConvertFrom-Json
    if (-not $cluster.address) { return $null }
    return $cluster.address.Replace('<user>', [uri]::EscapeDataString($cluster.user)).Replace('<password>', [uri]::EscapeDataString($password))
}

function Get-Secrets {
    # The app's secrets as name/value pairs, from the app's user-secrets store and the deployment's outputs; a missing
    # value is reported by name, never printed. No `&` in a value: az is a batch file on Windows, and cmd would cut
    # the value there.
    $suffix = $AppInfo.Suffix
    $wanted = @()
    # The model key, and this app's own keys, suffixed as they were beside Puls. The model key is one both apps share:
    # a store without it leaves the vault's value as it is.
    $wanted += @{ name = 'anthropic-api-key'; value = Get-AppSecret 'Llm:Profiles:anthropic:ApiKey' }
    $wanted += @{ name = "agent-api-key$suffix"; value = Get-AppSecret 'Api:ApiKey' }
    $wanted += @{ name = "admin-api-key$suffix"; value = Get-AppSecret 'Api:Admin:Key' }
    foreach ($provider in $Providers.Keys) {
        $section = $Providers[$provider]
        $id = Get-AppSecret "Accounts:${section}:ClientId"
        $secret = Get-AppSecret "Accounts:${section}:ClientSecret"
        if ($id -and $secret) {
            $wanted += @{ name = "auth-$provider-client-id$suffix"; value = $id }
            $wanted += @{ name = "auth-$provider-client-secret$suffix"; value = $secret }
        } else { $wanted += @{ name = "auth-$provider-client-id$suffix and -secret$suffix"; value = $null } }
    }
    # The keys the app runs without, each from its setting.
    foreach ($key in $AppInfo.WhenSet.Keys) { $wanted += @{ name = $AppInfo.WhenSet[$key]; value = Get-AppSecret $key } }
    $wanted += @{ name = $ChatsSecret; value = Get-ChatsAddress }
    return $wanted
}

function ConvertFrom-Answer([string[]]$Answer, [char]$Opening, [string]$Subject) {
    # What az answered about an app's images, read whole: '[' opens a list, '{' one thing. An answer that is empty, or
    # isn't the JSON that was asked for, may have been cut short, so it stops the run.
    $text = ($Answer -join "`n").Trim()
    if (-not $text) { throw "Azure answered nothing about $Subject, so there is no list." }
    if ($text[0] -ne $Opening) { throw "Azure's answer about $Subject can't be read, so there is no list." }
    try {
        # PowerShell 7 takes half a list for a whole one, where Windows PowerShell refuses it, so a strict reader goes first.
        if ($PSVersionTable.PSEdition -eq 'Core') { $null = [System.Text.Json.JsonDocument]::Parse($text) }
        $read = ConvertFrom-Json $text
    } catch { throw "Azure's answer about $Subject can't be read, so there is no list." }
    return $read
}

function Get-OnlineNames {
    # The tag of each version of the app that runs now, two while a release goes out. The repository's name is the
    # table's own: an image from any other stops the run.
    $address = "$Registry.azurecr.io/$($AppInfo.Image):"
    $running = @(ConvertFrom-Answer (Invoke-Az containerapp revision list -n $App -g $AppsGroup -o json) '[' "the versions of $App online")
    if ($running.Count -eq 0) { throw "Azure says no version of $App is online, so there is no list." }
    foreach ($version in $running) {
        $images = @($version.properties.template.containers.image)
        if ($images.Count -eq 0) { throw "Azure names no image for a version of $App online, so there is no list." }
        foreach ($image in $images) {
            if (-not "$image".StartsWith($address, [System.StringComparison]::Ordinal)) { throw "$App runs '$image', which isn't one of $($AppInfo.Image)'s images, so there is no list." }
            $image.Substring($address.Length)
        }
    }
}

function Assert-Complete($Entry, [string]$Subject) {
    # A tag or a manifest says everything the choice rests on: its whole digest, both its times and both its locks.
    $locks = $Entry.changeableAttributes
    $complete = $Entry.digest -cmatch '^sha256:[0-9a-f]{64}\z' -and $Entry.createdTime -and $Entry.lastUpdateTime -and
        $locks.deleteEnabled -is [bool] -and $locks.writeEnabled -is [bool]
    if (-not $complete) { throw "One of $Subject is incomplete ($($Entry.name) $($Entry.digest)), so there is no list." }
}

function Get-UtcTime($Time) {
    # A time of the registry's. PowerShell 7 has read it as a time already, Windows PowerShell leaves its text.
    return ([datetime]$Time).ToUniversalTime()
}

function Get-Parts([string]$Digest) {
    # The digests a manifest points at: an index's images, and none for an image itself.
    $manifest = ConvertFrom-Answer (Invoke-Az acr manifest show -r $Registry -n "$($AppInfo.Image)@$Digest" --raw) '{' "the manifest $Digest"
    if ($ImageKinds -ccontains $manifest.mediaType) { return }
    if ($IndexKinds -cnotcontains $manifest.mediaType) { throw "The manifest $Digest is of a kind this script doesn't know ($($manifest.mediaType)), so there is no list." }
    if (-not $manifest.manifests) { throw "The index $Digest names no parts, so there is no list." }
    foreach ($part in $manifest.manifests) {
        if ($ImageKinds -cnotcontains $part.mediaType) { throw "The index $Digest has a part of a kind this script doesn't know ($($part.mediaType)), so there is no list." }
        $part.digest
    }
}

function Get-ImageList {
    # Which of the app's manifests stay (Kept) and which would go (Leaving, the versions before their parts), each with
    # its digest, its tags, its time and why it stays. It only asks, and an answer that is unclear or doesn't fit
    # the others stops it.
    $repository = $AppInfo.Image
    $hourAgo = [datetime]::UtcNow.AddHours(-1)
    $online = @(Get-OnlineNames)
    # The tags before the manifests: a version pushed in between then shows only among the manifests.
    $tags = @(ConvertFrom-Answer (Invoke-Az acr repository show-tags -n $Registry --repository $repository --detail -o json) '[' "the tags of $repository")
    $manifests = @(ConvertFrom-Answer (Invoke-Az acr manifest list-metadata -r $Registry -n $repository -o json) '[' "the manifests of $repository")
    foreach ($entry in $tags) { Assert-Complete $entry "the tags of $repository" }
    foreach ($entry in $manifests) { Assert-Complete $entry "the manifests of $repository" }

    # Why each manifest stays, by its digest: the last reason written is the one shown.
    $why = @{}
    foreach ($entry in $tags + $manifests) {
        if ((Get-UtcTime $entry.createdTime) -gt $hourAgo -or (Get-UtcTime $entry.lastUpdateTime) -gt $hourAgo) { $why[$entry.digest] = 'under an hour old' }
    }

    # Both lists must name the same versions, or one was cut short. Only a version just pushed may lack its tag.
    $byTags = @($tags | ForEach-Object { "$($_.name) $($_.digest)" })
    $byManifests = @(foreach ($manifest in $manifests) { foreach ($name in $manifest.tags) { "$name $($manifest.digest)" } })
    foreach ($pair in $byTags) { if ($byManifests -cnotcontains $pair) { throw "The tag $pair has no manifest that names it, so there is no list." } }
    foreach ($pair in $byManifests) {
        if ($byTags -cnotcontains $pair -and -not $why.ContainsKey($pair.Split(' ')[1])) { throw "The tag $pair isn't among the tags, so there is no list." }
    }
    foreach ($name in $online) { if (@($tags.name) -cnotcontains $name) { throw "The version online, $name, isn't among the tags, so there is no list." } }

    # The newest by the registry's own time. The version online isn't one of them, so going back never costs a place.
    $onlineDigests = @($tags | Where-Object { $online -ccontains $_.name } | ForEach-Object { $_.digest })
    $newest = @($tags | Sort-Object { Get-UtcTime $_.createdTime }, name -Descending | ForEach-Object { $_.digest } |
        Where-Object { $onlineDigests -cnotcontains $_ } | Select-Object -Unique)
    foreach ($digest in $newest | Select-Object -First $KeptBesides) { $why[$digest] = 'one of the newest' }
    foreach ($entry in $tags + $manifests) {
        if (-not ($entry.changeableAttributes.deleteEnabled -and $entry.changeableAttributes.writeEnabled)) { $why[$entry.digest] = 'locked' }
    }
    foreach ($digest in $onlineDigests) { $why[$digest] = 'online' }

    # Each one that stays is opened, and its parts stay too, whatever else points at them.
    $parts = @{}
    $digests = @($manifests.digest)
    foreach ($digest in @($why.Keys)) {
        foreach ($part in Get-Parts $digest) {
            if ($digests -cnotcontains $part) { throw "The part $part of $digest isn't among the manifests, so there is no list." }
            $parts[$part] = $true
        }
    }

    $rows = @($manifests | Sort-Object { -not $_.tags }, { -(Get-UtcTime $_.createdTime).Ticks }, digest | ForEach-Object {
        [pscustomobject]@{ Digest = $_.digest; Tags = @($_.tags | Where-Object { $_ }); Time = Get-UtcTime $_.createdTime; IsPart = $parts.ContainsKey($_.digest); Why = $why[$_.digest] }
    })
    return [pscustomobject]@{ Kept = @($rows | Where-Object { $_.IsPart -or $_.Why }); Leaving = @($rows | Where-Object { -not ($_.IsPart -or $_.Why) }) }
}

function Write-ImageList($List) {
    # The list for a person: a line for each version, its digest last, and the parts of what stays as a count.
    $format = { '  {0,-18} {1:yyyy-MM-dd HH:mm}  {2,-18} {3}' -f $(if ($_.Tags) { $_.Tags -join ', ' } else { '(no tag)' }), $_.Time, $_.Why, $_.Digest }
    $stays = @($List.Kept | Where-Object { $_.Tags -or -not $_.IsPart })
    $versions = @($List.Leaving | Where-Object { $_.Tags })
    Write-Host "The images of $App in $Registry, $($AppInfo.Image). Times are UTC."
    Write-Host "Stays: $($stays.Count), and the $($List.Kept.Count - $stays.Count) parts they are made of"
    $stays | ForEach-Object $format | Write-Host
    Write-Host "Would go: $($versions.Count) with a tag, and $($List.Leaving.Count - $versions.Count) without"
    $List.Leaving | ForEach-Object $format | Write-Host
}

switch ($Verb) {
    'infra' {
        # What the two sites stand on, from the framework's own Bicep file and our own names. Azure shows its
        # what-if first and deploys only on a yes. It gives rights, which the release identity can't, so a person
        # runs it, signed in with az login.
        Write-Host "What-if of main.bicep against $ResourceGroup, then a deploy as $Deployment on your yes..."
        # The chats' database's password reaches Azure through the environment, which main.bicepparam reads,
        # so it is never printed or written to a file; it is cleared again however the deploy ends.
        $chatsPassword = Get-StoreValue $Apps['louis-agent-app'].SecretsId $ChatsPasswordKey
        if (-not $chatsPassword) { throw "Set $ChatsPasswordKey in the site's user secrets first (dotnet user-secrets set --id $($Apps['louis-agent-app'].SecretsId)): 16 letters and digits or more." }
        $env:CHATS_DATABASE_PASSWORD = $chatsPassword
        try {
            # The apps' group first: the Bicep deploys the environment into it and gives the release its right there.
            Invoke-Az group create -n $AppsGroup -l $Location -o none
            Invoke-Az deployment group create -g $ResourceGroup -n $Deployment `
                -f (Join-Path $PSScriptRoot 'main.bicep') -p (Join-Path $PSScriptRoot 'main.bicepparam') `
                --confirm-with-what-if --query 'properties.provisioningState' -o tsv
        } finally { Remove-Item Env:CHATS_DATABASE_PASSWORD -ErrorAction SilentlyContinue }
    }
    'build' {
        # Built with Docker where the script runs, Louis's PC or the release's runner, then pushed: building in
        # the registry, with its own build tasks, ran on Azure's machines on the clock, where the runner builds for
        # nothing. The name is the one the app's yaml pulls; the Dockerfile's path takes forward slashes, which both
        # systems read.
        $image = "$Registry.azurecr.io/$($AppInfo.Image):$Tag"
        $dockerfile = Join-Path $Repo ($AppInfo.Dockerfile -replace '\\', '/')
        Write-Host "Building $image from the repo root ($($AppInfo.Dockerfile))..."
        Invoke-Az acr login -n $Registry
        Invoke-Docker build -t $image -f $dockerfile $Repo
        Invoke-Docker push $image
    }
    'workspace' {
        # The price tables the app reads from its share (README: the share's layout), copied from its config folder;
        # the storage key is read once and never printed. The share is main.bicep's (infra).
        $key = Read-Az storage account keys list -n 'pulsstorage' -g $ResourceGroup --query '[0].value' -o tsv
        if ($LASTEXITCODE -ne 0 -or -not $key) { throw 'Could not read the storage key of pulsstorage.' }
        foreach ($file in @('prices.json', 'rates.json')) {
            $source = Join-Path $AppConfig $file
            if (-not (Test-Path $source)) { throw "Missing $source." }
            Write-Host "  $($AppInfo.Share)/config/$file"
            Invoke-Az storage directory create --account-name 'pulsstorage' --account-key $key --share-name $AppInfo.Share -n 'config' -o none
            Invoke-Az storage file upload --account-name 'pulsstorage' --account-key $key --share-name $AppInfo.Share --source $source --path "config/$file" -o none
        }
    }
    'secrets' {
        # Every value goes into the vault, one secret each; the app only ever references them (update writes the block).
        $set = 0
        foreach ($s in Get-Secrets) {
            if ($null -eq $s.value) { Write-Host "  skipped $($s.name): no value in its file"; continue }
            Write-Host "  $Vault/$($s.name)"
            if ($s.value.Contains('&')) {
                # A value with an `&`, as a database's address has, goes through a file: cmd would cut --value there.
                $file = Join-Path ([System.IO.Path]::GetTempPath()) ([System.IO.Path]::GetRandomFileName())
                [System.IO.File]::WriteAllText($file, $s.value, [System.Text.UTF8Encoding]::new($false))
                try { Invoke-Az keyvault secret set --vault-name $Vault -n $s.name --file $file --encoding utf-8 --query 'name' -o none }
                finally { Remove-Item $file -Force }
            } else {
                Invoke-Az keyvault secret set --vault-name $Vault -n $s.name --value $s.value --query 'name' -o none
            }
            $set++
        }
        if ($set -eq 0) { throw 'No secret has a value to set.' }
        Write-Host "$set secret(s) in $Vault. A running revision keeps the values it read until the next update (deploy.ps1 release)."
    }
    'update' {
        if (-not $Revision) { throw 'update needs -Revision (vNNN, one more than the running revision; Single mode refuses a repeat).' }
        if (-not $Tag) { throw 'update needs -Tag: the tag of an image already built (deploy.ps1 build; or release, which does both).' }
        $environmentId = Get-Output 'environmentId'
        $identityId = Get-Output $AppInfo.IdentityOutput
        $vaultUri = (Get-Output 'vaultUri').TrimEnd('/')
        $exists = Read-Az containerapp show -n $App -g $AppsGroup --query 'properties.environmentId' -o tsv
        $inPlace = ($LASTEXITCODE -eq 0 -and $exists -eq $environmentId)
        if ($LASTEXITCODE -eq 0 -and $exists -and -not $inPlace) {
            # A Container App's name is unique in its resource group, and an app can't move between environments.
            throw "$App already exists in another environment ($exists). Delete the old one first: az containerapp delete -n $App -g $AppsGroup"
        }
        # The secrets block: one reference per secret the vault holds among the names the app may use; a reference to
        # a secret the vault lacks would stop the revision, so what the vault lacks stays out, the providers' lines too.
        $inVault = @(Read-Az keyvault secret list --vault-name $Vault --query '[].name' -o tsv)
        if ($LASTEXITCODE -ne 0) { throw "Could not list ${Vault}: deploy.ps1 secrets first, and check your role on the vault." }
        $suffix = $AppInfo.Suffix
        $names = @('anthropic-api-key', "agent-api-key$suffix", "admin-api-key$suffix")
        foreach ($provider in $Providers.Keys) { $names += "auth-$provider-client-id$suffix"; $names += "auth-$provider-client-secret$suffix" }
        $names += @($AppInfo.WhenSet.Values)
        $names += $ChatsSecret
        $secrets = @('    secrets:')
        foreach ($name in $names) {
            if ($inVault -contains $name) {
                $secrets += "      - name: $name"
                $secrets += "        keyVaultUrl: $vaultUri/secrets/$name"
                $secrets += "        identity: $identityId"
            }
        }
        foreach ($name in @('anthropic-api-key', "agent-api-key$suffix", "admin-api-key$suffix")) {
            if ($inVault -notcontains $name) { throw "The vault $Vault has no $name yet: deploy.ps1 secrets first." }
        }
        $providerLines = @()
        foreach ($provider in $Providers.Keys) {
            if ($inVault -contains "auth-$provider-client-id$suffix" -and $inVault -contains "auth-$provider-client-secret$suffix") {
                $section = $Providers[$provider]
                $providerLines += "          - name: Accounts__${section}__ClientId"
                $providerLines += "            secretRef: auth-$provider-client-id$suffix"
                $providerLines += "          - name: Accounts__${section}__ClientSecret"
                $providerLines += "            secretRef: auth-$provider-client-secret$suffix"
            }
        }
        # The keys the app runs without: an env line, named for its setting, only for a key the vault holds.
        $whenSetLines = @()
        foreach ($key in $AppInfo.WhenSet.Keys) {
            if ($inVault -contains $AppInfo.WhenSet[$key]) {
                $whenSetLines += "          - name: $($key.Replace(':', '__'))"
                $whenSetLines += "            secretRef: $($AppInfo.WhenSet[$key])"
            }
        }
        # The chats go to their database once the vault holds its address; until then they stay in memory.
        if ($inVault -contains $ChatsSecret) {
            $whenSetLines += "          - name: Api__Sessions__Store"
            $whenSetLines += "            value: mongo"
            $whenSetLines += "          - name: Api__Sessions__Url"
            $whenSetLines += "            secretRef: $ChatsSecret"
        }
        $template = Join-Path $Repo $AppInfo.Yaml
        $resolved = Join-Path ([System.IO.Path]::GetTempPath()) "$App.$Revision.yaml"
        $filled = (Get-Content $template -Raw).Replace(':TAG', ":$Tag").Replace("'REVISION'", "'$Revision'").Replace('ENVIRONMENT_ID', $environmentId).Replace('APP_IDENTITY_ID', $identityId).Replace('    # SECRETS', ($secrets -join "`n")).Replace('          # PROVIDERS', ($providerLines -join "`n")).Replace('          # WHEN SET', ($whenSetLines -join "`n"))
        # UTF-8 with no byte-order mark: Windows PowerShell's Set-Content -Encoding utf8 writes one, and az's
        # yaml reader then takes the first comment for a key and refuses the file.
        [System.IO.File]::WriteAllText($resolved, $filled, [System.Text.UTF8Encoding]::new($false))
        if ($inPlace) {
            Write-Host "Updating $App to revision $Revision (tag $Tag) from $template..."
            Invoke-Az containerapp update -n $App -g $AppsGroup --yaml $resolved --query '{revision:properties.latestRevisionName, ready:properties.latestReadyRevisionName, state:properties.provisioningState}' -o json
        } else {
            Write-Host "Creating $App in $Environment as revision $Revision (tag $Tag) from $template..."
            Invoke-Az containerapp create -n $App -g $AppsGroup --yaml $resolved --query '{fqdn:properties.configuration.ingress.fqdn, state:properties.provisioningState}' -o json
        }
        Remove-Item $resolved -ErrorAction SilentlyContinue
        Write-Host "Watch it come up with: deploy.ps1 logs"
    }
    'release' {
        # The next vNNN after the highest the app has had: a revision made outside this script carries Azure's
        # own name (louis-agent-app--0000001), so the latest alone can't say; none at all, and it is the first.
        $revisions = @(Read-Az containerapp revision list -n $App -g $AppsGroup --all --query '[].name' -o tsv)
        $numbers = @($revisions | Where-Object { $_ -match '--v(\d+)$' } | ForEach-Object { [int]($_ -replace '^.*--v', '') })
        $highest = if ($numbers.Count -gt 0) { [int]($numbers | Measure-Object -Maximum).Maximum } else { 0 }
        $next = 'v{0:D3}' -f ($highest + 1)
        Write-Host "Release: image tagged $Tag, then $App revision $next."
        # The folders the app's yaml mounts from its share, made before the revision so a first release finds them. A
        # folder there already is left as it is: the command fails on one only with --fail-on-exist. An app that names none, as louis-agent.dev, never reads the storage key.
        if ($AppInfo.Folders.Count -gt 0) {
            $key = Read-Az storage account keys list -n 'pulsstorage' -g $ResourceGroup --query '[0].value' -o tsv
            if ($LASTEXITCODE -ne 0 -or -not $key) { throw 'Could not read the storage key of pulsstorage.' }
            foreach ($folder in $AppInfo.Folders) {
                Write-Host "  $($AppInfo.Share)/$folder"
                Invoke-Az storage directory create --account-name 'pulsstorage' --account-key $key --share-name $AppInfo.Share -n $folder -o none
            }
        }
        & $PSCommandPath build -App $App -Tag $Tag
        & $PSCommandPath update -App $App -Tag $Tag -Revision $next
    }
    'domain' {
        # The records Cloudflare needs, DNS-only (a proxied record blocks the certificate): the apex points at the
        # environment's address, the TXT proves the domain is ours, and a subdomain (www, framework) is a CNAME from its
        # first label to the app's own address. A name of two parts is the apex, so a subdomain such as
        # framework.louis-agent.dev is never given louis-agent.dev's A record.
        $staticIp = Get-Output 'environmentStaticIp'
        $fqdn = Read-Az containerapp show -n $App -g $AppsGroup --query 'properties.configuration.ingress.fqdn' -o tsv
        $verification = Read-Az containerapp show -n $App -g $AppsGroup --query 'properties.customDomainVerificationId' -o tsv
        if ($LASTEXITCODE -ne 0 -or -not $fqdn) { throw "$App is not deployed yet: deploy.ps1 release first." }
        $apex = $Hostname.Split('.').Count -eq 2
        $label = $Hostname.Split('.')[0]
        Write-Host "In Cloudflare, DNS-only, for ${Hostname}:"
        if ($apex) {
            Write-Host "  A      @           $staticIp"
            Write-Host "  TXT    asuid       $verification"
        } else {
            Write-Host "  CNAME  $label   $fqdn"
            Write-Host "  TXT    asuid.$label   $verification"
        }
        $method = if ($apex) { 'TXT' } else { 'CNAME' }
        if ($PSCmdlet.ShouldProcess($App, "az containerapp hostname add/bind $Hostname with a managed certificate ($method)")) {
            Write-Host "Adding $Hostname to $App and asking for its managed certificate (the records above must resolve first)..."
            # Added already on an earlier run that stopped at a pending certificate: adding again would refuse.
            $added = Read-Az containerapp hostname list -n $App -g $AppsGroup --query "[?name=='$Hostname'].name | [0]" -o tsv
            if (-not $added) { Invoke-Az containerapp hostname add -n $App -g $AppsGroup --hostname $Hostname -o none }
            if ($apex) {
                # An apex certificate validates with a token of its own, in a TXT record named _dnsauth (2026-11-07: the
                # asuid record proves the hostname is ours, the certificate stays Pending without this one). The
                # certificate is asked for first, so the token can be printed before the bind waits on it.
                $token = Read-Az containerapp env certificate create -n $Environment -g $AppsGroup --hostname $Hostname --validation-method TXT --query 'properties.validationToken' -o tsv
                if (-not $token) {
                    # Asked again while the first request is pending, create refuses and the list leaves the token out
                    # (2026-11-08); the certificate itself, read at the 2023-05-01 API version, still carries it.
                    $certificate = Read-Az containerapp env certificate list -n $Environment -g $AppsGroup --managed-certificates-only --query "[?properties.subjectName=='$Hostname'].id | [0]" -o tsv
                    if ($certificate) { $token = Read-Az rest --method get --url "https://management.azure.com${certificate}?api-version=2023-05-01" --query 'properties.validationToken' -o tsv }
                }
                Write-Host "  TXT    _dnsauth    $token      (in Cloudflare too, DNS-only; the certificate validates once it resolves)"
                # The bind refuses a certificate still pending on that record: stop here, and run domain again once it resolves.
                $state = Read-Az containerapp env certificate list -n $Environment -g $AppsGroup --managed-certificates-only --query "[?properties.subjectName=='$Hostname'].properties.provisioningState | [0]" -o tsv
                if ($state -ne 'Succeeded') { Write-Host "The certificate is $state. Once the _dnsauth record resolves, run deploy.ps1 domain -App $App again to bind it."; return }
            }
            Invoke-Az containerapp hostname bind -n $App -g $AppsGroup --hostname $Hostname --environment $Environment --validation-method $method --query '[].{name:name, state:bindingType}' -o table
        }
    }
    'logs' {
        $followArgs = @()
        if ($Follow) { $followArgs = @("--follow") }
        Invoke-Az containerapp logs show -n $App -g $AppsGroup --container $App --tail 60 @followArgs
    }
    'images' {
        # Every release leaves its image in the registry. This says which would stay and which would go, and deletes none.
        Write-ImageList (Get-ImageList)
    }
}
