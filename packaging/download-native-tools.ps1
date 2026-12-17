<#
.SYNOPSIS
  Downloads ffmpeg.exe, ffprobe.exe and weed.exe from the Scribe GitHub Release
  (default tag v1.0.1) into the server project (and optionally a publish staging
  folder) for local runs and MSI packaging.

.PARAMETER Arch
  Target CPU arch (x64 default, arm64). Kept for build-msi.ps1 compatibility; the same
  Release binaries are used for both (arm64 builds run them via x64 emulation, as with
  the committed exiftool and the previous amd64-only weed.exe).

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
    [string]$ReleaseTag = "v1.0.1",
    [string]$ReleaseBaseUrl = "https://github.com/ThomasJayWilliams/scribe/releases/download/$ReleaseTag",
    [string]$CacheDir = (Join-Path $PSScriptRoot ".tools-cache")
)

$ErrorActionPreference = "Stop"

if (-not $ServerDir) {
    $ServerDir = Join-Path $PSScriptRoot "..\src\Scribe.Server"
    $ServerDir = (Resolve-Path $ServerDir).Path
}

New-Item -ItemType Directory -Force -Path $CacheDir | Out-Null

function Get-ToolFile {
    param(
        [Parameter(Mandatory)][string]$Url,
        [Parameter(Mandatory)][string]$OutFile
    )
    if (Test-Path $OutFile) {
        Write-Host "Using cached $(Split-Path $OutFile -Leaf)"
        return
    }
    Write-Host "Downloading $Url"
    $partial = "$OutFile.partial"
    try {
        Invoke-WebRequest -Uri $Url -OutFile $partial -UseBasicParsing
        Move-Item -Force $partial $OutFile
    }
    finally {
        Remove-Item -Force $partial -ErrorAction SilentlyContinue
    }
}

function Install-ToolsInto {
    param([Parameter(Mandatory)][string]$Root)

    $tools = @(
        @{ Name = "ffmpeg.exe";  Dir = "ffmpeg" },
        @{ Name = "ffprobe.exe"; Dir = "ffmpeg" },
        @{ Name = "weed.exe";    Dir = "seaweed" }
    )

    foreach ($tool in $tools) {
        $cached = Join-Path $CacheDir "$ReleaseTag-$($tool.Name)"
        Get-ToolFile -Url "$ReleaseBaseUrl/$($tool.Name)" -OutFile $cached

        $destDir = Join-Path $Root $tool.Dir
        New-Item -ItemType Directory -Force -Path $destDir | Out-Null
        $target = Join-Path $destDir $tool.Name
        Copy-Item -Force $cached $target
        Write-Host "Placed $target"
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
