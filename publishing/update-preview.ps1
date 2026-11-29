<#
.SYNOPSIS
    Replaces ONLY the Workshop preview image (logo) of the published item with publishing/preview.png.

.DESCRIPTION
    The .vdf sent to steamcmd contains only appid, publishedfileid and previewfile: title, description,
    visibility and mod files edited on Steam are left untouched. Your steamcmd login must already be cached
    (otherwise steamcmd asks for your password and Steam Guard code; the script never handles them).

.EXAMPLE
    .\publishing\update-preview.ps1 -SteamUser my_steam_login
#>
param(
    [Parameter(Mandatory = $true)][string]$SteamUser,
    [string]$SteamCmd = "$env:USERPROFILE\Documents\steamcmd\steamcmd.exe"
)

$ErrorActionPreference = 'Stop'
$publishing = $PSScriptRoot
$preview = Join-Path $publishing 'preview.png'
$item = Get-Content (Join-Path $publishing 'workshop-item.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if ($item.publishedFileId -eq '0') { throw 'No Workshop id yet: publish the item first with publish.ps1.' }
if (-not (Test-Path $preview)) { throw "Preview image not found: $preview" }
if ((Get-Item $preview).Length -gt 1MB) { throw 'Preview image is over 1 MB (Steam limit).' }
if (-not (Test-Path $SteamCmd)) { throw "steamcmd not found: $SteamCmd" }

$vdf = Join-Path $publishing 'preview-only.vdf'
$lines = @(
    '"workshopitem"',
    '{',
    '    "appid" "2162800"',
    "    `"publishedfileid`" `"$($item.publishedFileId)`"",
    "    `"previewfile`" `"$($preview.Replace('\', '\\'))`"",
    '}'
)
[System.IO.File]::WriteAllLines($vdf, $lines, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "Uploading new preview image for Workshop item $($item.publishedFileId)..."
& $SteamCmd +login $SteamUser +workshop_build_item $vdf +quit
if ($LASTEXITCODE -ne 0) { throw "steamcmd failed (exit code $LASTEXITCODE)." }
Write-Host "Done: https://steamcommunity.com/sharedfiles/filedetails/?id=$($item.publishedFileId)"
