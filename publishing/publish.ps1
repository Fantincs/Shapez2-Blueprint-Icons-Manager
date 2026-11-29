<#
.SYNOPSIS
    Builds Blueprint Icons Manager and uploads it to the Steam Workshop with steamcmd.

.DESCRIPTION
    - Builds the mod in Release into publishing/build/ (NOT into the game's mods folder, so a Workshop subscriber gets no duplicate).
    - Copies only the files players need into publishing/content/ (no .pdb).
    - Writes a steamcmd .vdf from publishing/workshop-item.json. For an UPDATE (Workshop id already known) it sends only
      the mod files and the change note: title, description, preview image and visibility edited on Steam are left
      untouched. Add -UpdatePage to also overwrite them from workshop-item.json / workshop-description.txt / preview.png.
      The first upload always sends the page fields.
    - Runs steamcmd. YOU type your Steam password and Steam Guard code in steamcmd: the script never asks for or stores them.
    - After the first upload, steamcmd writes the new Workshop id back into the .vdf; the script saves it into workshop-item.json
      so later runs update the same item.

    Visibility (workshop-item.json): 0 = public, 1 = friends only, 2 = private, 3 = unlisted. Starts at 2 (private).

.EXAMPLE
    .\publishing\publish.ps1 -SteamUser my_steam_login
    .\publishing\publish.ps1 -SteamUser my_steam_login -DryRun     # prepare files only, no upload
    .\publishing\publish.ps1 -SteamUser my_steam_login -UpdatePage # also overwrite title/description/image/visibility
    .\publishing\publish.ps1 -SteamUser my_steam_login -UpdateDescription # also overwrite the description only
    Extra screenshots / GIFs cannot be sent by steamcmd: add them on the Workshop page.
#>
param(
    [Parameter(Mandatory = $true)][string]$SteamUser,
    [string]$SteamCmd = "$env:USERPROFILE\Documents\steamcmd\steamcmd.exe",
    [switch]$DryRun,
    [switch]$UpdatePage,
    [switch]$UpdateDescription
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$publishing = $PSScriptRoot
$project = Join-Path $root 'src\BlueprintManager'
$content = Join-Path $publishing 'content'
$itemFile = Join-Path $publishing 'workshop-item.json'
$vdf = Join-Path $publishing 'workshop-item.vdf'

if (-not $env:SPZ2_PATH -or -not $env:SPZ2_SHIFTER) { throw 'SPZ2_PATH / SPZ2_SHIFTER are not set (see docs/ARCHITECTURE.md, Build).' }
if (-not $DryRun -and -not (Test-Path $SteamCmd)) { throw "steamcmd not found: $SteamCmd" }

Write-Host '1/4 Building (Release)...'
$built = Join-Path $publishing 'build'
dotnet build $project -c Release --nologo -v quiet "-p:OutputPath=$built\"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

Write-Host '2/4 Staging content...'
if (Test-Path $content) { Remove-Item $content -Recurse -Force }
New-Item -ItemType Directory -Path (Join-Path $content 'Resources') | Out-Null
foreach ($file in 'BlueprintManager.dll', 'manifest.json', 'translations.json') {
    Copy-Item (Join-Path $built $file) $content
}
Copy-Item (Join-Path $built 'Resources\*.png') (Join-Path $content 'Resources')
Get-ChildItem $content -Recurse -File | ForEach-Object { Write-Host "   $($_.FullName.Substring($content.Length + 1))" }

Write-Host '3/4 Writing workshop-item.vdf...'
$item = Get-Content $itemFile -Raw -Encoding UTF8 | ConvertFrom-Json
function Escape-Vdf([string]$text) { $text.Replace('\', '\\').Replace('"', '\"') }
$description = Get-Content (Join-Path $publishing 'workshop-description.txt') -Raw -Encoding UTF8
$lines = @(
    '"workshopitem"',
    '{',
    "    `"appid`" `"2162800`"",
    "    `"publishedfileid`" `"$($item.publishedFileId)`"",
    "    `"contentfolder`" `"$(Escape-Vdf $content)`"",
    "    `"changenote`" `"$(Escape-Vdf $item.changeNote)`""
)
$sendPage = $UpdatePage -or $item.publishedFileId -eq '0'
if ($sendPage) {
    $lines += @(
        "    `"previewfile`" `"$(Escape-Vdf (Join-Path $publishing 'preview.png'))`"",
        "    `"visibility`" `"$($item.visibility)`"",
        "    `"title`" `"$(Escape-Vdf $item.title)`"",
        "    `"description`" `"$(Escape-Vdf $description)`""
    )
    Write-Host '   Page fields included (title, description, image, visibility).'
}
elseif ($UpdateDescription) {
    $lines += "    `"description`" `"$(Escape-Vdf $description)`""
    Write-Host '   Description included (from workshop-description.txt); title, image and visibility left as is.'
}
else {
    Write-Host '   Files + change note only: the Steam page is left as is.'
}
$lines += '}'
[System.IO.File]::WriteAllLines($vdf, $lines, (New-Object System.Text.UTF8Encoding($false)))

if ($DryRun) {
    Write-Host "Dry run: files ready in $content and $vdf. Nothing uploaded."
    return
}

Write-Host '4/4 Uploading with steamcmd...'
& $SteamCmd +login $SteamUser +workshop_build_item $vdf +quit
if ($LASTEXITCODE -ne 0) { throw "steamcmd failed (exit code $LASTEXITCODE)." }

$match = Select-String -Path $vdf -Pattern '"publishedfileid"\s+"(\d+)"'
if ($match) {
    $id = $match.Matches[0].Groups[1].Value
    if ($id -ne '0' -and $id -ne $item.publishedFileId) {
        $item.publishedFileId = $id
        $item | ConvertTo-Json | Set-Content $itemFile -Encoding UTF8
        Write-Host "Workshop id $id saved to workshop-item.json."
    }
    Write-Host "Page: https://steamcommunity.com/sharedfiles/filedetails/?id=$id"
}
