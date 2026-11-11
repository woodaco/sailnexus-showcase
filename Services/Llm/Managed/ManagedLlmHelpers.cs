using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Static helpers shared across the managed-LLM orchestrator slices —
/// API key generation, container name sanitization, config fingerprinting,
/// AdditionalArgs validation, last-request cache key formatting. Carved
/// out of the former <c>ManagedLlmOrchestrator</c> god-class (T-0688
/// wave-0) so callers (seeders, reconciler, idle reaper) reference one
/// stable type instead of the orchestrator's concrete class.
/// </summary>
public static class ManagedLlmHelpers
{
    /// <summary>Container label key for the config fingerprint (see <see cref="ComputeConfigFingerprint"/>).</summary>
    public const string ConfigFingerprintLabel = "com.sailnexus.config-fingerprint";

    /// <summary>
    /// Cache key prefix for per-instance last-request timestamps. The full
    /// key is <c>managed-llm:lastreq:{instanceId}</c>. Centralized so the
    /// reaper, request-tracking hook, and any future consumers stay in sync.
    /// </summary>
    public const string LastRequestCacheKeyPrefix = "managed-llm:lastreq:";

    public static string LastRequestCacheKey(int instanceId) =>
        LastRequestCacheKeyPrefix + instanceId.ToString();

    /// <summary>
    /// 32 bytes of CSPRNG material, base64url-encoded (no padding). llama-server
    /// accepts arbitrary strings as the --api-key value. Base64url is URL-safe
    /// so it can be copy-pasted into curl without escaping. 256 bits of entropy
    /// is comfortably past brute-force territory.
    /// </summary>
    public static string GenerateApiKey()
    {
        Span<byte> buf = stackalloc byte[32];
        System.Security.Cryptography.RandomNumberGenerator.Fill(buf);
        return Convert.ToBase64String(buf)
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    public static string SanitizeName(string name)
    {
        var chars = name.Select(c => char.IsLetterOrDigit(c) || c == '-' ? char.ToLowerInvariant(c) : '-').ToArray();
        return new string(chars).Trim('-');
    }

    /// <summary>
    /// Container name for a managed llama-server:
    /// <c>{prefix}-{stackId}-{instanceId}-{sanitized name}</c>. The stack id
    /// is what keeps two stacks' instance #1 apart — every stack's database
    /// numbers its instances from 1, and they all share one Docker daemon.
    /// </summary>
    public static string BuildContainerName(string containerNamePrefix, string stackId, int instanceId, string instanceName) =>
        $"{containerNamePrefix}-{stackId}-{instanceId}-{SanitizeName(instanceName)}";

    /// <inheritdoc cref="BuildContainerName(string, string, int, string)"/>
    public static string BuildContainerName(ManagedLlmOptions options, int instanceId, string instanceName) =>
        BuildContainerName(options.ContainerNamePrefix, options.EffectiveStackId, instanceId, instanceName);

    /// <summary>
    /// The canonical routing URL used by Python-in-docker to reach a managed
    /// llama-server. Centralized so seeder retrofit + orchestrator write the
    /// same value. Must match the container name used in
    /// <see cref="IManagedLlmLifecycle.StartAsync"/> — see <see cref="BuildContainerName(ManagedLlmOptions, int, string)"/>.
    /// </summary>
    public static string BuildManagedRoutingUrl(ManagedLlmOptions options, int instanceId, string instanceName) =>
        BuildRoutingUrl(BuildContainerName(options, instanceId, instanceName));

    /// <summary>
    /// True when a managed container belongs to the stack identified by
    /// <paramref name="stackId"/>. Containers spawned since stack scoping
    /// carry <see cref="DockerEngineClient.StackLabel"/>; containers spawned
    /// before it have only the compose-project label, which was already
    /// written per stack, so they are matched on
    /// <paramref name="legacyComposeProject"/> (and never on the bare
    /// managed label, which every stack sets). Anything else is another
    /// stack's container and must be neither adopted nor removed.
    /// </summary>
    public static bool BelongsToStack(
        IDictionary<string, string>? labels, string stackId, string? legacyComposeProject)
    {
        if (labels is null) return false;
        if (labels.TryGetValue(DockerEngineClient.StackLabel, out var stack))
        {
            return string.Equals(stack, stackId, StringComparison.OrdinalIgnoreCase);
        }
        return !string.IsNullOrEmpty(legacyComposeProject)
               && labels.TryGetValue("com.docker.compose.project", out var project)
               && string.Equals(project, legacyComposeProject, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc cref="BelongsToStack(IDictionary{string, string}, string, string)"/>
    public static bool BelongsToStack(IDictionary<string, string>? labels, ManagedLlmOptions options) =>
        BelongsToStack(labels, options.EffectiveStackId, options.ComposeProjectLabel);

    /// <summary>
    /// The container-DNS routing URL — both backend and the Python router
    /// resolve this against the <c>sailnexus-llm</c> bridge network.
    /// </summary>
    public static string BuildRoutingUrl(string containerName) =>
        $"http://{containerName}:8080";

    /// <summary>
    /// A managed instance's owned <see cref="LlmServer"/> must advertise exactly
    /// as many concurrent requests as the llama-server has <c>--parallel</c>
    /// slots, so the router never admits more requests than the server can run
    /// in parallel (the surplus would queue invisibly inside llama-server,
    /// defeating overflow detection and failover). This is the single place
    /// that ties the client-side concurrency cap to the real slot count.
    /// Returns <c>true</c> if the value changed (for change-tracking / logging).
    /// </summary>
    public static bool SyncServerConcurrencyToParallel(LlmServer server, int parallel)
    {
        var target = Math.Max(1, parallel);
        if (server.MaxConcurrentRequests == target)
        {
            return false;
        }
        server.MaxConcurrentRequests = target;
        return true;
    }

    /// <summary>
    /// Deterministic digest of every ManagedLlmInstance field that affects
    /// runtime behavior. Stamped as a container label on spawn; compared on
    /// adoption so the reconciler can tell whether the running container
    /// still reflects the DB config. When values diverge (e.g. admin edited
    /// ContextSize via UI but container was started with the old value), the
    /// reconciler marks the instance so the UI can prompt for a restart.
    /// </summary>
    public static string ComputeConfigFingerprint(ManagedLlmInstance inst)
    {
        var payload = string.Join("|",
            inst.ContextSize,
            inst.Parallel,
            inst.GpuLayers,
            inst.BatchSize,
            inst.UBatchSize,
            inst.EmbeddingMode,
            inst.RerankerMode,
            inst.MainGpuIndex,
            inst.TensorSplit ?? "",
            inst.TensorSplitGpuRefs ?? "",
            inst.LlmModelFileId,
            inst.MmprojModelFileId,
            inst.CacheTypeK,
            inst.CacheTypeV,
            inst.FlashAttention,
            inst.Threads,
            inst.ThreadsBatch,
            inst.UseMlock,
            inst.NoMmap,
            inst.AdditionalArgs ?? "");
        var bytes = System.Text.Encoding.UTF8.GetBytes(payload);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))[..16];
    }

    public static string CacheTypeArg(KvCacheType type) => type switch
    {
        KvCacheType.F32 => "f32",
        KvCacheType.F16 => "f16",
        KvCacheType.Q8_0 => "q8_0",
        KvCacheType.Q4_0 => "q4_0",
        KvCacheType.Iq4Nl => "iq4_nl",
        _ => "f16"
    };

    /// <summary>
    /// Flags the admin is allowed to pass through AdditionalArgs. Tuned to
    /// cover the realistic "I want to tweak sampling / batching / threads"
    /// use case without letting the admin override model selection, API key,
    /// ports, or any file-path argument. Every flag here is stateless
    /// runtime tuning — nothing that touches the filesystem or network.
    /// </summary>
    public static readonly HashSet<string> AllowedAdditionalArgFlags = new(StringComparer.Ordinal)
    {
        // Sampling / decoding
        "--temp", "--top-k", "--top-p", "--min-p", "--typical-p",
        "--repeat-penalty", "--repeat-last-n",
        "--presence-penalty", "--frequency-penalty",
        "--mirostat", "--mirostat-lr", "--mirostat-ent",
        "--seed",
        // Throughput / batching
        "--threads", "--threads-batch", "-t", "-tb",
        "--cont-batching", "--no-cont-batching",
        "--flash-attn", "--no-flash-attn",
        // Memory
        "--mlock", "--no-mlock", "--no-mmap",
        // Speculative decoding
        "--draft", "--draft-max", "--draft-min",
        // Logging
        "--log-disable", "--log-format",
    };

    /// <summary>
    /// Throws when <paramref name="additionalArgs"/> contains a flag that
    /// isn't in <see cref="AllowedAdditionalArgFlags"/>. A "flag" is any
    /// token starting with a single or double dash; positional values
    /// between flags are accepted (they're arguments to the previous
    /// allowed flag).
    /// </summary>
    public static void ValidateAdditionalArgs(string additionalArgs)
    {
        if (string.IsNullOrWhiteSpace(additionalArgs)) return;
        var tokens = additionalArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var token in tokens)
        {
            if (!token.StartsWith('-')) continue; // positional value
            if (!AllowedAdditionalArgFlags.Contains(token))
            {
                throw new InvalidOperationException(
                    $"AdditionalArgs contains disallowed flag '{token}'. " +
                    $"Allowed flags: {string.Join(", ", AllowedAdditionalArgFlags.OrderBy(x => x, StringComparer.Ordinal))}");
            }
        }
    }
}
