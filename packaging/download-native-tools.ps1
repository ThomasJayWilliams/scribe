<#
.SYNOPSIS
  Downloads Windows x64 ffmpeg (+ ffprobe) and SeaweedFS weed.exe into the server project
  (and optionally a publish staging folder) for local runs and MSI packaging.

.NOTES
  exiftool is already committed under src/ComfyUI.Scribe.Server/exiftool/.
  ffmpeg/ and seaweed/ are gitignored — this script fills them.
#>
[CmdletBinding()]
param(
    [string]$ServerDir = (Join-Path $PSScriptRoot "..\src\ComfyUI.Scribe.Server" | Resolve-Path -ErrorAction SilentlyContinue),
    [string]$StagingDir = "",
    [string]$SeaweedVersion = "4.56",
    [string]$FfmpegEssentialsUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip",
    [string]$CacheDir = (Join-Path $PSScriptRoot ".tools-cache")
)

$ErrorActionPreference = "Stop"

if (-not $ServerDir) {
    $ServerDir = Join-Path $PSScriptRoot "..\src\ComfyUI.Scribe.Server"
    $ServerDir = (Resolve-Path $ServerDir).Path
}

New-Item -ItemType Directory -Force -Path $CacheDir | Out-Null

function Get-ZipFile {
    param(
        [Parameter(Mandatory)][string]$Url,
        [Parameter(Mandatory)][string]$OutFile
    )
    if (Test-Path $OutFile) {
        Write-Host "Using cached $(Split-Path $OutFile -Leaf)"
        return
    }
    Write-Host "Downloading $Url"
    Invoke-WebRequest -Uri $Url -OutFile $OutFile -UseBasicParsing
}

function Expand-NeededBins {
    param(
        [Parameter(Mandatory)][string]$ZipPath,
        [Parameter(Mandatory)][string[]]$RelativeNameHints,
        [Parameter(Mandatory)][string]$DestDir,
        [Parameter(Mandatory)][hashtable]$RenameMap
    )

    $extractRoot = Join-Path $CacheDir ("extract-" + [Guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force -Path $extractRoot | Out-Null
    try {
        Expand-Archive -Path $ZipPath -DestinationPath $extractRoot -Force
        New-Item -ItemType Directory -Force -Path $DestDir | Out-Null

        foreach ($destName in $RenameMap.Keys) {
            $hint = $RenameMap[$destName]
            $found = Get-ChildItem -Path $extractRoot -Recurse -File |
                Where-Object { $_.Name -ieq $hint } |
                Select-Object -First 1
            if (-not $found) {
                throw "Could not find '$hint' inside $(Split-Path $ZipPath -Leaf)."
            }
            $target = Join-Path $DestDir $destName
            Copy-Item -Force $found.FullName $target
            Write-Host "Placed $target"
        }
    }
    finally {
        Remove-Item -Recurse -Force $extractRoot -ErrorAction SilentlyContinue
    }
}

function Install-ToolsInto {
    param([Parameter(Mandatory)][string]$Root)

    $ffmpegDir = Join-Path $Root "ffmpeg"
    $seaweedDir = Join-Path $Root "seaweed"

    $ffmpegZip = Join-Path $CacheDir "ffmpeg-release-essentials.zip"
    Get-ZipFile -Url $FfmpegEssentialsUrl -OutFile $ffmpegZip
    Expand-NeededBins -ZipPath $ffmpegZip -RelativeNameHints @("ffmpeg.exe", "ffprobe.exe") -DestDir $ffmpegDir -RenameMap @{
        "ffmpeg.exe"  = "ffmpeg.exe"
        "ffprobe.exe" = "ffprobe.exe"
    }

    $seaweedUrl = "https://github.com/seaweedfs/seaweedfs/releases/download/$SeaweedVersion/windows_amd64.zip"
    $seaweedZip = Join-Path $CacheDir "seaweedfs-$SeaweedVersion-windows_amd64.zip"
    Get-ZipFile -Url $seaweedUrl -OutFile $seaweedZip
    Expand-NeededBins -ZipPath $seaweedZip -RelativeNameHints @("weed.exe") -DestDir $seaweedDir -RenameMap @{
        "weed.exe" = "weed.exe"
    }
}

Write-Host "Installing native tools into server project: $ServerDir"
Install-ToolsInto -Root $ServerDir

if ($StagingDir) {
    New-Item -ItemType Directory -Force -Path $StagingDir | Out-Null
    Write-Host "Also staging tools into publish folder: $StagingDir"
    Install-ToolsInto -Root $StagingDir
}

Write-Host "Done. exiftool remains at src/ComfyUI.Scribe.Server/exiftool/ (committed)."
