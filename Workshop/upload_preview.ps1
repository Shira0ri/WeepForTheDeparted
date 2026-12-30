<#
.SYNOPSIS
    Uploads the animated Steam Workshop preview GIF for Weep for the Departed via SteamCMD.
.DESCRIPTION
    Validates Workshop\preview.gif is strictly under Steam's 1 MB (1,048,576 B) limit,
    ensures Workshop\update_preview.vdf has a numeric publishedfileid (and omits
    contentfolder so uploaded mod files stay untouched), then invokes SteamCMD.
.EXAMPLE
    .\Workshop\upload_preview.ps1 -SteamUser your_steam_username -PublishedFileId 1234567890
.EXAMPLE
    .\Workshop\upload_preview.ps1 -SteamUser your_steam_username -DryRun
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$SteamUser,

    [string]$PublishedFileId,

    [string]$ChangeNote = "Updated animated preview",

    [string]$SteamCmdPath,

    [switch]$DryRun
)

$ErrorActionPreference = "Stop"

$workshopDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$vdfPath = Join-Path $workshopDir "update_preview.vdf"
$gifPath = Join-Path $workshopDir "preview.gif"
$maxBytes = 1048576

if (-not (Test-Path -LiteralPath $gifPath)) {
    throw "Preview GIF not found: $gifPath"
}

$gifItem = Get-Item -LiteralPath $gifPath
if ($gifItem.Length -ge $maxBytes) {
    throw "Preview GIF is $($gifItem.Length) bytes, which meets or exceeds Steam's 1,048,576-byte limit."
}

if (-not (Test-Path -LiteralPath $vdfPath)) {
    throw "VDF file not found: $vdfPath"
}

$vdfContent = Get-Content -LiteralPath $vdfPath -Raw -Encoding UTF8

if ($PublishedFileId) {
    if ($PublishedFileId -notmatch '^\d+$') {
        throw "PublishedFileId must be numeric (copy the ?id=XXXXXXXXXX value from your Workshop URL)."
    }
    $vdfContent = [regex]::Replace(
        $vdfContent,
        '("publishedfileid"\s+)"[^"]*"',
        "`$1`"$PublishedFileId`""
    )
}

if ($ChangeNote) {
    $escapedNote = $ChangeNote -replace '"', '\"'
    $vdfContent = [regex]::Replace(
        $vdfContent,
        '("changenote"\s+)"[^"]*"',
        "`$1`"$escapedNote`""
    )
}

$escapedGifPath = $gifPath -replace '\\', '\\'
$vdfContent = [regex]::Replace(
    $vdfContent,
    '("previewfile"\s+)"[^"]*"',
    "`$1`"$escapedGifPath`""
)

if ($vdfContent -match '"contentfolder"') {
    throw "Refusing to run: update_preview.vdf must omit 'contentfolder' so mod files are not overwritten."
}

$idMatch = [regex]::Match($vdfContent, '"publishedfileid"\s+"([^"]*)"')
$effectiveId = if ($idMatch.Success) { $idMatch.Groups[1].Value } else { "" }
if ($effectiveId -notmatch '^\d+$') {
    throw "publishedfileid in $vdfPath is '$effectiveId'. Publish the mod in tModLoader first, then pass -PublishedFileId <id> or edit update_preview.vdf."
}

if ((-not $DryRun) -and ($PublishedFileId -or $PSBoundParameters.ContainsKey("ChangeNote"))) {
    [System.IO.File]::WriteAllText($vdfPath, $vdfContent, [System.Text.UTF8Encoding]::new($false))
    Write-Host "Updated $vdfPath (publishedfileid=$effectiveId)."
}

$resolvedSteamCmd = $null
if ($SteamCmdPath) {
    if (-not (Test-Path -LiteralPath $SteamCmdPath)) {
        throw "SteamCMD not found at: $SteamCmdPath"
    }
    $resolvedSteamCmd = (Resolve-Path -LiteralPath $SteamCmdPath).Path
} else {
    $cmd = Get-Command steamcmd -ErrorAction SilentlyContinue
    if ($cmd) {
        $resolvedSteamCmd = $cmd.Source
    } else {
        $candidates = @(
            "C:\steamcmd\steamcmd.exe",
            "C:\Tools\steamcmd\steamcmd.exe",
            "G:\steamcmd\steamcmd.exe",
            "D:\steamcmd\steamcmd.exe"
        )
        foreach ($c in $candidates) {
            if (Test-Path -LiteralPath $c) {
                $resolvedSteamCmd = $c
                break
            }
        }
    }
}

Write-Host ("Preview GIF : {0} ({1:N1} KB / 1,024.0 KB max)" -f $gifPath, ($gifItem.Length / 1KB))
Write-Host ("VDF File    : {0}" -f $vdfPath)
Write-Host ("Workshop ID : {0} (tModLoader AppID 1281930)" -f $effectiveId)

if ($DryRun) {
    $exeDisplay = if ($resolvedSteamCmd) { $resolvedSteamCmd } else { "steamcmd" }
    Write-Host "[DryRun] Would run:"
    Write-Host "  `"$exeDisplay`" +login $SteamUser +workshop_build_item `"$vdfPath`" +quit"
    exit 0
}

if (-not $resolvedSteamCmd) {
    throw "steamcmd.exe not found on PATH or standard folders. Install SteamCMD (https://developer.valvesoftware.com/wiki/SteamCMD) and pass -SteamCmdPath or add it to PATH."
}

& $resolvedSteamCmd +login $SteamUser +workshop_build_item $vdfPath +quit
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Done! Hard-refresh (Ctrl + F5) https://steamcommunity.com/sharedfiles/filedetails/?id=$effectiveId after 1-2 minutes."
