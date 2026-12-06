using System.Text.Json;
using System.Text.Json.Nodes;

namespace Scribe.Server
{
    /// <summary>
    /// Parse / classify Comfy Prompt, UI Workflow, and Scribe envelope JSON.
    /// No UI→API conversion.
    /// </summary>
    public static class WorkflowJson
    {
        private static readonly JsonSerializerOptions EnvelopeWriteOptions = new()
        {
            PropertyNamingPolicy = null,
            WriteIndented = true
        };

        public static (string? PromptJson, string? WorkflowJson) ParseIntake(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ServerException(
                    ErrorCode.WorkflowJsonInvalid,
                    "Workflow JSON is empty.",
                    StatusCodes.Status400BadRequest);
            }

            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(json);
            }
            catch (JsonException)
            {
                throw new ServerException(
                    ErrorCode.WorkflowJsonInvalid,
                    "Workflow JSON is not valid.",
                    StatusCodes.Status400BadRequest);
            }

            using (doc)
            {
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    throw new ServerException(
                        ErrorCode.WorkflowJsonInvalid,
                        "Workflow JSON must be an object.",
                        StatusCodes.Status400BadRequest);
                }

                if (TryGetEnvelopeParts(root, out var promptEl, out var workflowEl))
                {
                    string? promptJson = null;
                    string? workflowJson = null;

                    if (promptEl is { } p)
                    {
                        if (!IsApiPrompt(p))
                        {
                            throw new ServerException(
                                ErrorCode.WorkflowJsonInvalid,
                                "Envelope Prompt must be an API-format prompt object.",
                                StatusCodes.Status400BadRequest);
                        }

                        promptJson = p.GetRawText();
                    }

                    if (workflowEl is { } w)
                    {
                        if (!IsUiWorkflow(w))
                        {
                            throw new ServerException(
                                ErrorCode.WorkflowJsonInvalid,
                                "Envelope Workflow must be a UI workflow (nodes + links).",
                                StatusCodes.Status400BadRequest);
                        }

                        workflowJson = w.GetRawText();
                    }

                    if (promptJson is null && workflowJson is null)
                    {
                        throw new ServerException(
                            ErrorCode.WorkflowJsonInvalid,
                            "Envelope must include Prompt and/or Workflow.",
                            StatusCodes.Status400BadRequest);
                    }

                    return (promptJson, workflowJson);
                }

                if (IsUiWorkflow(root))
                {
                    return (null, root.GetRawText());
                }

                if (IsApiPrompt(root))
                {
                    return (root.GetRawText(), null);
                }

                throw new ServerException(
                    ErrorCode.WorkflowJsonInvalid,
                    "JSON is not an API Prompt, UI Workflow, or Scribe envelope.",
                    StatusCodes.Status400BadRequest);
            }
        }

        public static bool IsUiWorkflow(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            return element.TryGetProperty("nodes", out var nodes)
                && nodes.ValueKind == JsonValueKind.Array
                && element.TryGetProperty("links", out var links)
                && links.ValueKind == JsonValueKind.Array;
        }

        public static bool IsApiPrompt(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            // UI save format is never an API prompt.
            if (element.TryGetProperty("nodes", out _) && element.TryGetProperty("links", out _))
            {
                return false;
            }

            var sawNode = false;
            foreach (var prop in element.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.Object)
                {
                    return false;
                }

                if (!TryGetClassType(prop.Value, out _))
                {
                    return false;
                }

                sawNode = true;
            }

            return sawNode;
        }

        public static string ValidateName(string? name)
        {
            var trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length is < 5 or > 50)
            {
                throw new ServerException(
                    ErrorCode.WorkflowNameInvalid,
                    "Workflow name must be 5–50 characters.",
                    StatusCodes.Status400BadRequest);
            }

            return trimmed;
        }

        public static string BuildEnvelope(string? promptJson, string? workflowJson)
        {
            var obj = new JsonObject();

            if (!string.IsNullOrWhiteSpace(promptJson))
            {
                obj["Prompt"] = JsonNode.Parse(promptJson);
            }

            if (!string.IsNullOrWhiteSpace(workflowJson))
            {
                obj["Workflow"] = JsonNode.Parse(workflowJson);
            }

            if (obj.Count == 0)
            {
                throw new ServerException(
                    ErrorCode.WorkflowJsonInvalid,
                    "Nothing to export.",
                    StatusCodes.Status400BadRequest);
            }

            return obj.ToJsonString(EnvelopeWriteOptions);
        }

        public static string RandomName()
        {
            return "wf-" + Convert.ToHexString(Guid.NewGuid().ToByteArray().AsSpan(0, 4)).ToLowerInvariant();
        }

        private static bool TryGetEnvelopeParts(
            JsonElement root,
            out JsonElement? prompt,
            out JsonElement? workflow)
        {
            prompt = null;
            workflow = null;

            JsonElement? promptEl = null;
            JsonElement? workflowEl = null;
            var otherProps = 0;

            foreach (var prop in root.EnumerateObject())
            {
                if (prop.NameEquals("Prompt") || string.Equals(prop.Name, "Prompt", StringComparison.OrdinalIgnoreCase))
                {
                    promptEl = UnwrapJsonValue(prop.Value);
                    continue;
                }

                if (prop.NameEquals("Workflow") || string.Equals(prop.Name, "Workflow", StringComparison.OrdinalIgnoreCase))
                {
                    workflowEl = UnwrapJsonValue(prop.Value);
                    continue;
                }

                otherProps++;
            }

            if (promptEl is null && workflowEl is null)
            {
                return false;
            }

            // Envelope objects may only carry Prompt / Workflow (case-insensitive).
            if (otherProps > 0)
            {
                return false;
            }

            prompt = promptEl;
            workflow = workflowEl;
            return true;
        }

        private static JsonElement? UnwrapJsonValue(JsonElement value)
        {
            if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {
                return null;
            }

            if (value.ValueKind == JsonValueKind.String)
            {
                var raw = value.GetString();
                if (string.IsNullOrWhiteSpace(raw))
                {
                    return null;
                }

                try
                {
                    using var inner = JsonDocument.Parse(raw);
                    return inner.RootElement.Clone();
                }
                catch (JsonException)
                {
                    throw new ServerException(
                        ErrorCode.WorkflowJsonInvalid,
                        "Envelope string value is not valid JSON.",
                        StatusCodes.Status400BadRequest);
                }
            }

            if (value.ValueKind == JsonValueKind.Object)
            {
                return value.Clone();
            }

            throw new ServerException(
                ErrorCode.WorkflowJsonInvalid,
                "Envelope Prompt/Workflow must be objects or JSON strings.",
                StatusCodes.Status400BadRequest);
        }

        private static bool TryGetClassType(JsonElement node, out string? classType)
        {
            classType = null;
            foreach (var prop in node.EnumerateObject())
            {
                if (string.Equals(prop.Name, "class_type", StringComparison.OrdinalIgnoreCase))
                {
                    if (prop.Value.ValueKind == JsonValueKind.String)
                    {
                        classType = prop.Value.GetString();
                        return !string.IsNullOrWhiteSpace(classType);
                    }

                    return false;
                }
            }

            return false;
        }
    }
}
