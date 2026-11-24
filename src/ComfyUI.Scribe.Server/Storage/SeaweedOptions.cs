using System.Globalization;

namespace ComfyUI.Scribe.Server.Storage;

/// <summary>
/// Local SeaweedFS layout. Relative paths resolve from the content root so a copied folder stays portable.
/// </summary>
public sealed class SeaweedOptions
{
    public const string Collection = "scribe";

    public string MasterUrl { get; private init; } = "http://localhost:9333";

    public string BindIp { get; private init; } = "localhost";

    public int MasterPort { get; private init; } = 9333;

    public int VolumePort { get; private init; } = 8080;

    public int MaxVolumes { get; private init; } = 256;

    public string ExecutablePath { get; private init; } = "";

    public string MasterDirectory { get; private init; } = "";

    public string VolumeDirectory { get; private init; } = "";

    public string VacuumMarkerPath { get; private init; } = "";

    public string ProcessFilePath { get; private init; } = "";

    public string MasterAddress => BindIp + ":" + MasterPort.ToString(CultureInfo.InvariantCulture);

    public string VolumeAddress => BindIp + ":" + VolumePort.ToString(CultureInfo.InvariantCulture);

    public static SeaweedOptions From(IConfiguration configuration, string contentRoot)
    {
        var section = configuration.GetSection("Seaweed");
        var masterUrl = section["MasterUrl"];

        if (string.IsNullOrWhiteSpace(masterUrl) ||
            !Uri.TryCreate(masterUrl.Trim(), UriKind.Absolute, out var master))
        {
            master = new Uri("http://localhost:9333");
        }

        var volumePort = PositivePort(section["VolumePort"], 8080);
        var maxVolumes = PositiveInt(section["MaxVolumes"], 256);
        var executable = Resolve(contentRoot, section["WeedPath"], Path.Combine("seaweed", "weed.exe"));
        var volumeDirectory = Resolve(contentRoot, section["DataDir"], Path.Combine("seaweed", "data"));
        var seaweedDirectory = Path.Combine(contentRoot, "seaweed");

        return new SeaweedOptions
        {
            MasterUrl = master.GetLeftPart(UriPartial.Authority),
            BindIp = string.IsNullOrWhiteSpace(master.Host) ? "127.0.0.1" : master.Host,
            MasterPort = master.Port > 0 ? master.Port : 9333,
            VolumePort = volumePort,
            MaxVolumes = maxVolumes,
            ExecutablePath = executable,
            MasterDirectory = Path.Combine(seaweedDirectory, "master"),
            VolumeDirectory = volumeDirectory,
            VacuumMarkerPath = Path.Combine(seaweedDirectory, "vacuum.done"),
            ProcessFilePath = Path.Combine(seaweedDirectory, "processes.json")
        };
    }

    private static string Resolve(string contentRoot, string? configured, string relativeDefault)
    {
        var path = string.IsNullOrWhiteSpace(configured) ? relativeDefault : configured.Trim();
        return Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(contentRoot, path));
    }

    private static int PositivePort(string? text, int fallback)
    {
        return int.TryParse(text, out var value) && value is > 0 and <= ushort.MaxValue ? value : fallback;
    }

    private static int PositiveInt(string? text, int fallback)
    {
        return int.TryParse(text, out var value) && value > 0 ? value : fallback;
    }
}
