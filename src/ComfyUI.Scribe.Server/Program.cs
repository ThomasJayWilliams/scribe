using FFMpegCore;
using FluentValidation;
using Microsoft.AspNetCore.Http.Features;

namespace ComfyUI.Scribe.Server
{
    public class Program
    {
        public static void Main(string[] args)
        {
            ValidatorOptions.Global.LanguageManager.Enabled = false;
            GlobalFFOptions.Configure(o =>
            {
                o.BinaryFolder = "./ffmpeg";
            });
            
            var builder = WebApplication.CreateBuilder(args);

            builder.WebHost.ConfigureKestrel(options =>
            {
                options.Limits.MaxRequestBodySize = GeneralConstants.MaxUploadBytes;
            });

            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            builder.Services.Configure<FormOptions>(options =>
            {
                options.MultipartBodyLengthLimit = GeneralConstants.MaxUploadBytes;
            });

            builder.Services.AddRazorPages();
            builder.Services.AddControllers(options =>
            {
                options.Filters.Add<GlobalExceptionFilter>();
            });

            var databasePath = Path.Combine(builder.Environment.ContentRootPath, DataConstants.DBName);
            var scribeDbOptions = new ScribeDBOptions
            {
                DatabasePath = Path.Combine(builder.Environment.ContentRootPath, DataConstants.DBName)
            };

            new ScribeDBContext(scribeDbOptions).Initialize();

            var seaweedOptions = builder.Configuration
                .GetSection("Seaweed")
                .Get<SeaweedFSOptions>();

            if (seaweedOptions is null)
            {
                throw new NullReferenceException("Failed to get SeaweedFS options.");
            }

            seaweedOptions.ContentRootPath = builder.Environment.ContentRootPath;

            builder.Services.AddSingleton(seaweedOptions);
            builder.Services.AddSingleton(scribeDbOptions);
            builder.Services.AddSingleton<SeaweedFSClient>();
            builder.Services.AddSingleton<ExiftoolWrapper>();
            builder.Services.AddSingleton<ThumbnailGenerator>();

            var comfyCloudOptions = builder.Configuration
                .GetSection(ComfyCloudOptions.SectionName)
                .Get<ComfyCloudOptions>() ?? new ComfyCloudOptions();
            builder.Services.AddSingleton(comfyCloudOptions);
            builder.Services.AddHttpClient<ComfyCloudClient>(client =>
            {
                client.Timeout = TimeSpan.FromMinutes(10);
            });

            builder.Services.AddSingleton<TagCommands>();
            builder.Services.AddSingleton<TagQueries>();
            builder.Services.AddSingleton<AssetQueries>();
            builder.Services.AddSingleton<AssetCommands>();
            builder.Services.AddSingleton<AppSettingsCommands>();
            builder.Services.AddSingleton<AppSettingsQueries>();
            builder.Services.AddSingleton<ComfyCloudJobCommands>();
            builder.Services.AddSingleton<ComfyCloudJobQueries>();
            builder.Services.AddScoped<ComfyCloudService>();

            builder.Services.AddTransient<TagAddUpdateRequestValidator>();
            builder.Services.AddTransient<TagGetRequestValidator>();

            builder.Services.AddScoped<GlobalExceptionFilter>();

            builder.Services.AddHostedService<SeeweadFSHostedService>();

            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                app.UseHsts();
            }

            else
            {                
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseHttpsRedirection();
            app.UseRouting();
            app.MapStaticAssets();
            app.MapRazorPages().WithStaticAssets();
            app.MapControllers();

            app.Run();
        }
    }
}
