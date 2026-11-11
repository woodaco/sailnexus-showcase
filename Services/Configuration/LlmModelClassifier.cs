using System.Text.RegularExpressions;
using SailNexus.Constants;

namespace SailNexus.Services.Configuration;

/// <summary>
/// Pure functions for classifying LLM model capabilities by name and matching
/// installed model names against configured ones. Shared by the discovery,
/// auto-config, and registration services that replaced the
/// <c>LlmModelAutoConfigService</c> god-class.
/// </summary>
internal static partial class LlmModelClassifier
{
    internal const string LatestTagSuffix = ":latest";

    [GeneratedRegex(@"[-_](?:i?q\d+(?:_[a-z0-9]+)*)$", RegexOptions.IgnoreCase)]
    private static partial Regex GgufQuantSuffixRegex();

    /// <summary>
    /// Classify a model's capabilities. Returns flags — a model can serve multiple roles
    /// (e.g. TextGeneration | Vision for multimodal models like qwen3.5).
    /// </summary>
    internal static LlmModelTypeDetected ClassifyModel(string modelName)
    {
        var lower = modelName.ToLowerInvariant();

        // Strip Ollama tag suffix for cleaner matching (e.g., ":7b", ":latest", ":q4_0")
        var baseForMatching = lower.Contains(':') ? lower.Split(':')[0] : lower;

        // Embedding is mutually exclusive with text/vision
        if (IsEmbeddingModel(baseForMatching))
            return LlmModelTypeDetected.Embedding;

        var type = LlmModelTypeDetected.TextGeneration;

        // Vision-only models (dedicated OCR/vision models)
        if (IsVisionModel(baseForMatching))
            type |= LlmModelTypeDetected.Vision;

        // even if its name doesn't contain vision keywords (e.g. qwen3.5:9b)
        var configuredVision = LlmDefaults.VisionModelName.ToLowerInvariant();
        var configuredVisionBase = configuredVision.Contains(':') ? configuredVision.Split(':')[0] : configuredVision;
        if (baseForMatching == configuredVisionBase || lower == configuredVision)
            type |= LlmModelTypeDetected.Vision;

        // Tool calling — any TextGeneration model whose family prefix is in the
        // known tool-capable list. Mirrors ConfigurationManager.ToolCallingFamilyPatterns
        // and the DefaultToolCallingPatterns constant on the controller.
        if (IsToolCallingFamily(baseForMatching))
            type |= LlmModelTypeDetected.ToolCalling;

        return type;
    }

    private static readonly string[] ToolCallingFamilies =
    {
        "llama3", "mistral", "mixtral", "qwen2", "qwen3",
        "command-r", "firefunction", "granite", "hermes", "gpt-oss",
    };

    internal static bool IsToolCallingFamily(string baseName)
    {
        foreach (var family in ToolCallingFamilies)
        {
            if (baseName.StartsWith(family))
                return true;
        }
        return false;
    }

    private static bool IsEmbeddingModel(string baseName)
    {
        // Prefix match: OpenAI convention "text-embedding-*"
        if (baseName.StartsWith("text-embedding"))
            return true;

        // Exact segment matching: split on common delimiters and check for embedding-related segments
        // This prevents "q4_k_m-embedded" from matching while "nomic-embed-text" does
        var segments = baseName.Split(['-', '_', '/', '.']);

        foreach (var seg in segments)
        {
            switch (seg)
            {
                case "embed":
                case "embedding":
                case "embeddings":
                    return true;
            }
        }

        // Known embedding model family patterns (name starts with these)
        string[] embeddingFamilies =
        [
            "nomic-embed",
            "bge-",
            "e5-",
            "minilm",
            "mpnet",
            "arctic-embed",
            "gte-",
            "mxbai-embed",
            "snowflake-arctic-embed"
        ];

        foreach (var family in embeddingFamilies)
        {
            if (baseName.StartsWith(family) || baseName.Contains("/" + family))
                return true;
        }

        return false;
    }

    private static bool IsVisionModel(string baseName)
    {
        var segments = baseName.Split(['-', '_', '/', '.']);

        foreach (var seg in segments)
        {
            switch (seg)
            {
                case "llava":
                case "bakllava":
                case "moondream":
                case "ocr":
                case "vl":          // qwen-vl, qwen2-vl
                case "multimodal":
                    return true;
                // "vision" as a segment — but NOT in names like "phi-3-vision" which
                // are caught by the family list below with more specificity
                case "vision":
                    return true;
            }
        }

        // Multi-segment patterns that need prefix/contains matching
        if (baseName.Contains("minicpm-v") || baseName.Contains("minicpm_v"))
            return true;

        // Known multimodal model families (text + vision).
        // Each verified against official docs / HuggingFace model cards.
        string[] visionFamilies =
        [
            // Google — Gemma 3 (4B/12B/27B) and Gemma 4 (all) are natively multimodal
            "gemma-4",
            "gemma4",
            "gemma-3",
            "gemma3",
            // Alibaba — Qwen 3.5 uses early-fusion multimodal training; all sizes have vision
            "qwen3.5",
            // Mistral — Ministral 3 (all sizes) ship with image understanding
            "ministral-3",
            "ministral3",
            // Mistral — Pixtral is a dedicated vision model
            "pixtral",
            // Mistral — Devstral 2 (Small) supports image inputs
            "devstral-small-2",
            "devstral-2",
            // Microsoft — Phi vision variants
            "phi-3-vision",
            "phi-4-vision",
            // Zhipu — GLM-4.6V / GLM-4.5V are the vision variants (NOT GLM-4.7-Flash)
            "glm-4.6v",
            "glm-4.5v",
            // Others
            "internvl",      // InternVL
            "cogvlm",        // CogVLM
            "molmo",         // Allen AI Molmo
            "omnicoder",     // Tesslate OmniCoder — built on Qwen3.5, retains vision
        ];

        foreach (var family in visionFamilies)
        {
            if (baseName.StartsWith(family) || baseName.Contains("/" + family))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Check if model name matches a configured model name.
    /// Handles multiple naming formats:
    /// - Ollama: "qwen3.5:9b", "llava:7b", "nomic-embed-text:latest"
    /// - HuggingFace/org format: "org/model-name"
    /// - Plain: "deepseek-ocr"
    /// </summary>
    internal static bool ModelMatches(string installed, string configured)
    {
        if (string.IsNullOrEmpty(installed) || string.IsNullOrEmpty(configured))
            return false;

        // Direct exact match
        if (installed.Equals(configured, StringComparison.OrdinalIgnoreCase))
            return true;

        // Full normalization comparison (handles quantization suffixes, :latest, org/ prefix, case)
        var normInstalled = NormalizeModelName(installed);
        var normConfigured = NormalizeModelName(configured);

        if (normInstalled == normConfigured)
            return true;

        // Normalize both: strip Ollama tags
        var installedBase = StripOllamaTag(installed);
        var configuredBase = StripOllamaTag(configured);

        // Base name match (without tags)
        if (installedBase.Equals(configuredBase, StringComparison.OrdinalIgnoreCase))
            return true;

        // Match with :latest tag
        if (installed.Equals($"{configuredBase}{LatestTagSuffix}", StringComparison.OrdinalIgnoreCase))
            return true;

        // LM Studio format: "org/model-name" — compare just the model-name segment
        var installedAfterSlash = GetSegmentAfterSlash(installedBase);
        var configuredAfterSlash = GetSegmentAfterSlash(configuredBase);

        // If one has org prefix and the other doesn't, compare the model-name parts
        if (installedAfterSlash != null && configuredAfterSlash == null)
        {
            if (installedAfterSlash.Equals(configuredBase, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        else if (installedAfterSlash == null && configuredAfterSlash != null)
        {
            if (configuredAfterSlash.Equals(installedBase, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        else if (installedAfterSlash != null && configuredAfterSlash != null)
        {
            if (installedAfterSlash.Equals(configuredAfterSlash, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string NormalizeModelName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return "";

        name = name.Trim().ToLowerInvariant();

        // Strip ":latest" suffix
        if (name.EndsWith(LatestTagSuffix))
            name = name[..^LatestTagSuffix.Length];

        // Strip org prefix
        var slashIdx = name.LastIndexOf('/');
        if (slashIdx >= 0)
            name = name[(slashIdx + 1)..];

        // Normalize Ollama tag separator: "qwen3.5:9b" -> "qwen3.5-9b"
        name = name.Replace(':', '-');

        // Strip GGUF quantization suffixes (e.g. "-q4_k_m", "-q5_k_s", "-iq4_xs")
        name = GgufQuantSuffixRegex().Replace(name, "");

        return name;
    }

    private static string StripOllamaTag(string modelName)
    {
        var colonIdx = modelName.IndexOf(':');
        return colonIdx >= 0 ? modelName[..colonIdx] : modelName;
    }

    private static string? GetSegmentAfterSlash(string modelName)
    {
        var slashIdx = modelName.IndexOf('/');
        return slashIdx >= 0 && slashIdx < modelName.Length - 1 ? modelName[(slashIdx + 1)..] : null;
    }
}
