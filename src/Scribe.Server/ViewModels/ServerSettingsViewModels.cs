namespace Scribe.Server
{
    public sealed record ServerSettingsStatus
    {
        /// <summary>Tab close mode: shutdown | ask | keep.</summary>
        public string TabCloseMode { get; init; } = DataConstants.TabCloseMode_Keep;
    }

    public sealed record ServerSettingsUpdateRequest
    {
        public string? TabCloseMode { get; init; }
    }
}
