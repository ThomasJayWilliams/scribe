using ComfyUI.Scribe.Server.Controllers;
using ComfyUI.Scribe.Server.Data;
using ComfyUI.Scribe.Server.Media;
using ComfyUI.Scribe.Server.Storage;
using ConfyUI.Scribe.Server;
using Microsoft.AspNetCore.Http.Features;

namespace ComfyUI.Scribe.Server
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.WebHost.ConfigureKestrel(options =>
            {
                options.Limits.MaxRequestBodySize = FilesController.MaxUploadBytes;
            });

            builder.Services.Configure<FormOptions>(options =>
            {
                options.MultipartBodyLengthLimit = FilesController.MaxUploadBytes;
            });

            builder.Services.AddRazorPages();
            builder.Services.AddControllers(options =>
            {
                options.Filters.Add<GlobalExceptionFilter>();
            });

            var databasePath = Path.Combine(builder.Environment.ContentRootPath, DataConstants.DBName);

            new ScribeDBContext(new ScribeDBOptions
            {
                DatabasePath = Path.Combine(builder.Environment.ContentRootPath, DataConstants.DBName)
            }).Initialize();
            
            var database = new ScribeDatabase(databasePath);
            var seaweedOptions = builder.Configuration
                .GetSection("Seaweed")
                .Get<SeaweedFSOptions>();

            if (seaweedOptions is null)
            {
                throw new NullReferenceException("Failed to get SeaweedFS options.");
            }

            seaweedOptions.ContentRootPath = builder.Environment.ContentRootPath;

            builder.Services.AddSingleton(database);
            builder.Services.AddSingleton(seaweedOptions);
            builder.Services.AddSingleton<SeaweedFSClient>();
            builder.Services.AddSingleton<SeaweedFSServerManager>();
            builder.Services.AddSingleton<ImageThumbnails>();
            builder.Services.AddSingleton<LoraThumbnails>();
            builder.Services.AddSingleton<ModelThumbnails>();
            builder.Services.AddSingleton<ComfyMetadata>();
            builder.Services.AddSingleton<CivitaiClient>();
            builder.Services.AddSingleton<ExifTool>();

            builder.Services.AddSingleton<TagCommands>();
            builder.Services.AddSingleton<TagQueries>();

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

            app.UseHttpsRedirection();
            app.UseRouting();
            app.MapStaticAssets();
            app.MapRazorPages().WithStaticAssets();
            app.MapControllers();

            app.Run();
        }
    }
}
