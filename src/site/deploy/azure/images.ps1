<#
.SYNOPSIS
Which of an app's images stay in the registry and which go, and the deleting of those: the functions behind
`deploy.ps1 images`, which loads this file for that verb alone, so no release rests on it.

.DESCRIPTION
It holds functions and three values, and nothing in it runs by itself: loading it, or running it on its own, asks Azure
nothing and changes nothing. From deploy.ps1 it needs $App, $Apps (the table of apps), $AppInfo (the app's line in it),
$AppsGroup, $Registry, Invoke-Az, $PSCmdlet, which knows of a -WhatIf, and $ErrorActionPreference at Stop, so that any
error ends the run.
#>
# How many versions of an app's image stay in the registry besides the one online, to go back to.
$KeptBesides = 10
# The kinds of manifest our build makes: an image, and an index that points at images. The parts of any other kind
# can't be told.
$ImageKinds = @('application/vnd.oci.image.manifest.v1+json', 'application/vnd.docker.distribution.manifest.v2+json')
$IndexKinds = @('application/vnd.oci.image.index.v1+json', 'application/vnd.docker.distribution.manifest.list.v2+json')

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
        if ($null -eq $images[0]) { throw "Azure names no image for a version of $App online, so there is no list." }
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

    # A manifest with no tag may be a part of a version the lists leave out, so it goes only when older than the tenth.
    # Known limit: a hidden newer version made of the same image as an older one still loses that image with it.
    $tenthTime = $null
    if ($newest.Count -ge $KeptBesides) {
        $tenth = $newest[$KeptBesides - 1]
        $tenthTime = @($tags | Where-Object { $_.digest -ceq $tenth } | ForEach-Object { Get-UtcTime $_.createdTime } | Sort-Object -Descending)[0]
    }
    foreach ($entry in $manifests) {
        if ($entry.tags -or $parts.ContainsKey($entry.digest) -or $why.ContainsKey($entry.digest)) { continue }
        $isOlder = $tenthTime -and (Get-UtcTime $entry.createdTime) -lt $tenthTime -and (Get-UtcTime $entry.lastUpdateTime) -lt $tenthTime
        if (-not $isOlder) { $why[$entry.digest] = 'may be a hidden version''s' }
    }

    $rows = @($manifests | Sort-Object { -not $_.tags }, { -(Get-UtcTime $_.createdTime).Ticks }, digest | ForEach-Object {
        [pscustomobject]@{ Digest = $_.digest; Tags = @($_.tags | Where-Object { $_ }); Time = Get-UtcTime $_.createdTime; IsPart = $parts.ContainsKey($_.digest); Why = $why[$_.digest] }
    })
    return [pscustomobject]@{ Kept = @($rows | Where-Object { $_.IsPart -or $_.Why }); Leaving = @($rows | Where-Object { -not ($_.IsPart -or $_.Why) }) }
}

function Write-ImageList($List) {
    # The list for a person: a line for each version, its digest last, and the parts of what stays as a count.
    $format = { '  {0,-18} {1:yyyy-MM-dd HH:mm}  {2,-25} {3}' -f $(if ($_.Tags) { $_.Tags -join ', ' } else { '(no tag)' }), $_.Time, $_.Why, $_.Digest }
    $stays = @($List.Kept | Where-Object { $_.Tags -or -not $_.IsPart })
    $versions = @($List.Leaving | Where-Object { $_.Tags })
    Write-Host "The images of $App in $Registry, $($AppInfo.Image). Times are UTC."
    Write-Host "Stays: $($stays.Count), and the $($List.Kept.Count - $stays.Count) parts they are made of"
    $stays | ForEach-Object $format | Write-Host
    Write-Host "Would go: $($versions.Count) with a tag, and $($List.Leaving.Count - $versions.Count) without"
    $List.Leaving | ForEach-Object $format | Write-Host
}

function Remove-Manifest([string]$Repository, [string]$Digest) {
    # The one place that deletes, and only ever one manifest, for good. The registry holds other products' images too,
    # so it trusts nobody: the repository is one in the table of apps, and the digest is a whole one.
    if (@($Apps.Values.Image) -cnotcontains $Repository) { throw "'$Repository' isn't one of the websites' repositories." }
    if ($Digest -cnotmatch '^sha256:[0-9a-f]{64}\z') { throw "'$Digest' isn't a whole digest." }
    Invoke-Az acr manifest delete -r $Registry -n "${Repository}@$Digest" --yes
}

function Assert-StillLeaving($List) {
    # A second look, just before deleting: everything on the list must still be one that would go. One that somebody
    # went back to or locked since, or that is gone, stops the run. What became old since the list changes nothing.
    $now = Get-ImageList
    $leaving = @($now.Leaving.Digest)
    foreach ($digest in $List.Leaving.Digest) {
        if ($leaving -ccontains $digest) { continue }
        $kept = $now.Kept | Where-Object { $_.Digest -ceq $digest }
        if (-not $kept) { throw "$digest is gone by now, so nothing was deleted." }
        throw "$digest should stay by now ($(if ($kept.Why) { $kept.Why } else { 'part of one that stays' })), so nothing was deleted."
    }
}

function Remove-ListedImages($List) {
    # Deletes what the list says would go, in its order, the versions before their parts, and nothing else. The first
    # one refused ends the run, and the next run takes the rest.
    $count = $List.Leaving.Count
    if ($count -eq 0) { Write-Host 'Nothing to delete.'; return }
    # False on a -WhatIf. It asks nobody for a yes, unless the run was given -Confirm.
    if (-not $PSCmdlet.ShouldProcess("$($AppInfo.Image) in $Registry", "Delete $count manifests, for good")) {
        Write-Host 'Nothing was deleted.'
        return
    }
    Assert-StillLeaving $List

    $deleted = 0
    foreach ($row in $List.Leaving) {
        try { Remove-Manifest $AppInfo.Image $row.Digest }
        catch { throw "$($row.Digest) wasn't deleted, so the run stops: $deleted of $count went before it. $_" }
        $deleted++
        Write-Host "Deleted $($row.Digest)"
    }
    Write-Host "Deleted $deleted of $count, for good."
}
