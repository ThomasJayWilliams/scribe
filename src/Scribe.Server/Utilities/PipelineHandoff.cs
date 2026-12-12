using System.Text.Json;
using System.Text.Json.Serialization;

namespace Scribe.Server
{
    /// <summary>
    /// Serialize / validate manual stage handoff pins.
    /// Storage: <c>PipelineStages.HandoffJson</c> as
    /// <c>{ from: { nodeId, slot }, to: { nodeId, slot } }[]</c> —
    /// keep as JSON on the stage row (not a junction table) unless Jerry asks otherwise.
    /// </summary>
    public static class PipelineHandoff
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        /// <summary>Input widget names commonly used for image/file/asset receivers.</summary>
        private static readonly HashSet<string> CompatibleInputNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "image",
            "file",
            "filename",
            "asset",
            "images",
            "path"
        };

        /// <summary>Class types that accept image/asset handoffs.</summary>
        private static readonly HashSet<string> CompatibleClassTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "LoadImage",
            "LoadImageMask",
            "LoadImageOutput",
            "VHS_LoadImagePath",
            "VHS_LoadImages",
            "Image Load",
            "easy loadImage"
        };

        public static string? Serialize(IReadOnlyList<PipelineHandoffPin>? pins)
        {
            var normalized = Normalize(pins);
            if (normalized.Count == 0)
            {
                return null;
            }

            return JsonSerializer.Serialize(normalized, JsonOptions);
        }

        public static IReadOnlyList<PipelineHandoffPin> Deserialize(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return [];
            }

            try
            {
                var pins = JsonSerializer.Deserialize<List<PipelineHandoffPin>>(json, JsonOptions);
                return Normalize(pins);
            }
            catch (JsonException)
            {
                throw new ServerException(
                    ErrorCode.PipelineHandoffInvalid,
                    "HandoffJson is not valid pin JSON.",
                    StatusCodes.Status400BadRequest);
            }
        }

        public static IReadOnlyList<PipelineHandoffPin> Normalize(IReadOnlyList<PipelineHandoffPin>? pins)
        {
            if (pins is null || pins.Count == 0)
            {
                return [];
            }

            var result = new List<PipelineHandoffPin>(pins.Count);
            foreach (var pin in pins)
            {
                if (pin is null)
                {
                    continue;
                }

                var fromId = (pin.From?.NodeId ?? string.Empty).Trim();
                var toId = (pin.To?.NodeId ?? string.Empty).Trim();
                if (fromId.Length == 0 || toId.Length == 0)
                {
                    throw new ServerException(
                        ErrorCode.PipelineHandoffInvalid,
                        "Each handoff pin needs from.nodeId and to.nodeId.",
                        StatusCodes.Status400BadRequest);
                }

                if (pin.From!.Slot < 0 || pin.To!.Slot < 0)
                {
                    throw new ServerException(
                        ErrorCode.PipelineHandoffInvalid,
                        "Handoff pin slots must be >= 0.",
                        StatusCodes.Status400BadRequest);
                }

                result.Add(new PipelineHandoffPin
                {
                    From = new PipelineHandoffEndpoint { NodeId = fromId, Slot = pin.From.Slot },
                    To = new PipelineHandoffEndpoint { NodeId = toId, Slot = pin.To.Slot }
                });
            }

            return result;
        }

        /// <summary>
        /// Dry-run: ensure every pin references nodes that exist on the previous / current
        /// Prompt graphs, and that the receiver looks image/asset-compatible.
        /// </summary>
        public static void ValidateAgainstPrompts(
            IReadOnlyList<PipelineHandoffPin> pins,
            JsonElement previousPrompt,
            JsonElement currentPrompt,
            int stageOrder)
        {
            if (pins.Count == 0)
            {
                return;
            }

            if (previousPrompt.ValueKind != JsonValueKind.Object
                || currentPrompt.ValueKind != JsonValueKind.Object)
            {
                throw new ServerException(
                    ErrorCode.PipelineHandoffInvalid,
                    $"Stage {stageOrder}: both workflows need API Prompt graphs to validate pins.",
                    StatusCodes.Status400BadRequest);
            }

            foreach (var pin in pins)
            {
                if (!previousPrompt.TryGetProperty(pin.From.NodeId, out var fromNode)
                    || fromNode.ValueKind != JsonValueKind.Object)
                {
                    throw new ServerException(
                        ErrorCode.PipelineHandoffInvalid,
                        $"Stage {stageOrder}: from node '{pin.From.NodeId}' is missing on the previous workflow Prompt.",
                        StatusCodes.Status400BadRequest);
                }

                if (!currentPrompt.TryGetProperty(pin.To.NodeId, out var toNode)
                    || toNode.ValueKind != JsonValueKind.Object)
                {
                    throw new ServerException(
                        ErrorCode.PipelineHandoffInvalid,
                        $"Stage {stageOrder}: to node '{pin.To.NodeId}' is missing on this workflow Prompt.",
                        StatusCodes.Status400BadRequest);
                }

                if (!IsCompatibleReceiver(toNode, pin.To.Slot))
                {
                    throw new ServerException(
                        ErrorCode.PipelineHandoffInvalid,
                        $"Stage {stageOrder}: to node '{pin.To.NodeId}' slot {pin.To.Slot} is not a compatible image/asset input.",
                        StatusCodes.Status400BadRequest);
                }
            }
        }

        /// <summary>
        /// Resolve the Prompt input widget name for a receiver node + slot index.
        /// Slot 0 prefers common image/file/asset names, else the first string-like input.
        /// </summary>
        public static string ResolveInputName(JsonElement node, int slot)
        {
            if (node.ValueKind != JsonValueKind.Object
                || !node.TryGetProperty("inputs", out var inputs)
                || inputs.ValueKind != JsonValueKind.Object)
            {
                throw new ServerException(
                    ErrorCode.PipelineHandoffInvalid,
                    "Handoff receiver node has no inputs object.",
                    StatusCodes.Status400BadRequest);
            }

            var entries = inputs.EnumerateObject().ToList();
            if (entries.Count == 0)
            {
                throw new ServerException(
                    ErrorCode.PipelineHandoffInvalid,
                    "Handoff receiver node has no inputs.",
                    StatusCodes.Status400BadRequest);
            }

            if (slot > 0 && slot < entries.Count)
            {
                return entries[slot].Name;
            }

            foreach (var name in CompatibleInputNames)
            {
                if (inputs.TryGetProperty(name, out _))
                {
                    return name;
                }
            }

            return entries[0].Name;
        }

        public static bool IsCompatibleReceiver(JsonElement node, int slot)
        {
            if (node.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var classType = node.TryGetProperty("class_type", out var ct)
                ? ct.GetString() ?? string.Empty
                : string.Empty;

            if (CompatibleClassTypes.Contains(classType)
                || classType.Contains("ASSET", StringComparison.OrdinalIgnoreCase)
                || classType.Contains("LoadImage", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!node.TryGetProperty("inputs", out var inputs) || inputs.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            try
            {
                var name = ResolveInputName(node, slot);
                return CompatibleInputNames.Contains(name);
            }
            catch (ServerException)
            {
                return false;
            }
        }
    }
}
