using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Scribe.Server;

public sealed class AppUpdateService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;
    private readonly UpdateOptions _options;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<AppUpdateService> _logger;
    private static int ApplyStarted; // 0 = idle, 1 = in flight (process-wide)

    /// <summary>Test hook only — launches the elevated updater; tests must not run a real installer.</summary>
    internal static Func<ProcessStartInfo, Process?> StartUpdaterProcess { get; set; } = Process.Start;

    public AppUpdateService(
        HttpClient http,
        IOptions<UpdateOptions> options,
        IHostApplicationLifetime lifetime,
        IWebHostEnvironment environment,
        ILogger<AppUpdateService> logger)
    {
        _http = http;
        _options = options.Value;
        _lifetime = lifetime;
        _environment = environment;
        _logger = logger;

        if (_http.DefaultRequestHeaders.UserAgent.Count == 0)
        {
            _http.DefaultRequestHeaders.UserAgent.Add(
                new ProductInfoHeaderValue("Scribe", AppVersion.Display.TrimStart('v')));
            _http.DefaultRequestHeaders.UserAgent.Add(
                new ProductInfoHeaderValue("(+https://github.com/ThomasJayWilliams/scribe)"));
        }

        _http.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }

    public async Task<UpdateStatusResponse> CheckAsync(CancellationToken cancellationToken)
    {
        if (!AppUpdatePlatform.IsSupported || !_options.Enabled)
        {
            return Status(
                "disabled",
                message: "Check for updates is only available in the shipped Windows build.");
        }

        try
        {
            var release = await FetchLatestReleaseAsync(cancellationToken);
            if (release is null)
            {
                return Status("error", message: "No GitHub release found.");
            }

            if (!AppVersionComparer.TryParse(release.TagName, out var latest))
            {
                return Status(
                    "error",
                    latestVersion: release.TagName,
                    releaseName: release.Name,
                    releaseUrl: release.HtmlUrl,
                    message: "Latest release tag is not a parseable version.");
            }

            var (msi, msiName) = FindMsiAsset(release);
            var cmp = AppVersionComparer.Compare(AppVersionComparer.Current, latest);
            if (cmp >= 0)
            {
                return Status(
                    "upToDate",
                    latestVersion: AppVersionComparer.Format(latest),
                    releaseName: release.Name,
                    releaseUrl: release.HtmlUrl,
                    msiAssetName: msiName,
                    msiUrl: msi?.BrowserDownloadUrl,
                    message: "You are on the latest release.");
            }

            if (msi is null || string.IsNullOrWhiteSpace(msi.BrowserDownloadUrl) || string.IsNullOrWhiteSpace(msiName))
            {
                var wanted = string.Join(", ", AppUpdatePlatform.ResolveMsiAssetCandidates(_options));
                return Status(
                    "error",
                    latestVersion: AppVersionComparer.Format(latest),
                    releaseName: release.Name,
                    releaseUrl: release.HtmlUrl,
                    message: $"Release is missing an MSI for {AppUpdatePlatform.ResolveRuntimeId()} (tried: {wanted}).");
            }

            return Status(
                "available",
                latestVersion: AppVersionComparer.Format(latest),
                releaseName: release.Name,
                releaseUrl: release.HtmlUrl,
                msiAssetName: msiName,
                msiUrl: msi.BrowserDownloadUrl,
                canInstall: true,
                message: "A newer MSI is available. Install will prompt for elevation, then restart Scribe.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or IOException)
        {
            _logger.LogWarning(ex, "Update check failed.");
            return Status("error", message: "Could not check GitHub Releases: " + ex.Message);
        }
    }

    public async Task<UpdateApplyResponse> ApplyAsync(CancellationToken cancellationToken)
    {
        if (!AppUpdatePlatform.IsSupported || !_options.Enabled)
        {
            return new UpdateApplyResponse
            {
                Accepted = false,
                Message = "Updates are disabled in this build."
            };
        }

        if (Interlocked.CompareExchange(ref ApplyStarted, 1, 0) != 0)
        {
            return new UpdateApplyResponse
            {
                Accepted = false,
                Message = "An update is already in progress."
            };
        }

        try
        {
            var status = await CheckAsync(cancellationToken);
            if (!status.CanInstall
                || string.IsNullOrWhiteSpace(status.MsiUrl)
                || string.IsNullOrWhiteSpace(status.LatestVersion)
                || string.IsNullOrWhiteSpace(status.MsiAssetName))
            {
                Interlocked.Exchange(ref ApplyStarted, 0);
                return new UpdateApplyResponse
                {
                    Accepted = false,
                    Message = status.Message ?? "No installable update is available."
                };
            }

            var workDir = Path.Combine(Path.GetTempPath(), "ScribeUpdate");
            Directory.CreateDirectory(workDir);
            var msiPath = Path.Combine(workDir, status.MsiAssetName);
            var shaName = AppUpdatePlatform.Sha256AssetName(status.MsiAssetName);
            var shaPath = Path.Combine(workDir, shaName);

            _logger.LogInformation(
                "Downloading update MSI {Asset} from {Url}",
                status.MsiAssetName,
                status.MsiUrl);
            await DownloadToFileAsync(status.MsiUrl, msiPath, cancellationToken);

            var release = await FetchLatestReleaseAsync(cancellationToken);
            var shaAsset = release is null ? null : FindAsset(release, shaName);
            if (shaAsset?.BrowserDownloadUrl is null)
            {
                Interlocked.Exchange(ref ApplyStarted, 0);
                return new UpdateApplyResponse
                {
                    Accepted = false,
                    Message = $"Release is missing asset '{shaName}' (hash verify required)."
                };
            }

            await DownloadToFileAsync(shaAsset.BrowserDownloadUrl, shaPath, cancellationToken);
            var expected = ParseSha256File(await File.ReadAllTextAsync(shaPath, cancellationToken));
            var actual = await ComputeSha256HexAsync(msiPath, cancellationToken);
            if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
            {
                Interlocked.Exchange(ref ApplyStarted, 0);
                _logger.LogError("MSI hash mismatch. expected={Expected} actual={Actual}", expected, actual);
                return new UpdateApplyResponse
                {
                    Accepted = false,
                    Message = "Downloaded MSI failed SHA-256 verification."
                };
            }

            var relaunchPath = ResolveRelaunchPath();
            var scriptPath = Path.Combine(workDir, "apply-update.ps1");
            await File.WriteAllTextAsync(
                scriptPath,
                BuildUpdaterScript(),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                cancellationToken);

            var args = string.Create(
                CultureInfo.InvariantCulture,
                $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\" -MsiPath \"{msiPath}\" -WaitPid {Environment.ProcessId} -RelaunchPath \"{relaunchPath}\"");

            var startInfo = new ProcessStartInfo
            {
                FileName = ResolvePowerShellPath(),
                Arguments = args,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = workDir
            };

            try
            {
                StartUpdaterProcess(startInfo);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                Interlocked.Exchange(ref ApplyStarted, 0);
                _logger.LogWarning(ex, "Elevated updater was not started (UAC cancelled?).");
                return new UpdateApplyResponse
                {
                    Accepted = false,
                    Message = "Elevation was cancelled or the updater could not start."
                };
            }

            _logger.LogInformation(
                "Update helper launched for {Version} ({Arch}); shutting down host for MSI MajorUpgrade.",
                status.LatestVersion,
                AppUpdatePlatform.ResolveRuntimeId());

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(750, CancellationToken.None);
                }
                catch (TaskCanceledException)
                {
                    // ignore
                }

                _lifetime.StopApplication();
            }, CancellationToken.None);

            return new UpdateApplyResponse
            {
                Accepted = true,
                TargetVersion = status.LatestVersion,
                Message = "Update accepted. Approve the elevation prompt; Scribe will restart after install."
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or JsonException)
        {
            Interlocked.Exchange(ref ApplyStarted, 0);
            _logger.LogWarning(ex, "Update apply failed.");
            return new UpdateApplyResponse
            {
                Accepted = false,
                Message = "Update failed: " + ex.Message
            };
        }
    }

    private UpdateStatusResponse Status(
        string state,
        string? latestVersion = null,
        string? releaseName = null,
        string? releaseUrl = null,
        string? msiAssetName = null,
        string? msiUrl = null,
        bool canInstall = false,
        string? message = null) =>
        new()
        {
            CurrentVersion = AppVersion.Display,
            State = state,
            Architecture = AppUpdatePlatform.IsSupported ? AppUpdatePlatform.ResolveRuntimeId() : null,
            LatestVersion = latestVersion,
            ReleaseName = releaseName,
            ReleaseUrl = releaseUrl,
            MsiAssetName = msiAssetName,
            MsiUrl = msiUrl,
            CanInstall = canInstall,
            Message = message
        };

    private (GitHubAsset? Asset, string? Name) FindMsiAsset(GitHubRelease release)
    {
        foreach (var name in AppUpdatePlatform.ResolveMsiAssetCandidates(_options))
        {
            var asset = FindAsset(release, name);
            if (asset?.BrowserDownloadUrl is not null)
            {
                return (asset, name);
            }
        }

        return (null, null);
    }

    private async Task<GitHubRelease?> FetchLatestReleaseAsync(CancellationToken cancellationToken)
    {
        var url =
            $"https://api.github.com/repos/{_options.GitHubOwner}/{_options.GitHubRepo}/releases/latest";
        using var response = await _http.GetAsync(url, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonSerializer.DeserializeAsync<GitHubRelease>(stream, JsonOptions, cancellationToken);
    }

    private static GitHubAsset? FindAsset(GitHubRelease release, string assetName) =>
        release.Assets?.FirstOrDefault(a =>
            string.Equals(a.Name, assetName, StringComparison.OrdinalIgnoreCase));

    private async Task DownloadToFileAsync(string url, string path, CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync(
            url,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var output = File.Create(path);
        await input.CopyToAsync(output, cancellationToken);
    }

    internal static string ParseSha256File(string contents)
    {
        foreach (var rawLine in contents.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var token = line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]
                .Split('\t', StringSplitOptions.RemoveEmptyEntries)[0]
                .Trim();
            if (token.Length == 64 && token.All(Uri.IsHexDigit))
            {
                return token.ToLowerInvariant();
            }
        }

        throw new InvalidOperationException("SHA-256 file did not contain a 64-character hex digest.");
    }

    private static async Task<string> ComputeSha256HexAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private string ResolveRelaunchPath()
    {
        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(processPath) && File.Exists(processPath))
        {
            return processPath;
        }

        return Path.Combine(_environment.ContentRootPath, "Scribe.Server.exe");
    }

    private static string ResolvePowerShellPath()
    {
        var systemRoot = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var windowsPowerShell = Path.Combine(systemRoot, "WindowsPowerShell", "v1.0", "powershell.exe");
        if (File.Exists(windowsPowerShell))
        {
            return windowsPowerShell;
        }

        return "powershell.exe";
    }

    private static string BuildUpdaterScript() =>
        """
        param(
          [Parameter(Mandatory = $true)][string]$MsiPath,
          [Parameter(Mandatory = $true)][int]$WaitPid,
          [Parameter(Mandatory = $true)][string]$RelaunchPath
        )
        $ErrorActionPreference = 'Stop'
        try {
          Wait-Process -Id $WaitPid -Timeout 120 -ErrorAction SilentlyContinue
        } catch {}
        Start-Sleep -Seconds 2
        Get-Process -Name 'weed','Scribe.Server' -ErrorAction SilentlyContinue |
          Where-Object { $_.Id -ne $PID } |
          Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 1
        $log = Join-Path $env:TEMP ('Scribe-msiexec-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log')
        $p = Start-Process -FilePath "$env:SystemRoot\System32\msiexec.exe" `
          -ArgumentList @('/i', $MsiPath, '/qn', 'REBOOT=ReallySuppress', '/L*v', $log) `
          -Wait -PassThru
        $code = $p.ExitCode
        if ($code -ne 0 -and $code -ne 3010) {
          throw "msiexec failed with exit code $code (log: $log)"
        }
        if (Test-Path -LiteralPath $RelaunchPath) {
          Start-Process -FilePath $RelaunchPath
        }
        """;

    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("html_url")]
        public string? HtmlUrl { get; set; }

        [JsonPropertyName("assets")]
        public List<GitHubAsset>? Assets { get; set; }
    }

    private sealed class GitHubAsset
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("browser_download_url")]
        public string? BrowserDownloadUrl { get; set; }
    }
}
