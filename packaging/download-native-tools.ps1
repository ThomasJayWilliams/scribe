<#
.SYNOPSIS
  Downloads Windows ffmpeg (+ ffprobe) and SeaweedFS weed.exe into the server project
  (and optionally a publish staging folder) for local runs and MSI packaging.

.PARAMETER Arch
  Target CPU arch for native tools: x64 (default) or arm64.

.NOTES
  exiftool is already committed under src/Scribe.Server/exiftool/ (x64 Perl pack;
  Windows on ARM runs it via x64 emulation).
  ffmpeg/ and seaweed/ are gitignored — this script fills them.
#>
[CmdletBinding()]
param(
    [string]$ServerDir = (Join-Path $PSScriptRoot "..\src\Scribe.Server" | Resolve-Path -ErrorAction SilentlyContinue),
    [string]$StagingDir = "",
    [ValidateSet("x64", "arm64")]
    [string]$Arch = "x64",
    [string]$SeaweedVersion = "4.56",
    [string]$CacheDir = (Join-Path $PSScriptRoot ".tools-cache")
)

$ErrorActionPreference = "Stop"

if (-not $ServerDir) {
    $ServerDir = Join-Path $PSScriptRoot "..\src\Scribe.Server"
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

    if ($Arch -eq "arm64") {
        # BtbN static GPL win-arm64 (bin\ffmpeg.exe + ffprobe.exe).
        $ffmpegUrl = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-winarm64-gpl.zip"
        $ffmpegZip = Join-Path $CacheDir "ffmpeg-master-latest-winarm64-gpl.zip"
    }
    else {
        # gyan.dev essentials (x64) — historical Scribe packaging source.
        $ffmpegUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip"
        $ffmpegZip = Join-Path $CacheDir "ffmpeg-release-essentials.zip"
    }

    # SeaweedFS ships Windows amd64 only (no windows_arm64.zip on their releases).
    # On Windows on ARM, weed.exe runs via x64 emulation (same approach as committed exiftool).
    $seaweedAsset = "windows_amd64.zip"

    Get-ZipFile -Url $ffmpegUrl -OutFile $ffmpegZip
    Expand-NeededBins -ZipPath $ffmpegZip -DestDir $ffmpegDir -RenameMap @{
        "ffmpeg.exe"  = "ffmpeg.exe"
        "ffprobe.exe" = "ffprobe.exe"
    }

    $seaweedUrl = "https://github.com/seaweedfs/seaweedfs/releases/download/$SeaweedVersion/$seaweedAsset"
    $seaweedZip = Join-Path $CacheDir "seaweedfs-$SeaweedVersion-$seaweedAsset"
    Get-ZipFile -Url $seaweedUrl -OutFile $seaweedZip
    Expand-NeededBins -ZipPath $seaweedZip -DestDir $seaweedDir -RenameMap @{
        "weed.exe" = "weed.exe"
    }
}

Write-Host "Installing native tools (Arch=$Arch) into server project: $ServerDir"
Install-ToolsInto -Root $ServerDir

if ($StagingDir) {
    New-Item -ItemType Directory -Force -Path $StagingDir | Out-Null
    Write-Host "Also staging tools into publish folder: $StagingDir"
    Install-ToolsInto -Root $StagingDir
}

Write-Host "Done. exiftool remains at src/Scribe.Server/exiftool/ (committed)."
