using ComfyUI.Scribe.Server.Controllers;
using ComfyUI.Scribe.Server.Data;
using ComfyUI.Scribe.Server.Media;
using ComfyUI.Scribe.Server.Storage;
using Microsoft.AspNetCore.Http.Features;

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
    options.Filters.Add(new VolumeStorageExceptionFilter());
});

var databasePath = Path.Combine(builder.Environment.ContentRootPath, "ComfyUI.Scribe.db");
var database = new ScribeDatabase(databasePath);
database.Initialize();
var seaweedOptions = SeaweedOptions.From(builder.Configuration, builder.Environment.ContentRootPath);
var seaweedStore = new SeaweedStore(seaweedOptions);
builder.Services.AddSingleton(database);
builder.Services.AddSingleton(seaweedStore);
builder.Services.AddSingleton<ImageThumbnails>();
builder.Services.AddSingleton<LoraThumbnails>();
builder.Services.AddSingleton<ModelThumbnails>();
builder.Services.AddSingleton<ComfyMetadata>();
builder.Services.AddSingleton<CivitaiClient>();
builder.Services.AddSingleton<ExifTool>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();
app.MapControllers();

var seaweedHost = new SeaweedHost(seaweedOptions, seaweedStore, app.Logger);
try
{
    await seaweedHost.StartAsync(CancellationToken.None);
    database.UseSeaweed(seaweedStore, seaweedOptions.VacuumMarkerPath, app.Logger);
    await database.MigrateVolumesAsync(CancellationToken.None);
    app.Lifetime.ApplicationStopping.Register(seaweedHost.Dispose);
    app.Run();
}
finally
{
    seaweedHost.Dispose();
}
