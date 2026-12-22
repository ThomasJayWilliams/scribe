using System.Threading;
using FFMpegCore;
using Microsoft.AspNetCore.Http.Features;

namespace Scribe.Server
{
    public static class Program
    {
        private const string SingleInstanceMutexName = @"Local\Scribe.Server";

        public static void Main(string[] args)
        {
            StartupLogBuffer.Shared.Info("Scribe", "Scribe starting…");

            var openBrowser = ShouldOpenBrowser(args);
            var appUrl = DesktopBootHost.DefaultAppUrl;

            // Second Start Menu click should focus the existing app, not spawn another host.
            using var mutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
            if (HandleSecondInstance(
                    createdNew,
                    openBrowser,
                    appUrl,
                    DesktopBootHost.IsAppAlreadyUp,
                    DesktopBootHost.OpenBrowser))
            {
                return;
            }

            // Installed / published layouts: pin ContentRoot to the exe folder before boot UI.
            // Debug `dotnet run` keeps the project directory as ContentRoot (SDK default).
            string? contentRootOverride = null;
            if (IsDesktopHost())
            {
                contentRootOverride = ResolvePublishedContentRoot();
                Directory.SetCurrentDirectory(contentRootOverride);
            }

            var bootContentRoot = contentRootOverride ?? Directory.GetCurrentDirectory();
            DesktopBootHost? bootHost = null;
            if (openBrowser && !DesktopBootHost.IsAppAlreadyUp(appUrl))
            {
                // Bind the boot listener BEFORE opening the browser so Chrome never lands
                // on a refused connection / blank error page during startup.
                StartupLogBuffer.Shared.Info("Scribe", $"Starting boot UI on http://127.0.0.1:{DesktopBootHost.BootPort}/");
                bootHost = DesktopBootHost.TryStart(bootContentRoot, appUrl);
                if (bootHost is not null)
                {
                    StartupLogBuffer.Shared.Info("Scribe", "Boot UI listening — opening browser.");
                    Thread.Sleep(150);
                    DesktopBootHost.OpenBrowser(bootHost.BootUrl);
                }
                else
                {
                    StartupLogBuffer.Shared.Info("Scribe", "Boot UI bind failed; will open the app once Kestrel is up.");
                }
            }

            try
            {
                RunApp(args, contentRootOverride, appUrl, openBrowser, bootHost);
            }
            finally
            {
                bootHost?.Dispose();
            }
        }

        private static void RunApp(
            string[] args,
            string? contentRootOverride,
            string appUrl,
            bool openBrowser,
            DesktopBootHost? bootHost)
        {
            var app = BuildWebApplication(args, contentRootOverride, appUrl, openBrowser, bootHost);
            StartupLogBuffer.Shared.Info("Scribe", "SeaweedFS starting in the background…");
            app.Run();
        }

        /// <summary>
        /// Builds the desktop/web host without calling <see cref="WebApplication.Run()"/>.
        /// Used by production <see cref="RunApp"/> and by unit tests.
        /// </summary>
        internal static WebApplication BuildWebApplication(
            string[] args,
            string? contentRootOverride,
            string appUrl,
            bool openBrowser,
            DesktopBootHost? bootHost,
            Action<string>? openBrowserOverride = null)
        {
            var builder = contentRootOverride is null
                ? WebApplication.CreateBuilder(args)
                : WebApplication.CreateBuilder(new WebApplicationOptions
                {
                    Args = args,
                    ContentRootPath = contentRootOverride
                });

            // MSI / Start Menu launches may not start with ContentRoot as CWD.
            Directory.SetCurrentDirectory(builder.Environment.ContentRootPath);
            GlobalFFOptions.Configure(o =>
                o.BinaryFolder = Path.Combine(builder.Environment.ContentRootPath, "ffmpeg"));

            // Always capture Information+ lines for the boot / loading UI (no Debug/Trace).
            // LoggerFactory owns/disposes providers registered via AddProvider.
#pragma warning disable CA2000 // ownership transferred to LoggingBuilder / LoggerFactory
            builder.Logging.AddProvider(new StartupLogLoggerProvider());
#pragma warning restore CA2000
            ConfigureDesktopLogging(builder);
            StartupLogBuffer.Shared.Info("Scribe", "Building web host…");

            builder.WebHost.ConfigureKestrel(options =>
                options.Limits.MaxRequestBodySize = GeneralConstants.MaxUploadBytes);

            builder.Services.Configure<FormOptions>(options =>
                options.MultipartBodyLengthLimit = GeneralConstants.MaxUploadBytes);

            builder.Services.AddRazorPages();
            builder.Services.AddControllers(options =>
                options.Filters.Add<GlobalExceptionFilter>());

            var userData = ScribeUserData.EnsureLayoutAndMigrate(builder.Environment.ContentRootPath);
            StartupLogBuffer.Shared.Info("Scribe", "User data root: " + userData.Root);

            var scribeDbOptions = new ScribeDBOptions
            {
                DatabasePath = userData.DatabasePath
            };

            StartupLogBuffer.Shared.Info("Scribe", "Initializing SQLite…");
            new ScribeDBContext(scribeDbOptions).Initialize();
            StartupLogBuffer.Shared.Info("Scribe", "SQLite ready.");

            var seaweedOptions = builder.Configuration
                .GetSection("Seaweed")
                .Get<SeaweedFSOptions>();

            if (seaweedOptions is null)
            {
                throw new InvalidOperationException("Failed to get SeaweedFS options.");
            }

            seaweedOptions.ContentRootPath = builder.Environment.ContentRootPath;
            seaweedOptions.UserDataRootPath = userData.Root;

            builder.Services.AddSingleton(seaweedOptions);
            builder.Services.AddSingleton(scribeDbOptions);
            builder.Services.AddSingleton<SeaweedReadiness>();
            builder.Services.AddSingleton<SeaweedFSClient>();
            builder.Services.AddSingleton<ExiftoolWrapper>();
            builder.Services.AddSingleton<ThumbnailGenerator>();

            var comfyCloudOptions = builder.Configuration
                .GetSection(ComfyCloudOptions.SectionName)
                .Get<ComfyCloudOptions>() ?? new ComfyCloudOptions();
            builder.Services.AddSingleton(comfyCloudOptions);
            builder.Services.AddHttpClient<ComfyCloudClient>(client =>
                client.Timeout = TimeSpan.FromMinutes(10));

            builder.Services.AddSingleton<TagCommands>();
            builder.Services.AddSingleton<TagQueries>();
            builder.Services.AddSingleton<AssetQueries>();
            builder.Services.AddSingleton<AssetCommands>();
            // Lazy so WorkflowCommands Create/list does not construct ExifTool/Seaweed up-front.
            builder.Services.AddSingleton(sp => new Lazy<ExiftoolWrapper>(
                () => sp.GetRequiredService<ExiftoolWrapper>()));
            builder.Services.AddSingleton(sp => new Lazy<SeaweedFSClient>(
                () => sp.GetRequiredService<SeaweedFSClient>()));
            builder.Services.AddSingleton(sp => new Lazy<AssetQueries>(
                () => sp.GetRequiredService<AssetQueries>()));
            builder.Services.AddSingleton<WorkflowCommands>();
            builder.Services.AddSingleton<WorkflowQueries>();
            builder.Services.AddSingleton(sp => new Lazy<AssetCommands>(
                () => sp.GetRequiredService<AssetCommands>()));
            builder.Services.AddSingleton(sp => new Lazy<WorkflowCommands>(
                () => sp.GetRequiredService<WorkflowCommands>()));
            builder.Services.AddSingleton<ModelQueries>();
            builder.Services.AddSingleton<ModelCommands>();
            builder.Services.AddHttpClient<CivitAiClient>(client =>
                client.Timeout = TimeSpan.FromMinutes(2));
            builder.Services.AddScoped<CivitAiImportService>();
            builder.Services.AddSingleton<PipelineQueries>();
            builder.Services.AddSingleton<PipelineCommands>();
            builder.Services.AddSingleton(sp => new Lazy<PipelineCommands>(
                () => sp.GetRequiredService<PipelineCommands>()));
            builder.Services.AddSingleton<ProjectQueries>();
            builder.Services.AddSingleton<ProjectCommands>();
            builder.Services.AddSingleton<AppSettingsCommands>();
            builder.Services.AddSingleton<AppSettingsQueries>();
            builder.Services.AddSingleton<ComfyCloudJobCommands>();
            builder.Services.AddSingleton<ComfyCloudJobQueries>();
            builder.Services.AddScoped<ComfyCloudService>();
            builder.Services.AddScoped(sp => new Lazy<ComfyCloudService>(
                () => sp.GetRequiredService<ComfyCloudService>()));

            builder.Services.AddScoped<GlobalExceptionFilter>();

            builder.Services.AddSingleton<LocalSessionGate>();
            builder.Services.AddHostedService<SeeweadFSHostedService>();
            // Default tab-close mode keeps the host up; Settings can opt into shutdown-on-close.

            builder.Services.Configure<UpdateOptions>(
                builder.Configuration.GetSection(UpdateOptions.SectionName));
            builder.Services.AddHttpClient<AppUpdateService>(client =>
                client.Timeout = TimeSpan.FromMinutes(10));

            StartupLogBuffer.Shared.Info("Scribe", "Starting Kestrel…");
            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                app.UseHsts();
            }

            // Local desktop host is HTTP-only (appsettings Urls). Keep HTTPS redirect off
            // so Start Menu / boot handoff never bounce to a missing TLS endpoint.
            if (!IsDesktopHost())
            {
                app.UseHttpsRedirection();
            }

            // Physical wwwroot, not MapStaticAssets: the MSI build bundles/minifies wwwroot after
            // `dotnet publish`, which would leave the publish-time static asset manifest (sizes,
            // ETags, missing files) out of sync with disk and fail SendFile with
            // ArgumentOutOfRangeException ('count').
            app.UseStaticFiles();
            app.UseRouting();
            app.MapRazorPages();
            app.MapControllers();

            RegisterLifetimeHooks(
                app,
                builder.Environment.ContentRootPath,
                appUrl,
                openBrowser,
                bootHost,
                openBrowserOverride);

            return app;
        }

        /// <summary>ApplicationStarted / ApplicationStopping hooks extracted for tests.</summary>
        internal static void RegisterLifetimeHooks(
            WebApplication app,
            string contentRoot,
            string appUrl,
            bool openBrowser,
            DesktopBootHost? bootHost,
            Action<string>? openBrowserOverride = null)
        {
            var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
            var openBrowserAction = openBrowserOverride ?? DesktopBootHost.OpenBrowser;

            lifetime.ApplicationStarted.Register(() =>
            {
                TryWriteProcessRegistry(contentRoot);
                StartupLogBuffer.Shared.Info("Scribe", $"Kestrel is listening at {appUrl}");
                // Keep the boot listener briefly so a slow handoff can still fetch logo/session script.
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(45), lifetime.ApplicationStopping);
                    }
                    catch (OperationCanceledException)
                    {
                        // shutting down
                    }
                    finally
                    {
                        bootHost?.Dispose();
                    }
                });

                // If the early boot page could not start, open the app URL now that Kestrel is up
                // (in-app boot overlay + Info logs — never a blank refused page).
                if (ShouldOpenAppAfterKestrelStart(openBrowser, bootHostStarted: bootHost is not null))
                {
                    openBrowserAction(appUrl);
                }
            });

            lifetime.ApplicationStopping.Register(() =>
                ScribeProcessRegistry.Clear(contentRoot));
        }

        internal static void TryWriteProcessRegistry(string contentRoot)
        {
            try
            {
                ScribeProcessRegistry.Write(contentRoot);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                StartupLogBuffer.Shared.Info("Scribe", "Could not write process registry: " + ex.Message);
            }
        }

        /// <summary>
        /// When another instance owns the mutex, optionally open the running app / boot URL.
        /// Returns true when this process should exit immediately.
        /// </summary>
        internal static bool HandleSecondInstance(
            bool createdNew,
            bool openBrowser,
            string appUrl,
            Func<string, bool> isAppAlreadyUp,
            Action<string> openBrowserAction)
        {
            if (createdNew)
            {
                return false;
            }

            if (openBrowser || OperatingSystem.IsWindows())
            {
                var target = ResolveSecondInstanceUrl(appUrl, isAppAlreadyUp);
                openBrowserAction(target);
            }

            return true;
        }

        internal static string ResolveSecondInstanceUrl(
            string appUrl,
            Func<string, bool> isAppAlreadyUp)
        {
            return isAppAlreadyUp(appUrl)
                ? appUrl
                : $"http://127.0.0.1:{DesktopBootHost.BootPort}/?app={Uri.EscapeDataString(appUrl)}";
        }

        /// <summary>
        /// Whether the ApplicationStarted callback should open the app URL because early boot UI failed.
        /// </summary>
        internal static bool ShouldOpenAppAfterKestrelStart(bool openBrowser, bool bootHostStarted)
            => openBrowser && !bootHostStarted;

        internal static string ResolveDesktopLogDirectory(string contentRootPath)
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return string.IsNullOrWhiteSpace(localAppData)
                ? Path.Combine(contentRootPath, "logs")
                : Path.Combine(localAppData, "Scribe", "logs");
        }

        private static void ConfigureDesktopLogging(WebApplicationBuilder builder)
        {
            if (!IsDesktopHost() && !builder.Environment.IsProduction())
            {
                return;
            }

            var logDir = ResolveDesktopLogDirectory(builder.Environment.ContentRootPath);
            Directory.CreateDirectory(logDir);
            var logPath = Path.Combine(logDir, "scribe.log");
            // LoggerFactory owns/disposes providers registered via AddProvider.
#pragma warning disable CA2000 // ownership transferred to LoggingBuilder / LoggerFactory
            builder.Logging.AddProvider(new SimpleFileLoggerProvider(logPath));
#pragma warning restore CA2000
        }

        internal static bool ShouldOpenBrowser(string[] args)
        {
            if (args.Any(a => string.Equals(a, "--no-browser", StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            if (args.Any(a =>
                    string.Equals(a, "--open-browser", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(a, "--desktop", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            // Installed WinExe / Release publish: open immediately.
            // Debug `dotnet run` keeps the console and does not steal focus.
            return IsDesktopHost();
        }

        internal static bool IsDesktopHost()
        {
            // WinExe Release has no console; treat as the desktop shipping path.
            if (!OperatingSystem.IsWindows())
            {
                return false;
            }

#if DEBUG
            return false;
#else
            return true;
#endif
        }

        internal static string ResolvePublishedContentRoot() =>
            ResolvePublishedContentRoot(AppContext.BaseDirectory);

        internal static string ResolvePublishedContentRoot(string? baseDir)
        {
            // Prefer the directory of the running exe (Program Files install / publish folder).
            if (!string.IsNullOrWhiteSpace(baseDir) && Directory.Exists(baseDir))
            {
                return Path.GetFullPath(baseDir);
            }

            return ProcessDirectory.GetCurrentOrBase();
        }
    }
}
