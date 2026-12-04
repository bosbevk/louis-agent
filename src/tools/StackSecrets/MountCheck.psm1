<#
.SYNOPSIS
Which host folders the containers mount, stopped ones too, as Docker itself says: a bind's source, a volume's host
folder when one backs it, and a refusal for any mount the check can't compare, so a secrets folder is never put
where a container could read it.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The kinds of mount with no host folder behind them: memory, and a read-only image.
$NoHostFolder = @('tmpfs', 'image')

function ConvertFrom-DesktopPath([string]$Path) {
    # Docker Desktop on Windows may show a Windows folder as a path its own Linux machine reaches it by; a whole
    # drive has no path after its letter, and is the drive's root. On a Linux host such a path is a folder as named.
    if (-not $IsWindows) { return $Path }
    if ($Path -inotmatch '^/(run/desktop/mnt/host|host_mnt|mnt/host)/([a-z])(/.*)?$') { return $Path }
    $under = if ($Matches[3]) { $Matches[3] } else { '/' }
    return "$($Matches[2]):$under"
}

function Get-VolumeOption($Volume, [string]$Name) {
    # One of the options a volume was made with, or nothing, a plain volume having none at all.
    $options = $Volume.PSObject.Properties['Options']
    if (-not $options -or -not $options.Value) { return '' }
    $option = $options.Value.PSObject.Properties[$Name]
    if ($option) { return [string]$option.Value }
    return ''
}

function Get-VolumeFolder($Volume) {
    # The host folder a local volume shows its containers, or nothing when none backs it: a folder bound in, as
    # compose's named bind mount makes one, whatever type it names, since a bind ignores it; on a Linux host, a
    # plain volume's own folder. A device of any other kind, a share or a disk, can't be compared, so it stops.
    $name = $Volume.Name
    $device = Get-VolumeOption $Volume 'device'
    $type = Get-VolumeOption $Volume 'type'
    if (-not $device) {
        if ($IsWindows -or -not $Volume.Mountpoint) { return $null }
        return [pscustomobject]@{ Folder = $Volume.Mountpoint; Named = "the volume $name, at $($Volume.Mountpoint)" }
    }
    $flags = @((Get-VolumeOption $Volume 'o') -split ',' | ForEach-Object { $_.Trim() })
    if ($flags -ccontains 'bind' -or $flags -ccontains 'rbind') {
        $folder = ConvertFrom-DesktopPath $device
        return [pscustomobject]@{ Folder = $folder; Named = "the volume $name, bound to $device" }
    }
    if ($type -ceq 'tmpfs') { return $null }
    $kind = if ($type) { "a '$type' volume" } else { 'a volume of no type' }
    throw "A container mounts the volume $name, $kind of $device, whose folder can't be compared with the " +
        'secrets folder: remove that container, then run this again.'
}

function Get-MountedFolder {
    # The host folders the containers mount, stopped ones too, since a restart policy may start one again, each
    # with how it is mounted. Only Docker listing no container means none; no docker, one that can't answer, or a
    # mount the check doesn't know stops the check, since what the containers can read is unknown then.
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        throw 'docker isn''t on the PATH, so whether a container mounts the folder is unknown: install it.'
    }
    $containers = @(& docker ps -aq 2>$null)
    if ($LASTEXITCODE -ne 0) {
        throw 'docker could not list the containers, so what they mount is unknown: start Docker and try again.'
    }
    if ($containers.Count -eq 0) { return @() }
    $described = & docker inspect @containers 2>$null
    if ($LASTEXITCODE -ne 0) { throw 'docker could not describe the containers, so their mounts are unknown.' }
    $mounts = @(($described | Out-String | ConvertFrom-Json) | ForEach-Object { $_.Mounts } | Where-Object { $_ })

    $folders = [Collections.Generic.List[object]]::new()
    $volumes = [Collections.Generic.List[string]]::new()
    foreach ($mount in $mounts) {
        if ($NoHostFolder -ccontains $mount.Type) { continue }
        if ($mount.Type -ceq 'bind') {
            $folders.Add([pscustomobject]@{ Folder = (ConvertFrom-DesktopPath $mount.Source); Named = $mount.Source })
            continue
        }
        if ($mount.Type -cne 'volume') {
            throw "A container holds a mount of type '$($mount.Type)', which the check can't compare with the " +
                'secrets folder: remove that container, then run this again.'
        }
        # Any driver but Docker's own local one keeps its options to itself, and may bind any host folder.
        if ($mount.Driver -cne 'local') {
            throw "A container mounts the volume $($mount.Name) of the driver '$($mount.Driver)', whose folder " +
                "can't be compared with the secrets folder: remove that container, then run this again."
        }
        if (-not $volumes.Contains($mount.Name)) { $volumes.Add($mount.Name) }
    }
    if ($volumes.Count -eq 0) { return $folders.ToArray() }

    $inspected = & docker volume inspect @volumes 2>$null
    if ($LASTEXITCODE -ne 0) { throw 'docker could not describe the volumes, so what backs them is unknown.' }
    foreach ($volume in @($inspected | Out-String | ConvertFrom-Json)) {
        $folder = Get-VolumeFolder $volume
        if ($folder) { $folders.Add($folder) }
    }
    return $folders.ToArray()
}

function Assert-NotMounted([string]$Name, [string]$Folder) {
    # The secrets folder is under no folder a container mounts, whatever any file the agent can write says, since
    # the container could read a file the moment it lands; a mount in a form no name comparison can read stops it.
    $real = Resolve-RealPath $Folder
    foreach ($mount in @(Get-MountedFolder)) {
        if (-not (Test-PlainPath $mount.Folder)) {
            throw "A container mounts $($mount.Named), a form whose folder can't be compared with $Name's: remove " +
                'that container, then run this again.'
        }
        if (Test-Within $real (Resolve-RealPath $mount.Folder)) {
            throw "$Name, $Folder, is inside $($mount.Named), which a container mounts: pick a folder none mounts."
        }
    }
}

Export-ModuleMember -Function Get-MountedFolder, Assert-NotMounted
