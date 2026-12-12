namespace Scribe.Server
{
    /// <summary>
    /// Fixed CivitAI <c>ModelType</c> values from <c>GET https://civitai.com/api/v1/enums</c>
    /// (probed 2026-12-12). Validate ModelVersion.ModelType against this set in code.
    /// </summary>
    public static class CivitAiModelTypes
    {
        public static readonly string[] All =
        [
            "Checkpoint",
            "TextualInversion",
            "Hypernetwork",
            "AestheticGradient",
            "LORA",
            "LoCon",
            "DoRA",
            "Controlnet",
            "Upscaler",
            "MotionModule",
            "VAE",
            "TextEncoder",
            "UNet",
            "CLIPVision",
            "Poses",
            "Wildcards",
            "Workflows",
            "ComfyWorkflows",
            "Detection",
            "VisionLanguage",
            "CLIP",
            "LLM",
            "Other"
        ];

        private static readonly HashSet<string> Set =
            new(All, StringComparer.Ordinal);

        public static bool IsValid(string? modelType)
            => !string.IsNullOrWhiteSpace(modelType) && Set.Contains(modelType.Trim());

        public static string NormalizeOrThrow(string? modelType)
        {
            var trimmed = (modelType ?? string.Empty).Trim();
            if (!Set.Contains(trimmed))
            {
                throw new ServerException(
                    ErrorCode.ModelTypeInvalid,
                    "ModelType must be a CivitAI ModelType enum value.",
                    StatusCodes.Status400BadRequest);
            }

            return trimmed;
        }
    }
}
