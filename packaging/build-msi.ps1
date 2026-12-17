<#
.SYNOPSIS
  Publishes Scribe.Server as self-contained Windows and builds an MSI with WiX v5.

.DESCRIPTION
  Run on Windows (PowerShell 5.1+ or 7+). Requires:
    - .NET SDK that can build TargetFramework net10.0
    - Node.js 18+ (npm) for MSI-only wwwroot bundle/minify via esbuild
    - Network access the first time (downloads ffmpeg/ffprobe/weed from the v1.0.1 GitHub Release, restores WiX SDK, npm esbuild)

  Output (per -Runtime):
    artifacts\publish\win-x64\       — published app + bundled tools (minified wwwroot)
    artifacts\msi\Scribe-win-x64.msi
    artifacts\publish\win-arm64\
    artifacts\msi\Scribe-win-arm64.msi
  Plus companion .sha256 next to each MSI.

  Frontend: after publish, packaging/minify-wwwroot.mjs writes scribe*.min.js/css into the
  publish wwwroot (Debug/dev source tree stays readable). Layout serves the bundle when those
  files exist. Minify only — no obfuscation.

.EXAMPLE
  .\packaging\build-msi.ps1
  .\packaging\build-msi.ps1 -Runtime win-arm64
  .\packaging\build-msi.ps1 -SkipToolDownload   # when ffmpeg/ and seaweed/ already exist
  .\packaging\build-msi.ps1 -SkipFrontendMinify  # publish without esbuild (not for shipping)
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [ValidateSet("win-x64", "win-arm64")]
    [string]$Runtime = "win-x64",
    [string]$ProductVersion = "",
    [switch]$SkipToolDownload,
    [switch]$SkipPublish,
    [switch]$SkipFrontendMinify
)

$ErrorActionPreference = "Stop"

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$ServerProj = Join-Path $RepoRoot "src\Scribe.Server\Scribe.Server.csproj"
$PublishDir = Join-Path $RepoRoot "artifacts\publish\$Runtime"
$MsiOutDir = Join-Path $RepoRoot "artifacts\msi"
$WixProj = Join-Path $PSScriptRoot "msi\Scribe.Installer.wixproj"

$Arch = if ($Runtime -eq "win-arm64") { "arm64" } else { "x64" }
$InstallerPlatform = if ($Arch -eq "arm64") { "arm64" } else { "x64" }
$MsiBaseName = "Scribe-$Runtime"

if (-not $ProductVersion) {
    [xml]$csproj = Get-Content $ServerProj
    $ProductVersion = $csproj.Project.PropertyGroup.Version |
        Where-Object { $_ -and $_.Trim() } |
        Select-Object -First 1
    if (-not $ProductVersion) { $ProductVersion = "1.0.0" }
}

# WiX Version wants up to 4 numeric parts.
if ($ProductVersion -notmatch '^\d+(\.\d+){1,3}$') {
    throw "ProductVersion '$ProductVersion' is not a valid MSI version (use Major.Minor.Build[.Revision])."
}

Write-Host "ProductVersion=$ProductVersion"
Write-Host "Runtime=$Runtime Arch=$Arch InstallerPlatform=$InstallerPlatform"
Write-Host "PublishDir=$PublishDir"
Write-Host "MsiBaseName=$MsiBaseName"

# ImageSharp 4.x requires a Six Labors license for non-Debug builds.
# License string is "Id=...;Kind=...;ExpiryDateUtc=...;Key=...".
# MSBuild splits on ';' in BOTH -p:SixLaborsLicenseKey=... AND env-imported properties
# (ValidateLicense then fails with: key 'Kind' was not present in the dictionary).
# Always feed the key via a temp sixlabors.lic + SixLaborsLicenseFile, and clear the
# env properties so ImageSharp's target reads the file instead of a truncated key.
$sixLaborsArgs = @()
$tempLicensePath = $null
$licFile = Get-ChildItem -Path $RepoRoot -Filter "sixlabors.lic" -Recurse -ErrorAction SilentlyContinue |
    Select-Object -First 1

$rawLicense = $null
if ($env:SixLaborsLicenseKey) {
    $rawLicense = $env:SixLaborsLicenseKey
}
elseif ($env:SIXLABORS_LICENSE_KEY) {
    $rawLicense = $env:SIXLABORS_LICENSE_KEY
}

if ($rawLicense) {
    $trimmed = $rawLicense.Trim()
    if ($trimmed -notmatch '(?i)(^|;)\s*Kind=') {
        throw @"
SIXLABORS_LICENSE_KEY / SixLaborsLicenseKey must be the full sixlabors.lic contents
(must include Kind=..., e.g. Id=...;Kind=Community;ExpiryDateUtc=...;Key=...).
Secret length after Trim=$($trimmed.Length). Re-paste the full file from
https://sixlabors.com/pricing/ into the GitHub Actions secret (not only the Key field).
"@
    }
    $tempLicensePath = Join-Path ([System.IO.Path]::GetTempPath()) ("scribe-sixlabors-" + [guid]::NewGuid().ToString("N") + ".lic")
    [System.IO.File]::WriteAllText($tempLicensePath, $trimmed)
    Write-Host "Wrote Six Labors license to temp file for SixLaborsLicenseFile (avoids MSBuild ';' splitting)."
    $sixLaborsArgs += "-p:SixLaborsLicenseFile=$tempLicensePath"
    # Clear so Directory.Build.props / ImageSharp do not prefer a truncated env property.
    Remove-Item Env:SixLaborsLicenseKey -ErrorAction SilentlyContinue
    Remove-Item Env:SIXLABORS_LICENSE_KEY -ErrorAction SilentlyContinue
}
elseif ($licFile) {
    Write-Host "Using SixLabors license file: $($licFile.FullName)"
    $sixLaborsArgs += "-p:SixLaborsLicenseFile=$($licFile.FullName)"
}
elseif ($Configuration -notlike "Debug*") {
    Write-Warning @"
No SixLaborsLicenseKey / SIXLABORS_LICENSE_KEY env var and no sixlabors.lic found.
Release publish will fail until you add one (https://sixlabors.com/pricing/).
Place sixlabors.lic at the repo root, or set the env to the full license string
(Id=...;Kind=...;ExpiryDateUtc=...;Key=...).
"@
}

if (-not $SkipToolDownload) {
    & (Join-Path $PSScriptRoot "download-native-tools.ps1") `
        -ServerDir (Join-Path $RepoRoot "src\Scribe.Server") `
        -Arch $Arch
}

if (-not $SkipPublish) {
    if (Test-Path $PublishDir) {
        Remove-Item -Recurse -Force $PublishDir
    }
    New-Item -ItemType Directory -Force -Path $PublishDir | Out-Null

    Write-Host "dotnet publish ($Configuration, $Runtime, self-contained)..."
    $publishArgs = @(
        "publish", $ServerProj,
        "-c", $Configuration,
        "-r", $Runtime,
        "--self-contained", "true",
        "-p:PublishSingleFile=false",
        "-p:DebugType=None",
        "-p:DebugSymbols=false",
        "-o", $PublishDir
    ) + $sixLaborsArgs

    try {
        & dotnet @publishArgs

        if ($LASTEXITCODE -ne 0) {
            throw "dotnet publish failed with exit code $LASTEXITCODE"
        }
    }
    finally {
        if ($tempLicensePath -and (Test-Path $tempLicensePath)) {
            Remove-Item -Force $tempLicensePath -ErrorAction SilentlyContinue
        }
    }
}

# Ensure tools exist in the publish tree even if CopyToPublishDirectory skipped missing files.
$toolScript = Join-Path $PSScriptRoot "download-native-tools.ps1"
if (-not $SkipToolDownload) {
    & $toolScript `
        -ServerDir (Join-Path $RepoRoot "src\Scribe.Server") `
        -StagingDir $PublishDir `
        -Arch $Arch
}
else {
    foreach ($pair in @(
        @{ Src = "ffmpeg"; Files = @("ffmpeg.exe", "ffprobe.exe") },
        @{ Src = "seaweed"; Files = @("weed.exe") }
    )) {
        $srcDir = Join-Path $RepoRoot "src\Scribe.Server\$($pair.Src)"
        $dstDir = Join-Path $PublishDir $pair.Src
        New-Item -ItemType Directory -Force -Path $dstDir | Out-Null
        foreach ($f in $pair.Files) {
            $src = Join-Path $srcDir $f
            if (-not (Test-Path $src)) {
                throw "Missing $src run without -SkipToolDownload or place the binary manually."
            }
            Copy-Item -Force $src (Join-Path $dstDir $f)
        }
    }
}

# exiftool is published via the csproj; verify.
$exif = Join-Path $PublishDir "exiftool\exiftool.exe"
if (-not (Test-Path $exif)) {
    throw "Publish output is missing exiftool.exe at $exif"
}

foreach ($required in @(
    (Join-Path $PublishDir "Scribe.Server.exe"),
    (Join-Path $PublishDir "ffmpeg\ffmpeg.exe"),
    (Join-Path $PublishDir "ffmpeg\ffprobe.exe"),
    (Join-Path $PublishDir "seaweed\weed.exe"),
    $exif
)) {
    if (-not (Test-Path $required)) {
        throw "Missing required payload file: $required"
    }
}

# Copy third-party notices next to the app for redistributors.
$notices = Join-Path $PSScriptRoot "licenses\THIRD-PARTY-NOTICES.md"
if (Test-Path $notices) {
    Copy-Item -Force $notices (Join-Path $PublishDir "THIRD-PARTY-NOTICES.md")
}

# MSI-only: bundle + minify wwwroot (esbuild). Source tree / Debug stay readable.
if (-not $SkipFrontendMinify) {
    $publishedWwwroot = Join-Path $PublishDir "wwwroot"
    if (-not (Test-Path $publishedWwwroot)) {
        throw "Publish output is missing wwwroot at $publishedWwwroot"
    }
    $node = Get-Command node -ErrorAction SilentlyContinue
    $npm = Get-Command npm -ErrorAction SilentlyContinue
    if (-not $node -or -not $npm) {
        throw "Node.js + npm are required to minify wwwroot for the MSI. Install Node 18+ or pass -SkipFrontendMinify."
    }
    Write-Host "Installing packaging npm deps (esbuild)..."
    Push-Location $PSScriptRoot
    try {
        if (Test-Path (Join-Path $PSScriptRoot "package-lock.json")) {
            & npm ci --no-fund --no-audit
        }
        else {
            & npm install --no-fund --no-audit
        }
        if ($LASTEXITCODE -ne 0) {
            throw "npm install failed with exit code $LASTEXITCODE"
        }
        Write-Host "Bundling/minifying publish wwwroot..."
        & node .\minify-wwwroot.mjs $publishedWwwroot
        if ($LASTEXITCODE -ne 0) {
            throw "minify-wwwroot.mjs failed with exit code $LASTEXITCODE"
        }
    }
    finally {
        Pop-Location
    }
    foreach ($required in @(
        (Join-Path $publishedWwwroot "js\scribe-controls.min.js"),
        (Join-Path $publishedWwwroot "js\scribe.min.js"),
        (Join-Path $publishedWwwroot "css\scribe.min.css")
    )) {
        if (-not (Test-Path $required)) {
            throw "Frontend minify did not produce: $required"
        }
    }
}

New-Item -ItemType Directory -Force -Path $MsiOutDir | Out-Null

# Trailing separator helps WiX Files Include="$(PublishDir)**"
$PublishDirForWix = $PublishDir.TrimEnd('\', '/') + '\'

Write-Host "Building MSI with WiX ($InstallerPlatform)..."
dotnet build $WixProj `
    -c $Configuration `
    -p:ProductVersion=$ProductVersion `
    -p:PublishDir=$PublishDirForWix `
    -p:OutputPath=$MsiOutDir\ `
    -p:OutputName=$MsiBaseName `
    -p:InstallerPlatform=$InstallerPlatform

if ($LASTEXITCODE -ne 0) {
    throw "WiX build failed with exit code $LASTEXITCODE"
}

$msi = Get-ChildItem $MsiOutDir -Filter "$MsiBaseName.msi" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $msi) {
    # Fallback: any newly built msi matching runtime name prefix.
    $msi = Get-ChildItem $MsiOutDir -Filter "*.msi" |
        Where-Object { $_.Name -like "$MsiBaseName*" } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
}
if (-not $msi) {
    throw "No .msi produced under $MsiOutDir for $MsiBaseName"
}

$shaTarget = Join-Path $MsiOutDir "$MsiBaseName.msi"
if ($msi.FullName -ne $shaTarget) {
    Copy-Item -Force $msi.FullName $shaTarget
}
$hash = (Get-FileHash -Algorithm SHA256 -Path $shaTarget).Hash.ToLowerInvariant()
Set-Content -Path ($shaTarget + ".sha256") -Value "$hash  $MsiBaseName.msi" -Encoding ascii

Write-Host ""
Write-Host "MSI ready: $shaTarget"
Write-Host "SHA256: $($shaTarget).sha256"
Write-Host "Installs to: %ProgramFiles%\Scribe"
Write-Host "User data: %LocalAppData%\Scribe (SQLite DB + Seaweed volume)"
Write-Host "Start Menu: Scribe (Working Directory = install folder)"
Write-Host "Launch: Start Menu Scribe (WinExe opens browser to loading tab on :18765, then :5062)"
Write-Host "Installer UI lets you choose the install folder (WixUI_InstallDir)."
Write-Host "Close the Scribe browser tab to shut the app down gracefully."
Write-Host "Six Labors: set `$env:SixLaborsLicenseKey or place sixlabors.lic at repo root before Release publish."
